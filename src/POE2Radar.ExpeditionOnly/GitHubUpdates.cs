using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace POE2Radar.ExpeditionOnly;

internal sealed record ReleaseDownload(Version Version, Uri Download, string Sha256, long Size);

internal static class GitHubUpdates
{
    internal const string Repository = "Edubgr/ExpeditionPath";
    internal const string AssetName = "ExpeditionPather.exe";
    internal static Version CurrentVersion => typeof(GitHubUpdates).Assembly.GetName().Version ?? new Version(0, 0, 0);
    internal static string VersionLabel => $"{CurrentVersion.Major}.{CurrentVersion.Minor}.{CurrentVersion.Build}";
    static readonly HttpClient client = CreateClient();

    static HttpClient CreateClient()
    {
        var result = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        result.DefaultRequestHeaders.UserAgent.ParseAdd("ExpeditionPather/" + VersionLabel);
        result.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return result;
    }

    internal static ReleaseDownload? ParseRelease(string json, Version current)
    {
        using var doc = JsonDocument.Parse(json);
        var release = doc.RootElement;
        if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean()) return null;
        var tag = release.GetProperty("tag_name").GetString()?.TrimStart('v', 'V');
        if (!Version.TryParse(tag, out var version)) return null;
        version = Normalize(version);
        if (version <= Normalize(current)) return null;
        foreach (var asset in release.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != AssetName) continue;
            if (!Uri.TryCreate(asset.GetProperty("browser_download_url").GetString(), UriKind.Absolute, out var uri) ||
                uri.Scheme != "https" || uri.Host != "github.com" || !uri.AbsolutePath.StartsWith("/" + Repository + "/releases/download/", StringComparison.Ordinal))
                throw new InvalidDataException("Endereço do executável fora do repositório configurado.");
            var digest = asset.TryGetProperty("digest", out var value) ? value.GetString() : null;
            if (digest is null || !digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ||
                digest.Length != 71 || !digest[7..].All(Uri.IsHexDigit))
                throw new InvalidDataException("Release sem SHA-256 válido; atualização recusada.");
            long size = asset.GetProperty("size").GetInt64();
            if (size < 1 || size > 512L * 1024 * 1024) throw new InvalidDataException("Tamanho do executável inválido.");
            return new(version, uri, digest[7..], size);
        }
        return null;
    }

    static Version Normalize(Version value) => new(value.Major, value.Minor, Math.Max(0, value.Build), Math.Max(0, value.Revision));

    internal static async Task<ReleaseDownload?> CheckAsync(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        using var response = await client.GetAsync($"https://api.github.com/repos/{Repository}/releases/latest", timeout.Token);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return ParseRelease(await response.Content.ReadAsStringAsync(timeout.Token), CurrentVersion);
    }

    internal static async Task<string> DownloadAsync(ReleaseDownload release, CancellationToken ct)
    {
        var directory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ExpeditionPather", "updates", release.Version + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var destination = System.IO.Path.Combine(directory, AssetName);
        try
        {
            using var response = await client.GetAsync(release.Download, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();
            await using (var source = await response.Content.ReadAsStreamAsync(ct))
            await using (var target = File.Create(destination))
            {
                var buffer = new byte[81920];
                long total = 0;
                int count;
                while ((count = await source.ReadAsync(buffer, ct)) > 0)
                {
                    total += count;
                    if (total > release.Size) throw new InvalidDataException("Download maior que o informado pelo GitHub.");
                    await target.WriteAsync(buffer.AsMemory(0, count), ct);
                }
                if (total != release.Size) throw new InvalidDataException("Download incompleto.");
            }
            VerifyFile(destination, release.Sha256);
            return destination;
        }
        catch { File.Delete(destination); throw; }
    }

    internal static void VerifyFile(string path, string expected)
    {
        using var stream = File.OpenRead(path);
        if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("SHA-256 diferente do release. Executável não será instalado.");
    }
}

internal static class UpdateInstaller
{
    internal static void ReplaceExecutable(string source, string target, string sha256)
    {
        GitHubUpdates.VerifyFile(source, sha256);
        var replacement = target + ".update";
        var backup = target + ".previous";
        try
        {
            File.Copy(source, replacement, true);
            GitHubUpdates.VerifyFile(replacement, sha256);
            if (File.Exists(target)) File.Replace(replacement, target, backup, true);
            else File.Move(replacement, target);
        }
        finally { if (File.Exists(replacement)) File.Delete(replacement); }
    }

    internal static void Start(string staged, string target, string sha256)
    {
        var start = new ProcessStartInfo(staged) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in new[] { "--apply-update", Environment.ProcessId.ToString(), target, sha256 }) start.ArgumentList.Add(arg);
        _ = Process.Start(start) ?? throw new IOException("Não foi possível iniciar o atualizador.");
    }

    internal static bool TryHandle(string[] args)
    {
        if (args.Length == 0 || args[0] != "--apply-update") return false;
        try
        {
            if (args.Length != 4 || !int.TryParse(args[1], out int pid)) throw new InvalidDataException("Argumentos do atualizador inválidos.");
            var target = System.IO.Path.GetFullPath(args[2]);
            var source = Environment.ProcessPath ?? throw new IOException("Executável do atualizador desconhecido.");
            if (!System.IO.Path.GetFileName(target).Equals(GitHubUpdates.AssetName, StringComparison.OrdinalIgnoreCase) ||
                target.Equals(source, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Destino da atualização inválido.");
            GitHubUpdates.VerifyFile(source, args[3]);
            try
            {
                using var previous = Process.GetProcessById(pid);
                if (!previous.WaitForExit(45000)) throw new IOException("O programa anterior ainda está aberto.");
            }
            catch (ArgumentException) { /* Parent already exited. */ }
            using var instance = new Mutex(false, @"Local\ExpeditionPather.SingleInstance");
            bool acquired;
            try { acquired = instance.WaitOne(15000); } catch (AbandonedMutexException) { acquired = true; }
            if (!acquired) throw new IOException("Outra instância está aberta; feche-a antes de atualizar.");
            try
            {
                ReplaceExecutable(source, target, args[3]);
            }
            finally { instance.ReleaseMutex(); }
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(target)! });
        }
        catch (Exception ex)
        {
            AppDiagnostics.Write("update-install", ex.ToString());
            System.Windows.Forms.MessageBox.Show("Não foi possível instalar a atualização. A versão anterior foi preservada.\n" + ex.Message,
                "Expedition Pather — atualização");
        }
        return true;
    }
}

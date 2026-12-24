namespace POE2Radar.ExpeditionOnly;

internal static class AppDiagnostics
{
    static readonly Dictionary<string, string> last = new();
    public static void Write(string category, string message)
    {
        if (last.GetValueOrDefault(category) == message) return;
        last[category] = message;
        try
        {
            var directory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ExpeditionPather");
            Directory.CreateDirectory(directory);
            File.AppendAllText(System.IO.Path.Combine(directory, "diagnostico.log"),
                $"{DateTime.Now:O} [{category}] {message}{Environment.NewLine}");
        }
        catch { }
    }
}

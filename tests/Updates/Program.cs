using System.Text.Json;
using POE2Radar.ExpeditionOnly;

static string Release(string tag = "v0.6.0", bool draft = false, bool prerelease = false,
    string? url = null, string? digest = null, string name = "ExpeditionPather.exe") => JsonSerializer.Serialize(new {
        tag_name = tag, draft, prerelease, assets = new[] { new { name, size = 100,
            browser_download_url = url ?? "https://github.com/Edubgr/ExpeditionPath/releases/download/v0.6.0/ExpeditionPather.exe",
            digest = digest ?? "sha256:" + new string('a',64) } }
    });
static void Check(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("OK: " + message); }
static void Reject(Action action, string message) { try { action(); } catch (InvalidDataException) { Console.WriteLine("OK: " + message); return; } throw new Exception(message); }
var current = new Version(0,5,1,0);
Check(GitHubUpdates.ParseRelease(Release(),current)?.Version == new Version(0,6,0,0),"Encontra versão estável mais nova");
Check(GitHubUpdates.ParseRelease(Release("v0.5.1"),current) is null,"Não reinstala a mesma versão com três componentes");
Check(GitHubUpdates.ParseRelease(Release("v0.5.0"),current) is null,"Não faz downgrade");
Check(GitHubUpdates.ParseRelease(Release(draft:true),current) is null && GitHubUpdates.ParseRelease(Release(prerelease:true),current) is null,"Ignora rascunhos e pré-releases");
Check(GitHubUpdates.ParseRelease(Release(name:"source.zip"),current) is null,"Não executa assets de outro tipo");
Reject(()=>GitHubUpdates.ParseRelease(Release(url:"https://example.com/ExpeditionPather.exe"),current),"Recusa executável fora do repositório");
Reject(()=>GitHubUpdates.ParseRelease(Release(digest:"sha256:invalid"),current),"Recusa digest inválido");
string temp = System.IO.Path.GetTempFileName();
try {
    File.WriteAllText(temp,"abc");
    GitHubUpdates.VerifyFile(temp,"ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
    Check(true,"Aceita arquivo íntegro");
    File.WriteAllText(temp,"abc changed");
    Reject(()=>GitHubUpdates.VerifyFile(temp,"ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"),"Recusa download alterado antes de instalar");
} finally { File.Delete(temp); }
var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(),"ExpeditionPather-UpdateTest-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
var sourceFile = System.IO.Path.Combine(directory,"download.exe");
var targetFile = System.IO.Path.Combine(directory,"ExpeditionPather.exe");
const string abcDigest = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
try {
    File.WriteAllText(sourceFile,"abc"); File.WriteAllText(targetFile,"previous version");
    UpdateInstaller.ReplaceExecutable(sourceFile,targetFile,abcDigest);
    Check(File.ReadAllText(targetFile)=="abc" && File.ReadAllText(targetFile+".previous")=="previous version", "Troca o executável e mantém backup da versão anterior");
    File.WriteAllText(sourceFile,"changed");
    Reject(()=>UpdateInstaller.ReplaceExecutable(sourceFile,targetFile,abcDigest),"Recusa instalação de arquivo corrompido");
    Check(File.ReadAllText(targetFile)=="abc","Falha de validação preserva executável instalado");
    File.WriteAllText(sourceFile,"abc");
    using (var locked=File.Open(targetFile,FileMode.Open,FileAccess.Read,FileShare.None)) {
        bool failed=false;
        try { UpdateInstaller.ReplaceExecutable(sourceFile,targetFile,abcDigest); } catch (IOException) { failed=true; }
        Check(failed,"Arquivo em uso impede troca sem apagar instalação");
    }
    Check(File.ReadAllText(targetFile)=="abc" && !File.Exists(targetFile+".update"),"Falha de substituição preserva instalação e limpa cópia temporária");
} finally {
    foreach(var path in new[]{sourceFile,targetFile,targetFile+".previous",targetFile+".update"}) if(File.Exists(path)) File.Delete(path);
    Directory.Delete(directory);
}
Console.WriteLine("Todos os testes do atualizador passaram.");

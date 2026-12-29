using System.IO;
using System.Text.Json;
namespace ScreenMark.Recording;
internal sealed record Preferences(bool System=true,bool Microphone=false,bool Cursor=true,int Fps=30)
{
    static string Folder=>DataPaths.RecordingSettings;
    internal static Preferences Load(){try{return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Path.Combine(Folder,"preferences.json")))??new();}catch{return new();}}
    internal void Save(){try{SaveOrThrow();}catch{Log("preferences-save-failed");}}
    internal void SaveOrThrow()
    {
        Directory.CreateDirectory(Folder);
        var path=Path.Combine(Folder,"preferences.json");
        File.WriteAllText(path+".tmp",JsonSerializer.Serialize(this));
        File.Move(path+".tmp",path,true);
    }
    internal static void Log(string code){try{Directory.CreateDirectory(Folder);var p=Path.Combine(Folder,"diagnostics.log");if(File.Exists(p)&&new FileInfo(p).Length>65536)File.Move(p,p+".previous",true);File.AppendAllText(p,$"{DateTime.UtcNow:O} {code}\n");}catch{}}
}
public sealed class RecordingTerminalGate
{
    int finished;
    public bool TryFinish()=>Interlocked.Exchange(ref finished,1)==0;
}

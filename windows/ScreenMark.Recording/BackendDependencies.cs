using System.IO;
using System.Runtime.InteropServices;
namespace ScreenMark.Recording;
internal static class BackendDependencies
{
    internal static void Validate()
    {
        // The mixed-mode recording library runs in a separate x64 worker.
        // Loading its VC++ DLLs in a native ARM64 process would reject valid
        // dependencies. In that case the worker reports loader errors itself.
        if (RuntimeInformation.ProcessArchitecture != Architecture.X64) return;
        foreach(var name in new[]{"concrt140.dll","vcruntime140.dll","vcruntime140_1.dll","msvcp140.dll","mfplat.dll"})
        {
            var local=Path.Combine(AppContext.BaseDirectory,"RecordingWorker",name);
            if(!NativeLibrary.TryLoad(File.Exists(local)?local:name,out var handle))throw new InvalidOperationException($"Recording dependency unavailable: {name}. Install the official Microsoft Visual C++ x64 runtime / Windows Media Feature Pack. Other PicoPeg features remain available.");
            NativeLibrary.Free(handle);
        }
    }
}

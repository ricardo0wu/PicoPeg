param(
    [string]$Dotnet = 'dotnet',
    [ValidateSet('x64', 'arm64')][string]$Architecture = 'x64'
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$publish = if ($Architecture -eq 'x64') { 'artifacts/publish' } else { 'artifacts/publish-arm64' }
$archive = "PicoPeg-win-$Architecture.zip"
$locks = @('ScreenMark.App/packages.lock.json','ScreenMark.Core/packages.lock.json','ScreenMark.Recording/packages.lock.json','ScreenMark.Recording/Worker/packages.lock.json')
$before = @($locks | ForEach-Object { (Get-FileHash $_ -Algorithm SHA256).Hash })
function Invoke-Dotnet {
    & $Dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed: $LASTEXITCODE" }
}
Invoke-Dotnet run --project ScreenMark.Core.Tests -c Release -p:RestoreLockedMode=true
Invoke-Dotnet run --project ScreenMark.Studio.Tests -c Release -p:RestoreLockedMode=true
Invoke-Dotnet run --project ScreenMark.Recording.Tests -c Release -p:RestoreLockedMode=true
Invoke-Dotnet restore ScreenMark.App --locked-mode
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
Remove-Item "artifacts/$archive","artifacts/$archive.sha256" -ErrorAction SilentlyContinue
Invoke-Dotnet publish ScreenMark.App -c Release -m:1 -r "win-$Architecture" --no-restore --self-contained true -p:RestoreLockedMode=true -p:DebugType=None -p:DebugSymbols=false -o $publish
$after = @($locks | ForEach-Object { (Get-FileHash $_ -Algorithm SHA256).Hash })
if (Compare-Object $before $after) { throw "Lock files changed during packaging" }
foreach ($name in @('ScreenMark.Recording.Worker.exe','ScreenMark.Recording.Worker.exe.config','ScreenRecorderLib.dll','ScreenRecorderLib.LICENSE.txt')) {
    if (!(Test-Path "$publish/RecordingWorker/$name")) { throw "Missing recording worker file: $name" }
}
if (!(Test-Path "$publish/PicoPeg.exe")) { throw 'Missing host executable' }
if (Test-Path "$publish/ScreenRecorderLib.dll") { throw 'Mixed-mode DLL leaked into host directory' }
Copy-Item docs "$publish/docs" -Recurse
Copy-Item licenses "$publish/licenses" -Recurse
Copy-Item ../LICENSE "$publish/LICENSE"
$revision = git rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'Cannot record source commit' }
$dirty = git status --porcelain -- . ../VERSION ../LICENSE
if ($LASTEXITCODE -ne 0) { throw 'Cannot check source state' }
if ($dirty) { $revision += "`nWorking tree modified; test package only" }
$revision | Set-Content "$publish/SOURCE-COMMIT.txt" -Encoding ascii
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path $publish).Path, (Join-Path $PWD "artifacts/$archive"))
$hash = (Get-FileHash "artifacts/$archive" -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $archive" | Set-Content "artifacts/$archive.sha256" -Encoding ascii

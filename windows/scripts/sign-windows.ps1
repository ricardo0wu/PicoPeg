# Assemble only verified SignPath results. This script never publishes a release.
param(
    [Parameter(Mandatory)][ValidateSet('Prepare','Assemble','Finalize')][string]$Phase,
    [Parameter(Mandatory)][ValidateSet('x64','arm64')][string]$Architecture
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$windows = Split-Path $PSScriptRoot -Parent
. (Join-Path $windows 'signing/Verify.ps1')
$version = (Get-Content -Raw -LiteralPath (Join-Path $windows '../VERSION')).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid release version' }
$artifacts = Join-Path $windows 'artifacts'
$work = Join-Path $artifacts ('signing-' + $Architecture)
$publish = Join-Path $artifacts $(if ($Architecture -eq 'x64') { 'publish' } else { 'publish-arm64' })
$builder = Join-Path $PSScriptRoot 'build-installer.py'
$stem = "PicoPeg-v$version-Windows-$Architecture"
$inputApp = Join-Path $work 'request-app'
$signedApp = Join-Path $work 'signed-app'
$inputSetup = Join-Path $work 'request-setup'
$signedSetup = Join-Path $work 'signed-setup'
$release = Join-Path $work 'release'
$portable = Join-Path $work "$stem.zip"
$appFiles = @(Get-PicoPegPaths 'windows-app')
$setupFiles = @(Get-PicoPegPaths 'windows-setup')
$portableFiles = @($appFiles | Where-Object { $_ -ne 'Uninstall.exe' })
$revision = (Get-Content -Raw -LiteralPath (Join-Path $publish 'SOURCE-COMMIT.txt')).Trim()
if ($revision -cnotmatch '^[0-9a-f]{40}$' -or $revision -cne $env:GITHUB_SHA) {
    throw 'Signing requires a clean checkout of the current workflow commit'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem

switch ($Phase) {
    'Prepare' {
        # A fresh runner has no previous signing outputs to fall back to.
        if (Test-Path $work) { throw 'Signing directory already exists' }
        $null = New-Item -ItemType Directory -Path (Join-Path $inputApp 'RecordingWorker') -Force
        foreach ($file in $portableFiles) {
            Copy-Item -LiteralPath (Join-Path $publish $file) -Destination (Join-Path $inputApp $file)
        }
        python $builder --arch $Architecture --export-uninstaller (Join-Path $inputApp 'Uninstall.exe')
        if ($LASTEXITCODE -ne 0) { throw 'Cannot prepare uninstaller' }
        Assert-PicoPegPayload $inputApp $appFiles $version
    }
    'Assemble' {
        Assert-PicoPegPayload $signedApp $appFiles $version -RequireSignature
        foreach ($file in $portableFiles) {
            Copy-Item -LiteralPath (Join-Path $signedApp $file) -Destination (Join-Path $publish $file) -Force
        }
        [IO.Compression.ZipFile]::CreateFromDirectory($publish, $portable)
        python $builder --arch $Architecture --archive $portable --output-dir $work --embed-uninstaller (Join-Path $signedApp 'Uninstall.exe')
        if ($LASTEXITCODE -ne 0) { throw 'Cannot assemble signed app into Setup' }
        $null = New-Item -ItemType Directory -Path $inputSetup
        Move-Item -LiteralPath (Join-Path $work "$stem-Setup.exe") -Destination (Join-Path $inputSetup $setupFiles[0])
        Assert-PicoPegPayload $inputSetup $setupFiles $version
    }
    'Finalize' {
        Assert-PicoPegPayload $signedSetup $setupFiles $version -RequireSignature
        $check = Join-Path $work 'verify-zip'
        [IO.Compression.ZipFile]::ExtractToDirectory($portable, $check)
        Assert-PicoPegPayload $check $portableFiles $version -RequireSignature -AllowRuntimeFiles
        $null = New-Item -ItemType Directory -Path $release
        Copy-Item -LiteralPath $portable -Destination $release
        Copy-Item -LiteralPath (Join-Path $signedSetup $setupFiles[0]) -Destination (Join-Path $release "$stem-Setup.exe")
        $hashes = foreach ($file in @("$stem.zip","$stem-Setup.exe")) {
            $hash = (Get-FileHash (Join-Path $release $file) -Algorithm SHA256).Hash.ToLowerInvariant()
            "$hash  $file"
        }
        $hashes | Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding ascii
    }
}

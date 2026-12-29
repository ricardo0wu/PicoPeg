# Used on both sides of the signing boundary. No tokens or keys are needed.
function Get-PicoPegPaths {
    param([ValidateSet('windows-app','windows-setup')][string]$Configuration)
    [xml]$policy = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot ($Configuration + '.xml'))
    $paths = @($policy.'artifact-configuration'.'zip-file'.'pe-file' | ForEach-Object { $_.path })
    if (!$paths.Count) { throw 'Empty signing allowlist' }
    foreach ($path in $paths) {
        if ($path -cnotmatch '^(RecordingWorker/)?[A-Za-z0-9.-]+\.(dll|exe)$') { throw ('Invalid signing path ' + $path) }
    }
    return $paths
}

function Assert-PicoPegPayload {
    param(
        [Parameter(Mandatory)][string]$Directory,
        [Parameter(Mandatory)][string[]]$Expected,
        [Parameter(Mandatory)][string]$Version,
        [switch]$RequireSignature,
        [switch]$AllowRuntimeFiles
    )
    $base = (Get-Item -LiteralPath $Directory).FullName
    if (!$AllowRuntimeFiles) {
        $actual = @(Get-ChildItem -LiteralPath $base -Force -Recurse -File |
            ForEach-Object { $_.FullName.Substring($base.Length + 1).Replace('\','/') })
        if (!$actual.Count -or (Compare-Object -ReferenceObject $Expected -DifferenceObject $actual -CaseSensitive)) {
            throw 'Signing payload differs from the exact allowlist'
        }
    }
    foreach ($name in $Expected) {
        $file = Get-Item -LiteralPath (Join-Path $base $name)
        if ($file.VersionInfo.ProductName -cne 'PicoPeg' -or $file.VersionInfo.ProductVersion -cne $Version) {
            throw ('Wrong product name or version for ' + $name)
        }
        if (!$RequireSignature) { continue }
        $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
        if ($signature.Status -ne 'Valid' -or $signature.SignatureType -ne 'Authenticode' -or
            !$signature.SignerCertificate -or !$signature.TimeStamperCertificate) {
            throw ('Expected valid, timestamped Authenticode signature for ' + $name + ', got ' + $signature.Status)
        }
        if ([string]::IsNullOrWhiteSpace($env:SIGNPATH_SIGNER_SUBJECT) -or
            $signature.SignerCertificate.Subject -cne $env:SIGNPATH_SIGNER_SUBJECT) {
            throw ('Unexpected signing certificate for ' + $name)
        }
    }
}

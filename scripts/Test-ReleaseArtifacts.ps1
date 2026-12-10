#Requires -Version 7.0

[CmdletBinding()]
param(
    [ValidateSet('x64','x86','ARM64')][string[]]$Architecture = @('x64','x86','ARM64')
)

. "$PSScriptRoot/Development.ps1"
$root = Join-Path $script:ProjectRoot "artifacts/release/$script:ProjectVersion"
foreach ($target in $Architecture) {
    $folder = Join-Path $root $target.ToLowerInvariant()
    $names = Get-ReleaseArtifactNames -Architecture $target
    $setup = Get-Item -LiteralPath (Join-Path $folder $names.Setup)
    if ($setup.VersionInfo.ProductVersion.Trim() -ne $script:ProjectVersion) {
        throw "Unexpected installer version: $($setup.Name)"
    }

    $hash = (Get-FileHash -LiteralPath $setup.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $entries = @(Get-Content -LiteralPath (Join-Path $folder $names.Checksums))
    if ($entries.Count -ne 1 -or $entries[0] -cne "$hash  $($setup.Name)") {
        throw "Unexpected installer checksum manifest: $($setup.Name)"
    }

    $signature = (Get-AuthenticodeSignature -FilePath $setup.FullName).Status.ToString()
    if ($signature -ne 'NotSigned') { throw "Unexpected Alpha installer signature status: $signature" }
    [pscustomobject]@{ Architecture=$target; Setup=$setup.Name; SetupSignature=$signature; Sha256Verified=$true }
}

#Requires -Version 7.0

[CmdletBinding()]
param(
    [ValidateSet('x64','x86','ARM64')][string]$Architecture = 'x64',
    [Parameter(Mandatory)][string]$Compiler
)

. "$PSScriptRoot/Development.ps1"
$arch = $Architecture.ToLowerInvariant()
$names = Get-ReleaseArtifactNames -Architecture $Architecture
$release = [IO.Directory]::CreateDirectory((Join-Path $script:ProjectRoot "artifacts/release/$script:ProjectVersion/$arch"))
$payload = & "$PSScriptRoot/Publish-Portable.ps1" -Architecture $Architecture -Installed
& "$PSScriptRoot/Create-Installer.ps1" -Architecture $Architecture -Payload $payload -OutputDirectory $release.FullName -Compiler $Compiler
$setup = Join-Path $release.FullName $names.Setup
$hash = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $($names.Setup)" | Set-Content -LiteralPath (Join-Path $release.FullName $names.Checksums) -Encoding ascii
Write-Host "Release artifacts: $($release.FullName)"

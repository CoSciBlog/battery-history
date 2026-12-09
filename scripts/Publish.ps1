#Requires -Version 7.0

[CmdletBinding()]
param(
    [ValidateSet('x64','x86','ARM64')][string]$Architecture = 'x64',
    [string]$Compiler
)

. "$PSScriptRoot/Development.ps1"
$arch = $Architecture.ToLowerInvariant()
$names = Get-ReleaseArtifactNames -Architecture $Architecture
$release = [IO.Directory]::CreateDirectory((Join-Path $script:ProjectRoot "artifacts/release/$script:ProjectVersion/$arch"))
$zip = Join-Path $release.FullName $names.Portable
$payload = & "$PSScriptRoot/Publish-Portable.ps1" -Architecture $Architecture
Add-Type -AssemblyName System.IO.Compression.FileSystem
$pending = $zip + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
try {
    [IO.Compression.ZipFile]::CreateFromDirectory($payload, $pending, [IO.Compression.CompressionLevel]::Fastest, $false)
    [IO.File]::Move($pending, $zip, $true)
} finally { [IO.File]::Delete($pending) }
$files = @($zip)
if ($Compiler) {
    $installed = & "$PSScriptRoot/Publish-Portable.ps1" -Architecture $Architecture -Installed
    & "$PSScriptRoot/Create-Installer.ps1" -Architecture $Architecture -Payload $installed -OutputDirectory $release.FullName -Compiler $Compiler
    $files += Join-Path $release.FullName $names.Setup
}
$files | ForEach-Object {
    $item = Get-FileHash -LiteralPath $_ -Algorithm SHA256
    "$($item.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_))"
} | Set-Content -LiteralPath (Join-Path $release.FullName $names.Checksums) -Encoding ascii
Write-Host "Release artifacts: $($release.FullName)"

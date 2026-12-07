#Requires -Version 7.0

[CmdletBinding()]
param(
    [ValidateSet('x64','x86','ARM64')][string]$Architecture = 'x64',
    [string]$Compiler
)

. "$PSScriptRoot/Development.ps1"
$arch = $Architecture.ToLowerInvariant()
$release = [IO.Directory]::CreateDirectory((Join-Path $script:ProjectRoot "artifacts/release/$script:ProjectVersion/$arch"))
$zip = Join-Path $release.FullName "BatteryHistory-Portable-$arch.zip"
$installer = Join-Path $release.FullName "BatteryHistory-Setup-$arch.exe"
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
    $files += $installer
}
$files | ForEach-Object {
    $item = Get-FileHash -LiteralPath $_ -Algorithm SHA256
    "$($item.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_))"
} | Set-Content -LiteralPath (Join-Path $release.FullName 'SHA256SUMS.txt') -Encoding ascii
Write-Host "Release artifacts: $($release.FullName)"

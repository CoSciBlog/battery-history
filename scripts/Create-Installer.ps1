#Requires -Version 7.0

[CmdletBinding()]
param(
    [ValidateSet('x64','x86','ARM64')][string]$Architecture = 'x64',
    [Parameter(Mandatory)][string]$Payload,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$Compiler = 'ISCC.exe'
)

. "$PSScriptRoot/Development.ps1"
$payloadPath = (Get-Item -LiteralPath $Payload).FullName
$output = [IO.Directory]::CreateDirectory($OutputDirectory).FullName
if (-not (Test-Path -LiteralPath (Join-Path $payloadPath 'BatteryHistory.installed') -PathType Leaf) -or
    (Test-Path -LiteralPath (Join-Path $payloadPath 'BatteryHistory.portable'))) {
    throw 'The installer requires a published installed-mode payload.'
}
$machines = @{ x64 = 0x8664; x86 = 0x14c; ARM64 = 0xaa64 }
foreach ($file in @('BatteryHistory.Desktop.exe','Collector/BatteryHistory.Collector.exe','LocalApi/BatteryHistory.LocalApi.exe')) {
    $bytes = [IO.File]::ReadAllBytes((Join-Path $payloadPath $file))
    $offset = [BitConverter]::ToInt32($bytes, 60)
    if ([BitConverter]::ToUInt32($bytes, $offset) -ne 0x4550 -or
        [BitConverter]::ToUInt16($bytes, $offset + 4) -ne $machines[$Architecture]) {
        throw "Wrong PE target: $file"
    }
}
foreach ($folder in @('data','config','logs','backups')) {
    if (Test-Path -LiteralPath (Join-Path $payloadPath $folder)) { throw "Installer payload contains local state: $folder" }
}
if (Get-ChildItem -LiteralPath $payloadPath -Recurse -File | Where-Object Name -Match '\.sqlite(?:$|-)|^local-api\.json$' | Select-Object -First 1) {
    throw 'The installer payload contains a local database or API configuration.'
}
$architectureRule = @{ x64 = 'x64compatible'; x86 = 'x86compatible'; ARM64 = 'arm64' }[$Architecture]
$names = Get-ReleaseArtifactNames -Architecture $Architecture
$installerBase = [IO.Path]::GetFileNameWithoutExtension($names.Setup)
$arguments = @('/Q', "/DPayloadRoot=$payloadPath", "/DReleaseVersion=$script:ProjectVersion", "/DAllowedArchitecture=$architectureRule", "/O$output",
    "/F$installerBase")
if ($Architecture -ne 'x86') { $arguments += '/DInstall64=1' }
& $Compiler @arguments (Join-Path $script:ProjectRoot 'installer/BatteryHistory.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed ($LASTEXITCODE)." }

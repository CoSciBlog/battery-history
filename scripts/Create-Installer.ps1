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
if (-not (Test-Path -LiteralPath (Join-Path $payloadPath 'Collector/BatteryHistory.Collector.exe')) -or
    (Test-Path -LiteralPath (Join-Path $payloadPath 'BatteryHistory.portable'))) {
    throw 'The installer requires a published installed-mode payload.'
}
$architectureRule = @{ x64 = 'x64compatible'; x86 = 'x86compatible'; ARM64 = 'arm64' }[$Architecture]
$names = Get-ReleaseArtifactNames -Architecture $Architecture
$installerBase = [IO.Path]::GetFileNameWithoutExtension($names.Setup)
$arguments = @('/Q', "/DPayloadRoot=$payloadPath", "/DReleaseVersion=$script:ProjectVersion", "/DAllowedArchitecture=$architectureRule", "/O$output",
    "/F$installerBase")
if ($Architecture -ne 'x86') { $arguments += '/DInstall64=1' }
& $Compiler @arguments (Join-Path $script:ProjectRoot 'installer/BatteryHistory.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed ($LASTEXITCODE)." }

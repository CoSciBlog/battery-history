[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')][string]$Configuration = 'Debug',
    [switch]$Coverage,
    [switch]$NoBuild
)

. "$PSScriptRoot/Development.ps1"

$results = Join-Path $script:ProjectRoot "artifacts/TestResults/$Configuration"
$arguments = @('test', '--solution', $script:Solution, '--configuration', $Configuration,
    '-p:Platform=x64', "-p:RestoreConfigFile=$script:PackageConfig",
    '--results-directory', $results, '--results-directory-layout', 'per-module')
if ($NoBuild) { $arguments += '--no-build' }
$arguments += @('--', '--report-trx')
if ($Coverage) { $arguments += @('--coverlet', '--coverlet-output-format', 'cobertura') }
Invoke-ProjectDotnet -Arguments $arguments

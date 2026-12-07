[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')][string]$Configuration = 'Debug',
    [ValidateSet('x86','x64','ARM64')][string]$Architecture = 'x64',
    [switch]$NoRestore
)

. "$PSScriptRoot/Development.ps1"

$arguments = @('build', $script:Solution, '--configuration', $Configuration, "-p:Platform=$Architecture")
if ($NoRestore) {
    $arguments += '--no-restore'
} else {
    $arguments += "-p:RestoreConfigFile=$script:PackageConfig"
}
Invoke-ProjectDotnet -Arguments $arguments

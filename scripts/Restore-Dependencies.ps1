[CmdletBinding()]
param([ValidateSet('x86','x64','ARM64')][string]$Architecture = 'x64')

. "$PSScriptRoot/Development.ps1"

Invoke-ProjectDotnet -Arguments @('restore', $script:Solution, '--configfile', $script:PackageConfig, "-p:Platform=$Architecture")

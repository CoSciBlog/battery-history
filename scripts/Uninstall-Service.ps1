#Requires -Version 5.1

[CmdletBinding(SupportsShouldProcess)]
param([string]$CollectorExecutable)

& "$PSScriptRoot/Uninstall-CollectorService.ps1" @PSBoundParameters

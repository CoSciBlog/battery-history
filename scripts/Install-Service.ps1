#Requires -Version 5.1

[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$CollectorExecutable,
    [Parameter(Mandatory)][string]$OperatorSid,
    [switch]$StartNow
)

& "$PSScriptRoot/Install-CollectorService.ps1" @PSBoundParameters

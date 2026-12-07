#Requires -Version 5.1

[CmdletBinding(SupportsShouldProcess)]
param([string]$CollectorExecutable)

$ErrorActionPreference = 'Stop'
$name = 'Battery History Collector'
$service = Get-Service -Name $name -ErrorAction SilentlyContinue
if (-not $service) { Write-Host 'The Collector service is already absent.'; return }
if ($CollectorExecutable) {
    $registration = Get-CimInstance Win32_Service -Filter "Name='Battery History Collector'"
    $location = [IO.Path]::GetFullPath($CollectorExecutable)
    if ($registration.PathName -notmatch ('^"' + [regex]::Escape($location) + '" --Pipe:ClientSid=S-1-[0-9-]+$')) {
        throw 'The registered service belongs to another installation.'
    }
}

$principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) -and -not $WhatIfPreference) {
    throw 'Open an elevated PowerShell session to uninstall the Collector service.'
}
if ($PSCmdlet.ShouldProcess($name, 'Stop and unregister the service')) {
    if ($service.Status -ne 'Stopped') { Stop-Service -Name $name }
    $sc = Join-Path ([Environment]::SystemDirectory) 'sc.exe'
    & $sc delete $name
    if ($LASTEXITCODE) { throw "Service unregistration failed ($LASTEXITCODE)." }
}

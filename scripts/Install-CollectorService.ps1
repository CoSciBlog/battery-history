#Requires -Version 5.1

[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$CollectorExecutable,
    [Parameter(Mandatory)][string]$OperatorSid,
    [switch]$StartNow,
    [switch]$Update,
    [switch]$StopForUpdate
)

$ErrorActionPreference = 'Stop'
$name = 'Battery History Collector'
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) -and -not $WhatIfPreference) {
    throw 'Open an elevated PowerShell session to install the Collector service.'
}

$operator = [Security.Principal.SecurityIdentifier]::new($OperatorSid)
if (-not $operator.IsAccountSid()) { throw 'OperatorSid must be a Windows user account SID.' }
$binary = Get-Item -LiteralPath $CollectorExecutable
if ($binary.PSIsContainer -or $binary.Name -ne 'BatteryHistory.Collector.exe') {
    throw 'Specify the installed BatteryHistory.Collector.exe.'
}

$trustedRoots = @('ProgramFiles', 'ProgramFilesX86') | ForEach-Object {
    [Environment]::GetFolderPath([Environment+SpecialFolder]$_)
} | Where-Object { $_ }
if (-not ($trustedRoots | Where-Object {
    $binary.FullName.StartsWith($_.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)
})) {
    throw 'Copy the Collector distribution to an administrator-managed folder under Program Files first.'
}
$part = $binary
while ($part) {
    if ($part.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw 'The Collector executable path must not use a reparse point.'
    }
    $part = if ($part -is [IO.FileInfo]) { $part.Directory } else { $part.Parent }
}
$existing = Get-Service -Name $name -ErrorAction SilentlyContinue
if ($existing) {
    if (-not $Update) { throw 'The Collector service is already registered.' }
    $registration = Get-CimInstance Win32_Service -Filter "Name='Battery History Collector'"
    if ($registration.StartName -notin @('NT AUTHORITY\LocalService','LocalService') -or
        $registration.PathName -notmatch ('^"' + [regex]::Escape($binary.FullName) + '" --Pipe:ClientSid=S-1-[0-9-]+$')) {
        throw 'The existing service must use this Collector and LocalService.'
    }
}
if ($StopForUpdate) {
    if ($existing -and $existing.Status -ne 'Stopped' -and $PSCmdlet.ShouldProcess($name, 'Stop the installed Collector for update')) {
        Stop-Service -Name $name
        $existing.WaitForStatus([ServiceProcess.ServiceControllerStatus]::Stopped, [TimeSpan]::FromSeconds(30))
    }
    return
}
if ($existing -and $existing.Status -ne 'Stopped') { throw 'Stop the Collector before changing its registration.' }

$data = Join-Path ([Environment]::GetFolderPath('CommonApplicationData')) 'BatteryHistory'
if (-not $PSCmdlet.ShouldProcess($name, "Register an automatic LocalService service and protect $data")) { return }
$alreadyExists = Test-Path -LiteralPath $data
$directory = [IO.Directory]::CreateDirectory($data)
if ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw 'The service data directory must not use a reparse point.'
}
if ($alreadyExists) {
    $owner = (Get-Acl -LiteralPath $data).GetOwner([Security.Principal.SecurityIdentifier]).Value
    if ($owner -notin @('S-1-5-32-544','S-1-5-18')) { throw 'Existing service data must be administrator-owned.' }
}

$acl = [Security.AccessControl.DirectorySecurity]::new()
$acl.SetAccessRuleProtection($true, $false)
$inheritance = [Security.AccessControl.InheritanceFlags]'ContainerInherit, ObjectInherit'
foreach ($entry in @(
    @{ Sid = 'S-1-5-18'; Rights = 'FullControl' }
    @{ Sid = 'S-1-5-32-544'; Rights = 'FullControl' }
    @{ Sid = 'S-1-5-19'; Rights = 'Modify' }
)) {
    $sid = [Security.Principal.SecurityIdentifier]::new($entry.Sid)
    $rule = [Security.AccessControl.FileSystemAccessRule]::new(
        $sid, $entry.Rights, $inheritance, [Security.AccessControl.PropagationFlags]::None, 'Allow')
    $acl.AddAccessRule($rule)
}
$acl.SetOwner([Security.Principal.SecurityIdentifier]::new('S-1-5-32-544'))
Set-Acl -LiteralPath $data -AclObject $acl

$sc = Join-Path ([Environment]::SystemDirectory) 'sc.exe'
$command = '"' + $binary.FullName + '" --Pipe:ClientSid=' + $operator.Value
$verb = if ($existing) { 'config' } else { 'create' }
& $sc $verb $name binPath= $command start= auto obj= 'NT AUTHORITY\LocalService'
if ($LASTEXITCODE) { throw "Service registration failed ($LASTEXITCODE)." }
try {
    & $sc failure $name reset= 86400 actions= 'restart/5000/restart/15000/restart/60000'
    if ($LASTEXITCODE) { throw "Service recovery configuration failed ($LASTEXITCODE)." }
    & $sc failureflag $name 1
    if ($LASTEXITCODE) { throw "Service failure configuration failed ($LASTEXITCODE)." }
    if ($StartNow) { Start-Service -Name $name }
} catch {
    if (-not $existing) { & $sc delete $name | Out-Host }
    throw
}

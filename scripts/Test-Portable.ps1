#Requires -Version 7.0

[CmdletBinding()]
param([Parameter(Mandatory)][string]$Package, [switch]$VerifyExport)

. "$PSScriptRoot/Development.ps1"
$packagePath = (Get-Item -LiteralPath $Package).FullName
if (-not (Test-Path -LiteralPath (Join-Path $packagePath 'BatteryHistory.portable'))) { throw 'Build a portable package first.' }
$root = Join-Path $script:ProjectRoot ('artifacts/portable-tests/' + [Guid]::NewGuid().ToString('N').Substring(0, 10))
[IO.Directory]::CreateDirectory($root) | Out-Null
if (Test-Path -LiteralPath (Join-Path $packagePath 'config/desktop.lock')) { throw 'Use an unused portable package.' }
Get-ChildItem -LiteralPath $packagePath | Copy-Item -Destination $root -Recurse
$config = Join-Path $root 'config'
[IO.Directory]::CreateDirectory($config) | Out-Null
'{"Recording":{"SampleSeconds":1,"HeartbeatSeconds":2}}' | Set-Content -LiteralPath (Join-Path $config 'collector.json')
$desktop = Join-Path $root 'BatteryHistory.Desktop.exe'
$collectorFile = Join-Path $root 'Collector/BatteryHistory.Collector.exe'
$window = $null
$duplicate = $null
try {
    $arguments = @('--smoke-test','--verify-portable','--verify-collector','--verify-tray','--verify-version',$script:ProjectVersion)
    if ($VerifyExport) { $arguments += '--verify-export' }
    $window = Start-Process -FilePath $desktop -WorkingDirectory $root -ArgumentList $arguments -PassThru
    $lease = Join-Path $config 'desktop.lock'
    $deadline = (Get-Date).AddSeconds(40)
    while (-not $window.HasExited -and -not (Test-Path -LiteralPath $lease) -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 150
    }
    if ($window.HasExited -or -not (Test-Path -LiteralPath $lease)) { throw "Portable instance failed to claim its root. Evidence: $root" }
    $duplicate = Start-Process -FilePath $desktop -WorkingDirectory $root -PassThru
    if (-not $duplicate.WaitForExit(12000) -or $duplicate.ExitCode -ne 0 -or $window.HasExited) {
        throw "Duplicate instance did not exit cleanly while the first was running. Evidence: $root"
    }
    if (-not $window.WaitForExit(90000) -or $window.ExitCode -ne 0) { throw "Portable desktop failed. Evidence: $root" }
    $log = Get-ChildItem -LiteralPath (Join-Path $root 'logs') -Filter 'desktop-*.jsonl' | Select-Object -First 1
    $events = @('Portable tray recording verification passed', 'Desktop smoke test passed')
    if ($VerifyExport) { $events += 'Battery history CSV export verification passed' }
    foreach ($event in $events) {
        if (-not $log -or -not (Select-String -LiteralPath $log.FullName -SimpleMatch $event)) {
            throw "Could not verify '$event'. Evidence: $root"
        }
    }
    foreach ($path in @('data/battery-history.sqlite','config','logs','backups')) {
        if (-not (Test-Path -LiteralPath (Join-Path $root $path))) { throw "Portable component missing $path. Evidence: $root" }
    }
    $deadline = (Get-Date).AddSeconds(12)
    do {
        $child = Get-Process -Name 'BatteryHistory.Collector' -ErrorAction SilentlyContinue | Where-Object Path -EQ $collectorFile
        if (-not $child) { break }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $deadline)
    if ($child) { throw "Portable Collector stayed active after its Desktop exited. Evidence: $root" }
    $collectorLog = Get-ChildItem -LiteralPath (Join-Path $root 'logs') -Filter 'collector-*.jsonl' | Select-Object -First 1
    if (!$collectorLog -or (Select-String -LiteralPath $collectorLog.FullName -SimpleMatch 'Collector stopped unexpectedly')) {
        throw "Portable Collector did not shut down cleanly. Evidence: $root"
    }
    [pscustomobject]@{ PortableTray = $true; RecordingWhileHidden = $true; DuplicateExited = $true;
        DirectoryLayout = $true; CollectorStoppedOnQuit = $true; VerifiedExport = [bool]$VerifyExport; Evidence = $root } | ConvertTo-Json
} finally {
    foreach ($process in @($duplicate, $window)) {
        if ($process) {
            if (-not $process.HasExited) { $process.Kill(); $null = $process.WaitForExit(5000) }
            $process.Dispose()
        }
    }
}

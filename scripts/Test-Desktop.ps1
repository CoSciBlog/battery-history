#Requires -Version 7.0

[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [ValidateSet('x64', 'x86', 'ARM64')][string]$Architecture = 'x64',
    [switch]$VerifyTray,
    [switch]$VerifyHardware,
    [switch]$VerifyApplications,
    [switch]$VerifyAnalysis,
    [switch]$VerifyAgent,
    [switch]$VerifySurfaces,
    [switch]$VerifyBenchmarks,
    [switch]$VerifyNotification,
    [string]$ReportFile
)

. "$PSScriptRoot/Development.ps1"
$rid = "win-$($Architecture.ToLowerInvariant())"
$folder = "bin/$Architecture/$Configuration/net10.0-windows10.0.19041.0/$rid"
$collector = Join-Path $script:ProjectRoot "src/BatteryHistory.Collector/$folder/BatteryHistory.Collector.exe"
$desktop = Join-Path $script:ProjectRoot "src/BatteryHistory.Desktop/$folder/BatteryHistory.Desktop.exe"
$diagnostics = Join-Path $script:ProjectRoot "src/BatteryHistory.Diagnostics/$folder/BatteryHistory.Diagnostics.exe"
foreach ($path in @($collector, $desktop, $diagnostics)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Build $Architecture $Configuration first." }
}

$instance = 'verify-ui-' + [Guid]::NewGuid().ToString('N').Substring(0, 10)
$root = Join-Path $script:ProjectRoot "artifacts/desktop-tests/$instance"
[IO.Directory]::CreateDirectory($root) | Out-Null
$child = $null
$window = $null
$agent = $null

try {
    $hostArguments = @(('"{0}"' -f "--StorageRoot=$root"), "--Pipe:Instance=$instance",
        '--Recording:SampleSeconds=1', '--Recording:HeartbeatSeconds=2', '--RunSeconds=85')
    $child = Start-Process -FilePath $collector -ArgumentList $hostArguments -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $root 'collector.stdout.log') -RedirectStandardError (Join-Path $root 'collector.stderr.log')
    $snapshot = $null
    $deadline = (Get-Date).AddSeconds(25)
    while (-not $snapshot -and -not $child.HasExited -and (Get-Date) -lt $deadline) {
        $sample = & $diagnostics --ipc --instance $instance --limit 3
        if ($LASTEXITCODE -eq 0) { $snapshot = ($sample | ConvertFrom-Json).Snapshot }
        if (-not $snapshot) { Start-Sleep -Milliseconds 250 }
    }
    if (-not $snapshot) { throw "Collector did not deliver a live sample. Evidence: $root" }
    $arguments = @('--smoke-test', '--verify-collector', '--verify-recording', '--german', '--instance', $instance, '--storage-root', ('"{0}"' -f $root))
    if ($VerifyTray) { $arguments += '--verify-tray' }
    if ($VerifyHardware) { $arguments += '--verify-hardware' }
    if ($VerifyApplications) { $arguments += '--verify-applications' }
    if ($VerifyAnalysis) { $arguments += '--verify-analysis' }
    if ($VerifySurfaces) { $arguments += '--verify-surfaces' }
    if ($VerifyBenchmarks) { $arguments += '--verify-benchmarks' }
    if ($VerifyNotification) { $arguments += '--verify-notification' }
    if ($ReportFile) { $arguments += @('--verify-report', ('"{0}"' -f (Get-Item -LiteralPath $ReportFile).FullName)) }
    if ($VerifyAgent) {
        $arguments += @('--verify-agent', '--verify-hardware')
        $agentArgs = @('--session-agent', '--instance', $instance, '--storage-root', ('"{0}"' -f $root))
        $agent = Start-Process -FilePath $desktop -ArgumentList $agentArgs -WindowStyle Hidden -PassThru
    }
    $window = Start-Process -FilePath $desktop -ArgumentList $arguments -PassThru
    if (-not $window.WaitForExit(65000)) { throw "Desktop smoke test timed out. Evidence: $root" }
    if ($window.ExitCode -ne 0) { throw "Desktop exited $($window.ExitCode). Evidence: $root" }
    $log = Get-ChildItem (Join-Path $root 'logs') -Filter 'desktop-*.jsonl' | Select-Object -First 1
    if (-not $log -or -not (Select-String -LiteralPath $log.FullName -SimpleMatch 'Desktop smoke test passed')) {
        throw "Desktop smoke test completion was not logged. Evidence: $root"
    }
    $first = & $diagnostics --ipc --instance $instance --limit 3
    if ($LASTEXITCODE -ne 0 -or $child.HasExited) { throw "Collector stopped when Desktop exited. Evidence: $root" }
    Start-Sleep -Seconds 2
    $after = & $diagnostics --ipc --instance $instance --limit 3
    if ($LASTEXITCODE -ne 0 -or $child.HasExited -or
        ($after | ConvertFrom-Json).Snapshot.CapturedAt -le ($first | ConvertFrom-Json).Snapshot.CapturedAt) {
        throw "The Collector did not commit another measurement after Desktop exited. Evidence: $root"
    }
    $checks = [ordered]@{
        Architecture = $Architecture
        Configuration = $Configuration
        RealPresence = $snapshot.Presence
        RealSource = ($after | ConvertFrom-Json).Snapshot.Source
        PhysicalBatteries = @(($after | ConvertFrom-Json).Snapshot.Batteries).Count
        CollectorContinuedAfterDesktopExit = $true
        VerifiedNotificationArea = [bool]$VerifyTray
        VerifiedHardware = [bool]($VerifyHardware -or $VerifyAgent)
        VerifiedApplications = [bool]$VerifyApplications
        VerifiedAnalysis = [bool]$VerifyAnalysis
        VerifiedAgent = [bool]$VerifyAgent
        VerifiedSurfaces = [bool]$VerifySurfaces
        VerifiedBenchmarks = [bool]$VerifyBenchmarks
        VerifiedNotification = [bool]$VerifyNotification
        VerifiedReportAndBackups = [bool]$ReportFile
    }
    $checks | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $root 'verification.json') -Encoding utf8
    $checks | ConvertTo-Json
    Write-Host "Evidence: $root"
} finally {
    foreach ($process in @($window, $agent, $child)) {
        if ($process -and -not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
        if ($process) { $process.Dispose() }
    }
}

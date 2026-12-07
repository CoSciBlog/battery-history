#Requires -Version 7.0

[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [ValidateSet('x64', 'x86', 'ARM64')][string]$Architecture = 'x64'
)

. "$PSScriptRoot/Development.ps1"

$rid = "win-$($Architecture.ToLowerInvariant())"
$ridFolder = "bin/$Architecture/$Configuration/net10.0-windows10.0.19041.0/$rid"
$collector = Join-Path $script:ProjectRoot "src/BatteryHistory.Collector/$ridFolder/BatteryHistory.Collector.exe"
$diagnostics = Join-Path $script:ProjectRoot "src/BatteryHistory.Diagnostics/$ridFolder/BatteryHistory.Diagnostics.exe"
if (-not (Test-Path -LiteralPath $collector) -or -not (Test-Path -LiteralPath $diagnostics)) {
    throw "Build the Collector and Diagnostics for $Architecture first."
}

$instance = 'verify-' + [Guid]::NewGuid().ToString('N').Substring(0, 12)
$root = Join-Path $script:ProjectRoot "artifacts/collector-tests/$instance"
[IO.Directory]::CreateDirectory($root) | Out-Null
$database = Join-Path $root 'data/battery-history.sqlite'
$child = $null

function Start-TestCollector {
    param([int]$Seconds, [string]$Label)
    $arguments = @(('"--StorageRoot=' + $root + '"'), "--Pipe:Instance=$instance",
        '--Recording:SampleSeconds=1', '--Recording:HeartbeatSeconds=2', "--RunSeconds=$Seconds")
    Start-Process -FilePath $collector -ArgumentList $arguments -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $root "$Label.stdout.log") -RedirectStandardError (Join-Path $root "$Label.stderr.log")
}

function Invoke-Diagnostics {
    param([string[]]$Arguments)
    $result = & $diagnostics @Arguments
    if ($LASTEXITCODE -ne 0) {
        $result | Set-Content -LiteralPath (Join-Path $root 'last-diagnostic-error.json') -Encoding utf8
        throw "Diagnostics $($Arguments[0]) failed ($LASTEXITCODE). Output: $root"
    }
    $result | ConvertFrom-Json
}

function Stop-TestOnTimeout {
    param([Diagnostics.Process]$Process)
    if (-not $Process.WaitForExit(25000)) { throw "Collector did not finish in time. Output: $root" }
    if ($Process.ExitCode -ne 0) { throw "Collector exited $($Process.ExitCode). Output: $root" }
}

function Wait-TestCollector {
    param([Diagnostics.Process]$Process)
    $stopwatch = [Diagnostics.Stopwatch]::StartNew()
    do {
        if ($Process.HasExited) { throw "Collector exited before IPC became available. Output: $root" }
        try {
            $live = Invoke-Diagnostics -Arguments @('--ipc', '--instance', $instance, '--limit', '10')
            if ($live.Snapshot) { return $live }
        } catch {
            Write-Verbose $_.Exception.Message
        }
        Start-Sleep -Milliseconds 500
    } while ($stopwatch.Elapsed.TotalSeconds -lt 30)
    throw "No committed observation became available over IPC. Output: $root"
}

try {
    $child = Start-TestCollector -Seconds 50 -Label 'first'
    $live = Wait-TestCollector -Process $child
    if (-not $live.Snapshot -or $live.Demo) { throw 'No real provider snapshot over IPC.' }
    $null = Invoke-Diagnostics -Arguments @('--end-session', '--instance', $instance)
    # Simulate a process crash after a committed observation on this isolated database.
    Start-Sleep -Seconds 2
    if ($child.HasExited) { throw 'Collector exited before the crash simulation.' }
    $child.Kill()
    $child.WaitForExit()
    $child.Dispose()
    $child = $null

    $child = Start-TestCollector -Seconds 16 -Label 'restart'
    $restarted = Wait-TestCollector -Process $child
    Stop-TestOnTimeout -Process $child
    $stored = Invoke-Diagnostics -Arguments @('--db', $database, '--limit', '30')
    if ($stored.Details.Database.SchemaVersion -lt 4 -or $stored.Details.Database.Samples -lt 3 -or
        $stored.Details.Integrity -notcontains 'ok' -or
        -not ($stored.Details.Sessions | Where-Object EndReason -EQ 'Interrupted') -or
        -not ($stored.Details.Sessions | Where-Object EndReason -EQ 'Manual') -or
        -not ($stored.Details.Sessions | Where-Object EndReason -EQ 'CollectorStopped')) {
        throw "Unexpected history or session results. Output: $root"
    }
    $checks = [ordered]@{
        Architecture = $restarted.ProcessArchitecture
        Presence = $live.Snapshot.Presence
        Source = $live.Snapshot.Source
        PhysicalBatteries = @($live.Snapshot.Batteries).Count
        Samples = $stored.Details.Database.Samples
        Sessions = @($stored.Details.Sessions).Count
        Integrity = $stored.Details.Integrity
        CollectorRestartVerified = $true
        ManualAndGracefulStopVerified = $true
    }
    $checks | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $root 'verification.json') -Encoding utf8
    $checks | ConvertTo-Json
    Write-Host "Evidence: $root"
} finally {
    if ($child -and -not $child.HasExited) {
        $child.Kill()
        $child.WaitForExit()
    }
    if ($child) { $child.Dispose() }
}

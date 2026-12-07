#Requires -Version 7.0

[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [ValidateRange(10,300)][int]$Seconds = 20,
    [ValidateSet('Baseline','Collector','Tray','Desktop','Widget','Overlay')][string[]]$Scenarios = @('Baseline','Collector','Tray','Desktop','Widget','Overlay')
)

. "$PSScriptRoot/Development.ps1"
$folder = "bin/x64/$Configuration/net10.0-windows10.0.19041.0/win-x64"
$collector = Join-Path $script:ProjectRoot "src/BatteryHistory.Collector/$folder/BatteryHistory.Collector.exe"
$desktop = Join-Path $script:ProjectRoot "src/BatteryHistory.Desktop/$folder/BatteryHistory.Desktop.exe"
$evidence = [IO.Directory]::CreateDirectory((Join-Path $script:ProjectRoot ('artifacts/performance/' + [Guid]::NewGuid().ToString('N').Substring(0,10)))).FullName
if (-not (Test-Path -LiteralPath $collector) -or -not (Test-Path -LiteralPath $desktop)) { throw 'Build x64 first.' }

function Measure-ProcessState([Diagnostics.Process]$process) {
    $process.Refresh()
    if ($process.HasExited) { throw 'A benchmark process exited early.' }
    $raw = Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$($process.Id)" | Select-Object -First 1
    [pscustomobject]@{
        Cpu = $process.TotalProcessorTime.TotalSeconds; Work = $process.WorkingSet64
        Private = $process.PrivateMemorySize64; Threads = $process.Threads.Count
        Read = $raw.IOReadBytesPersec; Write = $raw.IOWriteBytesPersec
    }
}
function Get-SystemCpu {
    (Get-CimInstance Win32_PerfFormattedData_PerfOS_Processor -Filter "Name='_Total'").PercentProcessorTime
}
$results = foreach ($scenario in $Scenarios) {
    $instance = 'perf-' + [Guid]::NewGuid().ToString('N').Substring(0,10)
    $root = [IO.Directory]::CreateDirectory((Join-Path $evidence $instance)).FullName
    $sampler = $null
    $window = $null
    try {
        $parts = @()
        if ($scenario -ne 'Baseline') {
            $sampler = Start-Process $collector -ArgumentList @(('"{0}"' -f "--StorageRoot=$root"), "--Pipe:Instance=$instance",
                "--RunSeconds=$($Seconds+45)") -WindowStyle Hidden -PassThru
            $parts += $sampler
            if ($scenario -ne 'Collector') {
                $config = [IO.Directory]::CreateDirectory((Join-Path $root 'config')).FullName
                @{ StartHidden = $scenario -ne 'Desktop'; CloseToTray = $false;
                   Widget = @{ StartVisible = $scenario -eq 'Widget' }; Overlay = @{ StartVisible = $scenario -eq 'Overlay'; AlwaysOnTop = $true; ClickThrough = $true } } |
                    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $config 'desktop.json') -Encoding utf8NoBOM
                $window = Start-Process $desktop -ArgumentList @('--instance',$instance,'--storage-root',('"{0}"' -f $root)) -PassThru
                $parts += $window
            }
            Start-Sleep -Seconds 8
        }
        $cpuStart = Get-SystemCpu
        $before = @($parts | ForEach-Object { Measure-ProcessState $_ })
        $clock = [Diagnostics.Stopwatch]::StartNew()
        Start-Sleep -Seconds $Seconds
        $after = @($parts | ForEach-Object { Measure-ProcessState $_ })
        $elapsed = $clock.Elapsed.TotalSeconds
        [pscustomobject]@{
            Scenario = $scenario; Seconds = [math]::Round($elapsed,2)
            SystemCpuStart = $cpuStart; SystemCpuEnd = Get-SystemCpu
            Processes = @(for($i=0;$i -lt $parts.Count;$i++){
                [pscustomobject]@{
                    Name = $parts[$i].ProcessName
                    CpuPercentOneCore = [math]::Round(100*($after[$i].Cpu-$before[$i].Cpu)/$elapsed,3)
                    CpuPercentMachine = [math]::Round(100*($after[$i].Cpu-$before[$i].Cpu)/$elapsed/[Environment]::ProcessorCount,3)
                    WorkingSetMiB = [math]::Round($after[$i].Work/1MB,1)
                    PrivateMiB = [math]::Round($after[$i].Private/1MB,1)
                    Threads = $after[$i].Threads
                    ReadBytes = if ($null -ne $after[$i].Read -and $null -ne $before[$i].Read) { $after[$i].Read-$before[$i].Read }
                    WrittenBytes = if ($null -ne $after[$i].Write -and $null -ne $before[$i].Write) { $after[$i].Write-$before[$i].Write }
                }
            })
        }
    } finally {
        foreach ($process in @($window,$sampler)) {
            if ($process) {
                if (-not $process.HasExited) {
                    if ($process.CloseMainWindow()) { $null = $process.WaitForExit(3000) }
                    if (-not $process.HasExited) { $process.Kill(); $null = $process.WaitForExit(5000) }
                }
                $process.Dispose()
            }
        }
    }
}
$results | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $evidence 'profiles.json') -Encoding utf8
$results | ConvertTo-Json -Depth 6
Write-Host "Performance evidence: $evidence"

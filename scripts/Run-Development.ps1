[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')][string]$Configuration = 'Debug',
    [switch]$WithCollector,
    [switch]$NoBuild,
    [switch]$SmokeTest
)

. "$PSScriptRoot/Development.ps1"

if (-not $NoBuild) {
    & "$PSScriptRoot/Build.ps1" -Configuration $Configuration -Architecture x64
}

$desktop = Join-Path $script:ProjectRoot "src/BatteryHistory.Desktop/bin/x64/$Configuration/net10.0-windows10.0.19041.0/win-x64/BatteryHistory.Desktop.exe"
if (-not (Test-Path -LiteralPath $desktop -PathType Leaf)) {
    throw 'Desktop executable was not found. Build the x64 configuration first.'
}

$dotnet = Get-ProjectDotnet
$previousDotnetRoot = $env:DOTNET_ROOT_X64
$env:DOTNET_ROOT_X64 = Split-Path -Parent $dotnet
$collector = $null
try {
    if ($WithCollector) {
        $collectorPath = Join-Path $script:ProjectRoot "src/BatteryHistory.Collector/bin/x64/$Configuration/net10.0-windows10.0.19041.0/win-x64/BatteryHistory.Collector.dll"
        if (-not (Test-Path -LiteralPath $collectorPath -PathType Leaf)) {
            throw 'Collector executable was not found. Build the x64 configuration first.'
        }
        $collector = Start-Process -FilePath $dotnet -ArgumentList ('"' + $collectorPath + '"') -PassThru -WindowStyle Hidden
    }

    $start = @{FilePath = $desktop; PassThru = $true; WorkingDirectory = Split-Path -Parent $desktop}
    if ($SmokeTest) { $start.ArgumentList = '--smoke-test' }
    $window = Start-Process @start
    if ($SmokeTest -and -not $window.WaitForExit(30000)) {
        Stop-Process -Id $window.Id -ErrorAction SilentlyContinue
        throw 'Desktop smoke test timed out.'
    }
    $window.WaitForExit()
    if ($window.ExitCode -ne 0) { throw "Desktop exited with code $($window.ExitCode)." }
} finally {
    if ($collector -and -not $collector.HasExited) { Stop-Process -Id $collector.Id }
    $env:DOTNET_ROOT_X64 = $previousDotnetRoot
}

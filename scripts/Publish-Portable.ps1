#Requires -Version 7.0

[CmdletBinding()]
param(
    [ValidateSet('x64','x86','ARM64')][string]$Architecture = 'x64',
    [switch]$Installed
)

. "$PSScriptRoot/Development.ps1"
$rid = "win-$($Architecture.ToLowerInvariant())"
$revision = [Guid]::NewGuid().ToString('N').Substring(0, 10)
$parent = if ($Installed) { 'installer-payloads' } else { 'portable' }
$root = Join-Path $script:ProjectRoot "artifacts/$parent/$Architecture/$revision"

foreach ($component in @(
    @{ Project = 'Desktop'; Output = $root; Options = @('-p:WindowsAppSDKSelfContained=true') },
    @{ Project = 'Collector'; Output = (Join-Path $root 'Collector'); Options = @() },
    @{ Project = 'LocalApi'; Output = (Join-Path $root 'LocalApi'); Options = @() }
)) {
    $project = "src/BatteryHistory.$($component.Project)/BatteryHistory.$($component.Project).csproj"
    Invoke-ProjectDotnet -Arguments (@('publish', $project, '-c', 'Release', '-r', $rid,
        '--self-contained', 'true', '-o', $component.Output, "-p:Platform=$Architecture", '-p:DebugType=none',
        "-p:RestoreConfigFile=$script:PackageConfig") + $component.Options) | Out-Host
}

foreach ($file in @('BatteryHistory.Collector.exe', 'BatteryHistory.Collector.deps.json', 'BatteryHistory.Collector.runtimeconfig.json')) {
    [IO.File]::Delete((Join-Path $root $file))
}

foreach ($file in @('BatteryHistory.Desktop.exe', 'Collector/BatteryHistory.Collector.exe', 'LocalApi/BatteryHistory.LocalApi.exe',
    'BatteryHistory.Collector.dll', 'coreclr.dll', 'Microsoft.UI.Xaml.dll', 'Collector/coreclr.dll', 'LocalApi/coreclr.dll',
    'LocalApi/Microsoft.AspNetCore.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $root $file))) { throw "Application payload is missing $file. Output: $root" }
}
$buildOutput = Join-Path $script:ProjectRoot "src/BatteryHistory.Desktop/bin/$Architecture/Release/net10.0-windows10.0.19041.0/$rid"
foreach ($resource in @('App.xbf', 'MainWindow.xbf', 'DashboardHeader.xbf', 'HistoryChart.xbf', 'BatteryHistory.Desktop.pri')) {
    if (-not (Test-Path -LiteralPath (Join-Path $root $resource))) {
        Copy-Item -LiteralPath (Join-Path $buildOutput $resource) -Destination (Join-Path $root $resource)
    }
}
Copy-Item -LiteralPath (Join-Path $script:ProjectRoot 'LICENSE') -Destination $root
if (-not $Installed) {
    Copy-Item -LiteralPath (Join-Path $script:ProjectRoot 'docs/PORTABLE.md') -Destination (Join-Path $root 'PORTABLE.md')
}
& "$PSScriptRoot/Include-ReleaseNotices.ps1" -Payload $root
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Clear-LocalData.ps1') -Destination $root
$marker = if ($Installed) { 'BatteryHistory.installed' } else { 'BatteryHistory.portable' }
New-Item -ItemType File -Path (Join-Path $root $marker) | Out-Null
Write-Host "$Architecture application files: $root"
Write-Output $root

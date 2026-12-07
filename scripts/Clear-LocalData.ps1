#Requires -Version 7.0

[CmdletBinding(SupportsShouldProcess, ConfirmImpact='High')]
param(
    [ValidateSet('Portable','Development','Installed')][string]$Mode = 'Portable',
    [string]$PortableRoot,
    [ValidateSet('Logs','All')][string]$Scope = 'Logs'
)

$ErrorActionPreference = 'Stop'
if (Get-Process -Name 'BatteryHistory.Desktop','BatteryHistory.Collector','BatteryHistory.LocalApi' -ErrorAction SilentlyContinue) {
    throw 'Close Battery History and stop its Collector before removing local data.'
}
$localRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'BatteryHistory'
if ($Mode -eq 'Portable') {
    if (-not $PortableRoot) { throw 'Specify the portable application directory.' }
    $root = (Get-Item -LiteralPath $PortableRoot).FullName
    if (-not (Test-Path -LiteralPath (Join-Path $root 'BatteryHistory.portable') -PathType Leaf) -or
        -not (Test-Path -LiteralPath (Join-Path $root 'BatteryHistory.Desktop.exe') -PathType Leaf)) {
        throw 'The selected directory is not a Battery History portable package.'
    }
    $roots = @($root)
} elseif ($Mode -eq 'Installed') {
    $roots = @((Join-Path ([Environment]::GetFolderPath('CommonApplicationData')) 'BatteryHistory'),$localRoot)
} else {
    $roots = @((Join-Path $localRoot 'Development'))
}

function Assert-RegularPath([string]$path) {
    $node = Get-Item -LiteralPath $path -Force
    while ($node) {
        if ($node.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Reparse points are excluded: $($node.FullName)" }
        $node = if ($node -is [IO.FileInfo]) { $node.Directory } else { $node.Parent }
    }
}

$targets = foreach ($root in $roots) {
    $folders = if ($Scope -eq 'All') { @('data','logs','config','backups') } else { @('logs') }
    foreach ($folder in $folders) {
        $path = Join-Path $root $folder
        if (-not (Test-Path -LiteralPath $path -PathType Container)) { continue }
        Assert-RegularPath $path
        $expected = [IO.Path]::GetFullPath($path)
        $resolved = (Get-Item -LiteralPath $path).FullName
        if ($resolved -ne $expected) { throw "Cleanup directory did not match the selected storage location." }
        $resolved
    }
}
foreach ($target in $targets) {
    Get-ChildItem -LiteralPath $target -Recurse -Force | ForEach-Object {
        if ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Cleanup contains a reparse point: $($_.FullName)" }
    }
}
$approved = @($targets | Where-Object { $PSCmdlet.ShouldProcess($_, 'Permanently remove the selected Battery History data') })
if ($approved.Count -eq 0) { return }

$leases = @{}
try {
    foreach ($root in $roots) {
        $relativeLocks = @('data/collector.lock')
        if ($Mode -eq 'Portable') { $relativeLocks += 'config/desktop.lock' }
        foreach ($relative in $relativeLocks) {
            $lock = [IO.Path]::GetFullPath((Join-Path $root $relative))
            $parent = Split-Path -Parent $lock
            if (-not (Test-Path -LiteralPath $parent -PathType Container)) { continue }
            Assert-RegularPath $parent
            if (Test-Path -LiteralPath $lock) { Assert-RegularPath $lock }
            $leases[$lock] = [IO.File]::Open($lock, 'OpenOrCreate', 'ReadWrite', 'None')
        }
    }
    foreach ($directory in $approved) {
        foreach ($entry in Get-ChildItem -LiteralPath $directory -Force) {
            if ($leases.ContainsKey($entry.FullName)) { continue }
            Assert-RegularPath $entry.FullName
            Remove-Item -LiteralPath $entry.FullName -Recurse -Force
        }
    }
} finally {
    foreach ($lease in $leases.Values) { $lease.Dispose() }
}

[CmdletBinding(SupportsShouldProcess)]
param()

. "$PSScriptRoot/Development.ps1"

function Remove-GeneratedDirectory {
    param([Parameter(Mandatory)][string]$Path)

    if (-not (Test-Path -LiteralPath $Path -PathType Container)) { return }
    $rootPrefix = [IO.Path]::TrimEndingDirectorySeparator($script:ProjectRoot) + [IO.Path]::DirectorySeparatorChar
    $target = Get-Item -LiteralPath $Path -Force
    if (-not $target.FullName.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Cleanup target escaped the workspace: $($target.FullName)"
    }

    $ancestor = $target
    while ($ancestor -and $ancestor.FullName.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        if ($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Cleanup target traverses a reparse point: $($ancestor.FullName)"
        }
        $ancestor = $ancestor.Parent
    }

    if ($PSCmdlet.ShouldProcess($target.FullName, 'Remove generated build directory')) {
        Remove-Item -LiteralPath $target.FullName -Recurse -Force
    }
}

foreach ($area in @('src','tests')) {
    $parent = Join-Path $script:ProjectRoot $area
    foreach ($project in Get-ChildItem -LiteralPath $parent -Directory -Filter 'BatteryHistory.*') {
        if (Get-ChildItem -LiteralPath $project.FullName -Filter '*.csproj' -File) {
            foreach ($buildFolder in @('bin','obj')) {
                Remove-GeneratedDirectory -Path (Join-Path $project.FullName $buildFolder)
            }
        }
    }
}
Remove-GeneratedDirectory -Path (Join-Path $script:ProjectRoot 'artifacts/TestResults')

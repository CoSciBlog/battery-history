[CmdletBinding()]
param(
    [string]$OutputPath
)

. "$PSScriptRoot/Development.ps1"

if (-not $OutputPath) {
    $OutputPath = Join-Path $script:ProjectRoot 'artifacts/setup-diagnostics.json'
}

$OutputPath = [IO.Path]::GetFullPath($OutputPath)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($OutputPath)) | Out-Null
$diagnostic = Join-Path $script:ProjectRoot 'src/BatteryHistory.Diagnostics/bin/x64/Debug/net10.0-windows10.0.19041.0/win-x64/BatteryHistory.Diagnostics.dll'
if (-not (Test-Path -LiteralPath $diagnostic -PathType Leaf)) {
    throw 'Diagnostics executable was not found. Build the Debug x64 configuration first.'
}
$dotnet = Get-ProjectDotnet
Push-Location -LiteralPath $script:ProjectRoot
try {
    $output = & $dotnet $diagnostic
    if ($LASTEXITCODE -ne 0) { throw "Diagnostics exited with code $LASTEXITCODE." }
    $null = ($output -join [Environment]::NewLine) | ConvertFrom-Json -ErrorAction Stop
    $output | Set-Content -LiteralPath $OutputPath -Encoding utf8
    Write-Host "Diagnostics written to $OutputPath"
} finally {
    Pop-Location
}

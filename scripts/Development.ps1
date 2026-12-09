$ErrorActionPreference = 'Stop'
$script:ProjectRoot = Split-Path -Parent $PSScriptRoot
$script:Solution = Join-Path $script:ProjectRoot 'BatteryHistory.sln'
$script:PackageConfig = Join-Path $script:ProjectRoot 'NuGet.Config'
$script:ProjectVersion = ([xml](Get-Content -Raw -LiteralPath (Join-Path $script:ProjectRoot 'Directory.Build.props'))).Project.PropertyGroup |
    Where-Object VersionPrefix | ForEach-Object {
        if ($_.VersionSuffix) { "$($_.VersionPrefix)-$($_.VersionSuffix)" } else { $_.VersionPrefix }
    }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:TESTINGPLATFORM_TELEMETRY_OPTOUT = '1'

function Get-ReleaseArtifactNames {
    param([Parameter(Mandatory)][ValidateSet('x64','x86','ARM64')][string]$Architecture)

    $arch = $Architecture.ToLowerInvariant()
    return @{
        Setup = "BatteryHistory-Setup-$script:ProjectVersion-$arch.exe"
        Portable = "BatteryHistory-Portable-$script:ProjectVersion-$arch.zip"
        Checksums = "SHA256SUMS-$script:ProjectVersion.txt"
    }
}

function Get-ProjectDotnet {
    if ($env:BATTERY_HISTORY_DOTNET) {
        return (Get-Item -LiteralPath $env:BATTERY_HISTORY_DOTNET -ErrorAction Stop).FullName
    }

    $dotnet = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue
    if (-not $dotnet) {
        throw 'Install the .NET 10 SDK or set BATTERY_HISTORY_DOTNET to its dotnet executable.'
    }

    return $dotnet.Source
}

function Invoke-ProjectDotnet {
    param([Parameter(Mandatory)][string[]]$Arguments)

    $dotnet = Get-ProjectDotnet
    Push-Location -LiteralPath $script:ProjectRoot
    try {
        & $dotnet @Arguments
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet $($Arguments[0]) failed with exit code $LASTEXITCODE."
        }
    } finally {
        Pop-Location
    }
}

function Get-VisualStudioLocator {
    Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio/Installer/vswhere.exe'
}

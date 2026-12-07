[CmdletBinding()]
param([switch]$RequireVisualStudio)

. "$PSScriptRoot/Development.ps1"

$resolvedDotnet = Get-ProjectDotnet
Write-Host "Workspace: $script:ProjectRoot"
Write-Host "Windows: $([Runtime.InteropServices.RuntimeInformation]::OSDescription)"
Write-Host "Architecture: $([Runtime.InteropServices.RuntimeInformation]::OSArchitecture)"
Write-Host "PowerShell: $($PSVersionTable.PSVersion)"
Write-Host ".NET host: $resolvedDotnet"
Invoke-ProjectDotnet -Arguments @('--version')
Invoke-ProjectDotnet -Arguments @('--list-sdks')
Invoke-ProjectDotnet -Arguments @('--list-runtimes')
Invoke-ProjectDotnet -Arguments @('msbuild', '-version', '-nologo')
Invoke-ProjectDotnet -Arguments @('workload', 'list')
Invoke-ProjectDotnet -Arguments @('new', 'list')

$git = Get-Command git -ErrorAction Stop
& $git --version
$winget = Get-Command winget -ErrorAction SilentlyContinue
if ($winget) { & $winget --version }

$kits = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits/10/Include'
if (Test-Path -LiteralPath $kits) {
    Write-Host "Windows SDKs: $((Get-ChildItem -LiteralPath $kits -Directory).Name -join ', ')"
} else {
    Write-Warning 'Windows SDK header directory was not found.'
}

$locator = Get-VisualStudioLocator
$installations = if (Test-Path -LiteralPath $locator) {
    & $locator -nologo -version '[18.0,)' -products '*' -requires Microsoft.VisualStudio.Workload.ManagedDesktop Microsoft.VisualStudio.Component.WindowsAppSdkSupport.CSharp -property installationVersion
}
if ($installations) {
    Write-Host "Visual Studio with WinUI components: $($installations -join ', ')"
} elseif ($RequireVisualStudio) {
    throw 'Visual Studio with the managed desktop and Windows App SDK components was not detected.'
} else {
    Write-Warning 'Visual Studio with the WinUI components was not detected. Verify the CLI build separately.'
}

$appx = Get-Command Get-AppxPackage -ErrorAction SilentlyContinue
if ($appx) {
    & $appx -Name 'Microsoft.WindowsAppRuntime*' -ErrorAction SilentlyContinue |
        Where-Object { -not $_.IsResourcePackage } |
        ForEach-Object { Write-Host "Windows App Runtime: $($_.Name) $($_.Architecture) $($_.Version)" }
}

Write-Host "NuGet source configuration: $script:PackageConfig"

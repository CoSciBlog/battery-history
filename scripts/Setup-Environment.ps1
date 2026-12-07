[CmdletBinding(SupportsShouldProcess)]
param(
    [switch]$Install,
    [switch]$IncludeVisualStudio
)

. "$PSScriptRoot/Development.ps1"

if (-not $Install) {
    & "$PSScriptRoot/Check-Environment.ps1" -RequireVisualStudio:$IncludeVisualStudio
    return
}

$winget = Get-Command winget -ErrorAction Stop
$sdk = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue
$requiredSdk = (Get-Content -LiteralPath (Join-Path $script:ProjectRoot 'global.json') -Raw | ConvertFrom-Json).sdk.version
$hasCompatibleSdk = $sdk -and (& $sdk.Source --list-sdks | Where-Object {
    $_ -match '^10\.0\.\d+ ' -and [version]($_.Split(' ')[0]) -ge [version]$requiredSdk
})
if (-not $hasCompatibleSdk -and $PSCmdlet.ShouldProcess('Microsoft .NET SDK 10', 'Install via WinGet')) {
    & $winget install --id Microsoft.DotNet.SDK.10 --exact --source winget --disable-interactivity --accept-package-agreements --accept-source-agreements --override '/install /quiet /norestart'
    if ($LASTEXITCODE -ne 0) {
        throw "WinGet SDK installation exited with code $LASTEXITCODE."
    }
}

if ($IncludeVisualStudio) {
    $locator = Get-VisualStudioLocator
    $existingVisualStudio = if (Test-Path -LiteralPath $locator) {
        & $locator -nologo -latest -version '[18.0,)' -products Microsoft.VisualStudio.Product.Community Microsoft.VisualStudio.Product.Professional Microsoft.VisualStudio.Product.Enterprise -property installationPath
    }

    if ($existingVisualStudio) {
        $configured = & $locator -nologo -version '[18.0,)' -products '*' -requires Microsoft.VisualStudio.Workload.ManagedDesktop Microsoft.VisualStudio.Component.WindowsAppSdkSupport.CSharp -property installationPath
        if ($existingVisualStudio -notin $configured) {
            Write-Host 'Use Visual Studio Installer to add the WinUI application development and .NET desktop development workloads to the existing installation.'
        }
    } elseif ($PSCmdlet.ShouldProcess('Visual Studio Community', 'Install managed desktop and WinUI components via WinGet')) {
        $components = '--wait --passive --norestart --add Microsoft.VisualStudio.Workload.ManagedDesktop --add Microsoft.VisualStudio.Workload.Universal --add Microsoft.VisualStudio.ComponentGroup.WindowsAppSDK.Cs'
        & $winget install --id Microsoft.VisualStudio.Community --exact --source winget --accept-package-agreements --accept-source-agreements --override $components
        if ($LASTEXITCODE -ne 0) {
            throw "WinGet Visual Studio installation exited with code $LASTEXITCODE."
        }
    }
}

Write-Host 'Run Check-Environment.ps1 in a new terminal so WinGet changes are visible.'

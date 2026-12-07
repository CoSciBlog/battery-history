#Requires -Version 7.0

[CmdletBinding()]
param([Parameter(Mandatory)][string]$Payload)

. "$PSScriptRoot/Development.ps1"
$packageMap = @{}
$payloadFolders = @{ Desktop = $Payload; Collector = (Join-Path $Payload 'Collector'); LocalApi = (Join-Path $Payload 'LocalApi') }
foreach ($component in @('Desktop','Collector','LocalApi')) {
    $assets = Get-Content -Raw -LiteralPath (Join-Path $script:ProjectRoot "src/BatteryHistory.$component/obj/project.assets.json") | ConvertFrom-Json -AsHashtable
    $deps = Get-Content -Raw -LiteralPath (Join-Path $payloadFolders[$component] "BatteryHistory.$component.deps.json") | ConvertFrom-Json -AsHashtable
    $packages = @($assets.libraries.Keys | Where-Object { $assets.libraries[$_].type -eq 'package' }) +
        @($deps.libraries.Keys | Where-Object { $_ -like 'runtimepack.*' } | ForEach-Object { $_.Substring(12) })
    foreach ($key in $packages) {
        if ($packageMap.ContainsKey($key)) { continue }
        foreach ($folder in $assets.packageFolders.Keys) {
            $candidate = Join-Path $folder ($key.ToLowerInvariant())
            if (Test-Path -LiteralPath $candidate) { $packageMap[$key] = $candidate; break }
        }
        if (-not $packageMap.ContainsKey($key)) { throw "Restore files missing for $key." }
    }
}
$notices = [IO.Directory]::CreateDirectory((Join-Path $Payload 'ThirdPartyLicenses')).FullName
$inventory = foreach ($key in ($packageMap.Keys | Sort-Object)) {
    $package, $version = $key.Split('/')
    $folder = $packageMap[$key]
    $manifest = Get-ChildItem -LiteralPath $folder -Filter '*.nuspec' -File | Select-Object -First 1
    $license = ''
    if ($manifest) {
        $xml = [xml](Get-Content -LiteralPath $manifest.FullName -Raw)
        $element = $xml.SelectSingleNode('//*[local-name()="metadata"]/*[local-name()="license"]')
        if (-not $element) { $element = $xml.SelectSingleNode('//*[local-name()="metadata"]/*[local-name()="licenseUrl"]') }
        if ($element) { $license = $element.InnerText }
    }
    $documents = Get-ChildItem -LiteralPath $folder -File | Where-Object Name -Match '^(license|notice|third.?party|copying)([._ -]|$)'
    if ($documents) {
        $destination = [IO.Directory]::CreateDirectory((Join-Path $notices "$package-$version")).FullName
        $documents | Copy-Item -Destination $destination
    }
    [pscustomobject]@{ Package = $package; Version = $version; License = $license; IncludedNotices = (($documents.Name) -join ',') }
}
$inventory | Export-Csv -LiteralPath (Join-Path $Payload 'SBOM-packages.csv') -NoTypeInformation -Encoding utf8
Copy-Item -LiteralPath (Join-Path $script:ProjectRoot 'THIRD_PARTY_NOTICES.md') -Destination $Payload

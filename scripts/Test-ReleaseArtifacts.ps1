#Requires -Version 7.0

[CmdletBinding()]
param([switch]$VerifyPortableRuntime, [switch]$VerifyExport)

. "$PSScriptRoot/Development.ps1"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Join-Path $script:ProjectRoot "artifacts/release/$script:ProjectVersion"
$machines = @{ x64 = 0x8664; x86 = 0x14c; arm64 = 0xaa64 }
function Read-PeMachine([byte[]]$bytes) {
    $offset = [BitConverter]::ToInt32($bytes,60)
    if ([BitConverter]::ToUInt32($bytes,$offset) -ne 0x4550) { throw 'Missing PE header.' }
    [BitConverter]::ToUInt16($bytes,$offset+4)
}
foreach($architecture in @('x64','x86','arm64')) {
    $folder = Join-Path $root $architecture
    $names = Get-ReleaseArtifactNames -Architecture $architecture
    $zip = $names.Portable
    $setup = $names.Setup
    $checksums = @{}
    Get-Content -LiteralPath (Join-Path $folder $names.Checksums) | ForEach-Object {
        if ($_ -notmatch '^([a-f0-9]{64})  ([a-z0-9.-]+)$') { throw 'Invalid checksum entry.' }
        $checksums[$Matches[2]] = $Matches[1]
    }
    foreach($file in @($zip,$setup)) {
        if ((Get-FileHash -LiteralPath (Join-Path $folder $file)).Hash -ine $checksums[$file]) { throw "Checksum mismatch ($file)." }
    }
    $archive = [IO.Compression.ZipFile]::OpenRead((Join-Path $folder $zip))
    try {
        foreach($file in @('BatteryHistory.portable','BatteryHistory.Desktop.pri','App.xbf','coreclr.dll','LICENSE',
            'Microsoft.UI.Xaml.dll','LocalApi/Microsoft.AspNetCore.dll','SBOM-packages.csv','THIRD_PARTY_NOTICES.md','Clear-LocalData.ps1')) {
            if (-not ($archive.Entries | Where-Object { $_.FullName.Replace('\','/') -ieq $file } | Select-Object -First 1)) {
                throw "Portable ZIP is missing $file."
            }
        }
        foreach($file in @('BatteryHistory.Desktop.exe','Collector/BatteryHistory.Collector.exe','LocalApi/BatteryHistory.LocalApi.exe')) {
            $entry = $archive.Entries | Where-Object { $_.FullName.Replace('\','/') -ieq $file } | Select-Object -First 1
            if (-not $entry) { throw "Portable ZIP lacks $file." }
            $stream = $entry.Open()
            $buffer = [IO.MemoryStream]::new()
            try { $stream.CopyTo($buffer); if ((Read-PeMachine $buffer.ToArray()) -ne $machines[$architecture]) { throw "Wrong PE target: $file" } }
            finally { $buffer.Dispose(); $stream.Dispose() }
        }
        if ($archive.Entries | Where-Object { $_.FullName -match '(?i)^(data|config|logs|backups)[\\/]|\.sqlite(?:$|-)|local-api\.json$' }) {
            throw 'The portable ZIP contains local state.'
        }
    } finally { $archive.Dispose() }
    $setupPath = Join-Path $folder $setup
    $signature = (Get-AuthenticodeSignature -FilePath $setupPath).Status.ToString()
    if ($signature -ne 'NotSigned') { throw "Unexpected Alpha installer signature status: $signature" }
    [pscustomobject]@{ Architecture=$architecture; Zip=$zip; Setup=$setup; SetupSignature=$signature; Sha256Verified=$true; PortablePeVerified=$true }
    if ($VerifyPortableRuntime -and $architecture -in @('x64','x86')) {
        $extract = Join-Path $script:ProjectRoot ('artifacts/release-tests/' + $architecture + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
        [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $folder $zip),$extract)
        & "$PSScriptRoot/Test-Portable.ps1" -Package $extract -VerifyExport:$VerifyExport
    }
}

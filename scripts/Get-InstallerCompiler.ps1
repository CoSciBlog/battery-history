#Requires -Version 7.0

[CmdletBinding()]
param()

. "$PSScriptRoot/Development.ps1"
$toolRoot = [IO.Directory]::CreateDirectory((Join-Path $script:ProjectRoot 'artifacts/tools/inno-7.1.1')).FullName
$destination = Join-Path $toolRoot 'compiler'
$compiler = Join-Path $destination 'ISCC.exe'
if (Test-Path -LiteralPath $compiler -PathType Leaf) {
    $existingSignature = Get-AuthenticodeSignature -FilePath $compiler
    if ($existingSignature.Status -eq 'Valid' -and $existingSignature.SignerCertificate.Subject -match 'Pyrsys') {
        return $compiler
    }
    throw 'The existing Inno Setup compiler failed identity validation.'
}
$installer = Join-Path $toolRoot 'innosetup-7.1.1-x64.exe'
$download = 'https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe'
$hash = '8A5A6711C3766A6E5FB74F280BA0E3551E719CE94538D901FDBD1F8F9920B3F0'
if (-not (Test-Path -LiteralPath $installer)) { Invoke-WebRequest $download -OutFile $installer }
if ((Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash -ine $hash) { throw 'Inno Setup SHA-256 validation failed.' }
$signature = Get-AuthenticodeSignature -FilePath $installer
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Pyrsys') {
    throw 'The compiler setup does not have the expected Authenticode signature.'
}
$process = Start-Process $installer -ArgumentList @('/PORTABLE=1','/CURRENTUSER','/NOICONS',
    '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',('/DIR="{0}"' -f $destination)) -WindowStyle Hidden -PassThru
try {
    if (-not $process.WaitForExit(55000) -or $process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
        throw 'Portable compiler extraction failed.'
    }
} finally { $process.Dispose() }
$compiler

# Authenticode und SmartScreen

Die Alpha-Dateien von Battery History sind unsigniert. SHA-256-Prüfsummen vergleichen Dateien mit dem lokalen Build. Sie ersetzen die Identität und Vertrauenskette eines Authenticode-Zertifikats nicht.

Für eine spätere Freigabe benötigt die Projektleitung ein vertrauenswürdiges Code-Signing-Zertifikat und Zugriff auf den dazugehörigen geschützten Schlüssel. Verwende SignTool aus dem Windows SDK. Signiere projektseitige EXE-Dateien vor dem Packen und den Installer nach dem Kompilieren. Prüfe vorhandene Herstellersignaturen an Drittanbieterdateien. Verwende einen vom Zertifikatsdienst unterstützten RFC-3161-Zeitstempeldienst.

```powershell
. ./scripts/Development.ps1
$installer = (Get-ReleaseArtifactNames -Architecture x64).Setup
signtool sign /sha1 <Zertifikat-Fingerabdruck> /fd SHA256 /tr <RFC3161-URL> /td SHA256 $installer
signtool verify /pa /all /v $installer
Get-AuthenticodeSignature $installer
```

Erzeuge SHA-256-Prüfsummen nach der Signierung erneut. Windows SmartScreen kann die Reputation einer neuen Datei und ihres Herausgebers berücksichtigen. Verwende die unveränderten Schutzfunktionen von Windows. [Authenticode und Zeitstempel](https://learn.microsoft.com/windows/win32/seccrypto/time-stamping-authenticode-signatures)

# Tests

## CSV-Export

`./scripts/Test-Desktop.ps1 -VerifyExport` zeichnet echte Akkumessungen in einer isolierten Datenbank auf und prüft CSV-Dateien für den gesamten Verlauf, einen Zeitraum und eine Session. Der Test prüft auch, dass ein leerer Export eine vorhandene Datei erhält. Die SQLite-Tests decken Zeitgrenzen, Umfang und verdichtete Intervalle ab.

`./scripts/Test-ReleaseArtifacts.ps1 -VerifyPortableRuntime -VerifyExport` prüft dieselben Exportarten aus den fertig gepackten ZIP-Dateien für x64 und x86 auf einem Windows-Testgerät mit Akku.

## Teil 5

Die Schema-10-Suite prüft Upgrade-Sicherung, unveränderte Altdatei, exklusive Wartung, Rollback und exakten Rohdatenzähler. Der Lastgenerator der Diagnose erzeugt vier ausschließlich synthetische SQLite-Dateien und überprüft Diagrammaggregate, Session-Filter und Integrität.

```powershell
./scripts/Test-ReleaseArtifacts.ps1 -VerifyPortableRuntime
./scripts/Measure-Performance.ps1 -Seconds 20
```

Für den Datenbanklasttest starte die gebaute `BatteryHistory.Diagnostics.exe` mit `--verify-history-load` und dem Pfad zu einem neuen Ausgabeordner. Die ZIP-Prüfung validiert Hashes, Pflichtdateien, die Architektur der Payloads und den Ausschluss lokaler Daten. Native ARM64-Ausführung und der Windows-Anmeldezyklus werden getrennt geprüft. [Hardwaretestplan](HARDWARE_TEST_PLAN.md)

In einer interaktiven Windows-Sitzung prüft dieser Aufruf den verborgenen Start, weitere Messungen im Hintergrund und das Öffnen des Fensters bei erneutem Start. Der Test verwendet ein eigenes Verzeichnis und einen eigenen Pipe-Endpunkt.

```powershell
$instance = 'verify-bg-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
$root = Join-Path $PWD "artifacts/desktop-tests/$instance"
$desktop = 'src/BatteryHistory.Desktop/bin/x64/Debug/net10.0-windows10.0.19041.0/win-x64/BatteryHistory.Desktop.exe'
$options = @('--installed','--background','--smoke-test','--verify-background','--verify-collector','--verify-tray','--instance',$instance,'--storage-root',('"{0}"' -f $root))
$run = Start-Process $desktop -ArgumentList $options -WindowStyle Hidden -Wait -PassThru
if ($run.ExitCode -ne 0) { throw "Hintergrundtest fehlgeschlagen. Logs unter $root/logs." }
```

## Teil 4

```powershell
New-Item -ItemType Directory -Force artifacts | Out-Null
powercfg /batteryreport /xml /output artifacts/battery-report-fixture.xml
./scripts/Test-Desktop.ps1 -VerifyTray -VerifyNotification -ReportFile artifacts/battery-report-fixture.xml
./scripts/Test-LocalApi.ps1
./scripts/Publish-Portable.ps1 -Architecture x64
./scripts/Test-Portable.ps1 -Package '<unbenutzter Ausgabeordner des portablen Pakets>'
```

Diese Prüfungen benötigen eine lokale Windows-Sitzung. XML-Liveberichte können Geräteinformationen enthalten. Testdatenbanken, Rohberichte und Protokolle bleiben unter `artifacts/`. Jedes Skript meldet seinen eigenen Nachweisordner.

`./scripts/Test.ps1 -Coverage` führt die fünf xUnit-Projekte mit Microsoft Testing Platform aus und schreibt TRX- und Cobertura-Dateien unter `artifacts/TestResults`. Die Tests prüfen Modulgrenzen, die drei Speichermodi, gültige und ungültige Einstellungen, strukturierte Logs sowie Migration und SQLite-Integrität.

`./scripts/Run-Development.ps1 -NoBuild -SmokeTest` benötigt eine interaktive Windows-Sitzung und x64 Windows App Runtime. Der Test startet das echte WinUI-Fenster, wechselt die Navigationsbereiche und Themes und schließt das Fenster. Für x86 verwendet die Prüfung das Release-Programm mit `--smoke-test`.

Der [CI-Workflow](../.github/workflows/build.yml) enthält x86-, x64- und ARM64-Release-Builds und einen separaten x64-Testjob. Ein erfolgreicher Cross-Build ersetzt keinen Laufzeittest auf der Zielarchitektur.

## Teil 1

Die automatischen Tests verwenden reproduzierbare Beobachtungen oder temporäre SQLite-Dateien. Sie prüfen Windows-Sentinels, Mehrakkuaggregation, gemischte Leistung, Standby-Rekonstruktion, Uhrsprünge, Fast Startup, Session-Recovery, Pipe-Framing, ACL-Regeln, Migration, Batch-Rollback, Backup und Restore.

`./scripts/Test-Collector.ps1 -Configuration Release -Architecture x64` startet den separaten Windows-Live-Test. `-Architecture x86` verwendet denselben Ablauf im 32-Bit-Prozess. Der Test verwendet den echten Windows-Provider, startet einen Collector mit eigener Datenbank und überprüft IPC, Aufzeichnung, eine manuelle Session-Grenze, einen simulierten Prozessabbruch und den kontrollierten Stopp nach Wiederanlauf. Seine Ergebnisse stehen in `artifacts/collector-tests/`. Eine Dienstregistrierung und physische Stromzustandswechsel sind dafür entbehrlich.

Für den lokalen x86-Nachweis wurden alle zuvor gebauten Release-Testanwendungen mit der installierten 32-Bit-`dotnet.exe` und dem integrierten xUnit-Runner direkt ausgeführt. Die XML-Berichte für Teil 1 liegen in `artifacts/TestResults/Part01-x86/`.

## Teil 2

`./scripts/Test-Desktop.ps1 -VerifyTray` startet Collector und WinUI mit einem eigenen Testdatenverzeichnis. Der Smoke-Test prüft echte Live-Daten, Zeitreihen, Session-Listen, Annotations-Rundlauf, Pause mit weiterlaufender Live-Abfrage, Wiederaufnahme mit Messlücke, Navigation, Übersetzung, Themes und Tray. Nach dem Desktop-Ende muss der Collector eine weitere Messung geschrieben haben. `-Configuration Release -Architecture x86` verwendet dieselbe Prüfung mit 32-Bit-Programmen. Testartefakte stehen unter `artifacts/desktop-tests/`.

Die automatischen Mehrakku-Tests verwenden zwei getrennte Pack-IDs. Ein historischer Akku bleibt abfragbar, nachdem der zweite Frame nur noch einen Akku enthält. Diagramme und Tooltip werden zusätzlich in einer interaktiven Windows-Sitzung geprüft. Die 32-Bit-XML-Berichte stehen unter `artifacts/TestResults/Part02-x86/`. [Teil-2-Bericht](reports/PART_02_REPORT.md)

## Teil 3

`./scripts/Test-Desktop.ps1 -VerifyHardware -VerifyAnalysis -VerifyAgent -VerifyTray` prüft Hardware, Analyse-Seiten und den eigenständigen Agent mit separater Datenbank. `./scripts/Test-LocalApi.ps1` prüft außerdem HTTP 404 für die früheren Anwendungs- und Benchmark-Endpunkte.

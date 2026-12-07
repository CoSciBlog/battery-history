# Entwicklung

| Skript | Verwendung |
| --- | --- |
| `Check-Environment.ps1` | Werkzeuge prüfen. `-RequireVisualStudio` verlangt zusätzlich die IDE-Komponenten. |
| `Setup-Environment.ps1` | Prüfmodus, mit `-Install` ausdrücklich installieren und mit `-WhatIf` vorab anzeigen. |
| `Restore-Dependencies.ps1` | NuGet für `x86`, `x64` oder `ARM64` wiederherstellen. |
| `Build.ps1` | `Debug` oder `Release` für die gewählte Architektur bauen. |
| `Test.ps1` | Unit- und Integrationstests auf dem x64-Host starten. `-Coverage` aktiviert den Collector. |
| `Run-Development.ps1` | Desktop starten, optional mit `-WithCollector`. `-SmokeTest` prüft Navigation und Design und schließt das Fenster. |
| `Test-Desktop.ps1` | Desktop mit einem isolierten Collector und echten Windows-Akkudaten prüfen. `-VerifyTray` benötigt eine interaktive Windows-Sitzung. |
| `Collect-Diagnostics.ps1` | Aus dem vorhandenen Debug-Build einen lokalen JSON-Bericht erzeugen. |
| `Clean.ps1` | `bin`, `obj` und `artifacts/TestResults` entfernen. Mit `-WhatIf` vorab prüfen. |

Der Desktop speichert die Ansichtseinstellungen in `config/desktop.json`. `config/settings.json` liefert bei der ersten Verwendung den bisherigen Designwert. Die Konfigurationsdateien ändern sich über die jeweiligen Speichern-Schaltflächen. Mit `--instance NAME` verbindet sich der Desktop mit einem isolierten Collector, der mit `--Pipe:Instance=NAME` gestartet wurde. Für eine unabhängige Aufzeichnung starte den Collector in einem eigenen Terminal. `-WithCollector` beendet den von diesem Entwicklungsskript gestarteten Hilfsprozess beim Verlassen des Skripts.

Der integrierte User Session Agent bleibt aktiv, solange der Desktop im Infobereich läuft. `BatteryHistory.Desktop.exe --session-agent` ermöglicht den Betrieb als eigener Prozess der angemeldeten Sitzung und beachtet dieselben `--installed`- und `--instance`-Parameter. Pro Instanz und Windows-Sitzung sammelt jeweils ein Agent. Einstellungen zur Hardware- und Prozessaufzeichnung, Aufbewahrung und Prognosereserve befinden sich unter **Geräteeinstellungen**.

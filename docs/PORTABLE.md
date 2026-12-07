# Battery History Portable

Starte `BatteryHistory.Desktop.exe` aus einem eigenen, beschreibbaren Ordner. Der Ordner enthält die Desktop-App, den Collector und die optionale lokale REST-API mit den jeweils benötigten Laufzeitdateien. Ein Windows-Dienst und Administratorrechte sind für die Aufzeichnung im portablen Modus nicht erforderlich.

Die Konfiguration liegt in `config/`, die SQLite-Datei in `data/`, die Protokolle in `logs/` und die Datenbanksicherungen in `backups/`. Kopiere oder verschiebe den gesamten Ordner bei beendeter Anwendung. Die Paketdatei `BatteryHistory.portable` aktiviert den portablen Modus. Ein zweiter Start desselben Ordners endet, solange die erste Instanz läuft. Ein anderer Ordner erhält eine eigene Datenbank und IPC-Adresse.

Solange das Tray-Symbol aktiv ist, läuft die Aufzeichnung beim Schließen des Hauptfensters weiter. Wenn du Battery History über das Tray-Menü beendest oder dich abmeldest, endet die Aufzeichnung. Einstellungen für den Start im Infobereich oder das Schließen in den Infobereich findest du unter **Einstellungen**. Verwende für die lokale API bei mehreren aktiven Kopien unterschiedliche Ports.

Sicherungen und wiederhergestellte Kopien stehen unter **Einstellungen → Berichte und Sicherungen**. Die Wiederherstellung erzeugt eine geprüfte separate SQLite-Datei.

## Build

```powershell
./scripts/Publish-Portable.ps1 -Architecture x64
```

Wähle `x64`, `x86` oder `ARM64` passend zu Windows. Das Skript meldet den Ausgabeordner unter `artifacts/portable/`. Entpacke oder kopiere für die Nutzung den vollständigen Ordner. Informationen zu Architektur und Testergebnissen stehen im [Teil-4-Bericht](reports/PART_04_REPORT.md).

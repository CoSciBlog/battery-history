# Battery History

Battery History ist eine lokale Windows-Anwendung für Akkuverlauf und Energiesessions. Zielplattformen sind Windows 10 22H2 und Windows 11 auf x86, x64 und ARM64. Die Basis verwendet C#, .NET 10 LTS, WinUI 3, MVVM, SQLite und xUnit.

## Arbeit aufnehmen

Lies vor Änderungen diese Datei, `LASTENHEFT.md` und `CODEX_ENTWICKLUNGSAUFTRAG.md`, soweit vorhanden. Lies außerdem [Roadmap](docs/ROADMAP.md), [Fortschritt](docs/PROGRESS.md), [Build-Status](docs/BUILD_STATUS.md) und [bekannte Einschränkungen](docs/KNOWN_ISSUES.md). Prüfe `git status` sowie die vorhandene Implementierung. Übernimm Änderungen der Nutzerin oder des Nutzers und schließe an die nächste offene Etappe an.

## Projekte und Abhängigkeiten

- `Domain` und `Contracts` stehen unabhängig von Plattform, UI und Datenbank.
- `Application` verwendet `Domain` für plattformneutrale Logik und Schnittstellen. `Windows` und `Persistence` implementieren Infrastruktur.
- `Collector` setzt Anwendung und Infrastruktur zusammen. `Desktop` verwendet die Vertrags- und Windows-Module. Der installierte Desktop liest Collector-Daten später über Named Pipes.
- `Diagnostics` verwendet Windows-API-Prüfungen. `Integrations` ist für optionale Adapter vorgesehen.
- Implementierung in `src/`, automatisierte Tests in `tests/`, reproduzierbare Befehle in `scripts/`, Architekturentscheidungen in `docs/decisions/`.

Verwende klare englische C#-Bezeichner, das Präfix `BatteryHistory.` für Namespaces und die Dateiformatierung aus `.editorconfig`. Halte neue direkte Pakete und Versionen in `Directory.Packages.props` fest. Prüfe Lizenz, Produktivsupport, Architekturen, native Abhängigkeiten und NuGet-Audit vor der Übernahme.

## Daten, Windows-Integration und Sicherheit

- Verwende dokumentierte, möglichst lesende Windows-APIs. Halte P/Invoke isoliert, prüfe Strukturgrößen und Rückgabecodes und gib native Ressourcen deterministisch frei.
- Erfasse fehlende Messwerte als unbekannt. Beachte Treiber-Sentinels, relative Einheiten, wechselnde Geräte und mehrere Akkus. Hardwaretests sind getrennt zu kennzeichnen.
- Führe SQLite-Migrationen versioniert und transaktional aus. Aktiviere Fremdschlüssel pro Verbindung und WAL bei der Initialisierung. Parametrisiere Datenbankabfragen.
- Verwende lokale Datenspeicherung. Keine App-Telemetrie, keine Registrierung und keine Cloud-Abhängigkeit. Halte Logs begrenzt und frei von Zugangsdaten, Standortdaten und unnötigen Gerätekennungen.
- Verwende minimale Rechte. Named Pipes brauchen definierte Zugriffsrechte und Eingabevalidierung. Plane Abtastraten und Hintergrundarbeit so, dass CPU-, Speicher-, Datenträger- und Energieverbrauch messbar bleiben.
- Bewahre veröffentlichte SQLite-Migrationen und nummeriere Folgeänderungen. Messe Energie ausschließlich über vergleichbare und zeitlich begrenzte Intervalle.
- Halte Collector-Messung, IPC und Session-Logik unabhängig vom Desktop. Versioniere inkompatible IPC-Änderungen und prüfe sowohl Windows-Token als auch Pipe-ACL. Verwende den Demo-Provider ausschließlich auf ausdrückliche Auswahl.

## Prüfung und Abschluss

Verfasse die Haupt-README und neue GitHub-Release-Notizen auf Englisch. Erstelle für neue Releases ausschließlich versionierte Setup-EXE-Dateien für x64, x86 und ARM64 sowie SHA-256-Prüfsummen.

```powershell
./scripts/Check-Environment.ps1
./scripts/Restore-Dependencies.ps1 -Architecture x64
./scripts/Build.ps1 -Architecture x64 -NoRestore
./scripts/Test.ps1 -NoBuild -Coverage
```

Eine Etappe ist abnahmefähig, wenn ihre Funktionen implementiert und Builds sowie vorhandene Prüfungen ausgeführt sind. Halte Ergebnisse, Einschränkungen, Entscheidungen und offene Aufgaben in den Statusdateien fest. Trenne Build, Hardwaretest und Laufzeittest je Architektur. Dokumentiere neue Annahmen und offene Abnahmepunkte. Ein Push, eine Veröffentlichung oder eine Dienstinstallation erfordert einen entsprechenden Auftrag.

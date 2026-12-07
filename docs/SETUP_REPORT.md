# Setup-Bericht

07.12.2026 · `C:\300git\battery-history` · lokaler Branch `main`

## Ausgangslage und Umgebung

Der Git-Checkout bestand aus dem Initial-Commit mit der README. Es gab keine Solution, keine Testprojekte, keine Setup-Dokumentation und keine verbindlichen Projektdateien für Lastenheft, Entwicklungsauftrag und SQL-Schema. Die Informationen aus dem eingefügten Einrichtungsauftrag sind direkt in die Projektgrundlage und Roadmap eingeflossen.

Windows 11 Pro x64 (Build 26300), PowerShell 7.6.9, WinGet 1.30.310 und Git 2.56.0.windows.4 waren vorhanden. Windows SDK 10.0.19041.0, Windows App Runtime 2.7 für x64 und x86 sowie Visual Studio Build Tools 2019 waren bereits installiert. [Vollständige Umgebung](ENVIRONMENT.md)

Das anfangs fehlende .NET-10-SDK wurde zuerst temporär und per SHA-512 geprüft bereitgestellt. Nach Freigabe wurden .NET SDK 10.0.404 und Visual Studio Community 2026 18.12.1 dauerhaft über WinGet installiert. Visual Studio meldet Managed Desktop, Universal und Windows App SDK C#-Support. Die WinUI-C#-Projekt- und Elementvorlagen sind vorhanden. Visual Studio meldet keinen ausstehenden Neustart. [Windows- und .NET-Kompatibilität](COMPATIBILITY.md)

## Erstellte Projektgrundlage

- Die [Solution](../BatteryHistory.sln) enthält Domain, Application, Contracts, Windows, Persistence, Collector, Desktop, Diagnostics und Integrations. Fünf xUnit-Projekte behandeln Konfiguration, Modulgrenzen, Windows-Logging, SQLite und Integration.
- Der Desktop verwendet die Framework-abhängige WinUI-3-Variante mit Deutsch und Englisch, Navigation, Theme-Wechsel, Per-Monitor-DPI-Manifest und Icon. Der Collector startet als .NET-Host. In beiden Anwendungen sind lokale strukturierte Logs mit Rotation eingerichtet.
- SQLite wird über eine transaktionale, wiederholbare Metadatenmigration initialisiert. Fremdschlüssel, WAL und die Integritätsprüfung sind vorhanden. [Datenbankgrundlage](DATABASE.md)
- Zentrale Dateien verwalten SDK, Build-Eigenschaften, Paketversionen, NuGet-Quellen, Git- und Formatierungsregeln. [Pakete, Versionen und Lizenzen](DEPENDENCIES.md)
- Vorbereitet wurden `scripts/`, `docs/decisions/`, `assets/`, `benchmarks/`, `installer/`, `samples/` und `.github/workflows/`. Die CI-Konfiguration enthält Cross-Builds, x64-Tests und CI-Artefakte. Die Lizenz ist MIT.

## Prüfungen und Korrekturen

Der erste Build wies ein doppelt aufgenommenes WinUI-Icon im PRI nach. Nach der Korrektur waren Debug x64 und Release x64, x86 und ARM64 erfolgreich. Die anfängliche VSTest-Konfiguration war mit .NET 10 und der xUnit-Version inkompatibel. Die Lösung verwendet die native Microsoft Testing Platform mit TRX und Coverlet. Der WinUI-Starttest hat außerdem einen Fehler bei der programmatischen Auswahl des integrierten Einstellungen-Eintrags aufgedeckt. Der eigene Navigationseintrag wurde anschließend zusammen mit allen anderen Seiten und Themes erfolgreich geprüft.

Der vollständige Debug-x64-Build lief zusätzlich mit Visual-Studio-MSBuild 18.12.3 durch. Die projektspezifische Toolchain-Prüfung bestätigte den installierten WinUI-C#-Support.

Der x64-Testlauf in Debug und Release bestand jeweils 14 Tests. Dazu gehören isolierte SQLite-Migration und transaktionales Schreiben mit Wiederöffnung, ein DI-Test, ungültige Einstellungen und getrennte Datenverzeichnisse. NuGet meldete keine anfälligen direkten oder transitiven Pakete. Der Collector wurde lokal gestartet und sauber angehalten. Die Diagnose bestätigte die Akku-APIs. Der Cleanup-Probelauf beschränkte seine geplanten Schritte auf generierte Dateien. [Detaillierter Build-Status](BUILD_STATUS.md) · [Testanleitung](TESTING.md)

Der normale Framework-abhängige x86-Release-Build bestand den Desktop-Starttest auf dem x64-Host. Alle 14 Release-Tests bestanden im 32-Bit-Runtime-Prozess. Zwei zusätzliche isolierte Prüfausgaben benötigten die vom WinUI-Build erzeugten PRI- und XBF-Dateien. Die Übernahme dieser Ressourcen bleibt bei der späteren Paketierung zu prüfen.

## Abnahme und Übergabe

Etappen 0 und 1 sind abgeschlossen. Native ARM64-Ausführung, Windows 10 22H2 und ein gehosteter CI-Lauf bleiben offen. Die ursprünglichen Anforderungsdateien und das endgültige Datenbankschema sind vor den davon abhängigen Funktionen abzugleichen. Die eigentliche Akkuerkennung ist Etappe 2. [Roadmap](ROADMAP.md) · [Offene Aufgaben](TODO.md)

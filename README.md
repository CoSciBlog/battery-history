# Battery History

Battery History zeichnet unter Windows den Akkuverlauf und Energiesessions lokal in SQLite auf. Du kannst nachsehen, wie schnell sich der Akku entlädt, wie sich seine Kapazität entwickelt und welche Messwerte während einer Session vorlagen. Die Oberfläche verwendet WinUI 3 und ist auf Deutsch und Englisch verfügbar.

**Aktuelle Alpha `0.1.0-alpha.4`** · [GitHub-Release für Windows x64](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.4) · [Änderungsverlauf](CHANGELOG.md) · [Kompatibilität](docs/COMPATIBILITY.md)

## Funktionen

- Live-Messwerte und historischer Verlauf für einen oder mehrere Akkus. Dazu gehören Ladezustand, Leistung, Kapazität, Akkugesundheit und verfügbare Schätzungen zur Restlaufzeit.
- Automatische Lade- und Entladesessions mit Statistiken, Notizen und Vergleichen.
- Übersicht, Verlauf, Sessions, Akkus und Einstellungen. Statistiken, Vergleiche und Energieanalyse findest du unter **Verlauf → Weitere Auswertungen**.
- Der Hinweis im Infobereich zeigt Akkustand, Entladerate, Restlaufzeit und Sessionbeginn. Windows-Benachrichtigungen lassen sich je Regel einstellen.
- Die Hardwareüberwachung hängt von der verfügbaren Messquelle und den gewählten Einstellungen ab.
- Sicherung und Wiederherstellung lokaler SQLite-Dateien, Import von Windows-Akkuberichten als XML und optionale lesende REST-API mit Token auf Loopback.

## Screenshots

**Übersicht aus einer früheren Benutzeroberfläche**

![Übersicht mit Akkustand, Kapazität und aktuellem Verlauf](docs/screenshots/dashboard.jpg)

**Verlauf**

![Historischer Verlauf der Akkuleistung in der WinUI-Anwendung](docs/screenshots/verlauf.jpg)

## Starten und aktualisieren

| Variante | Verwendung |
| --- | --- |
| Portable ZIP | Das vollständige Archiv in einen beschreibbaren Ordner entpacken und `BatteryHistory.Desktop.exe` starten. Die Aufzeichnung läuft weiter, solange Battery History im Infobereich aktiv ist. |
| Setup | Installiert für das angemeldete Windows-Konto. Standardmäßig startet Battery History bei der Anmeldung im Infobereich. Die App startet ihre Akkuaufzeichnung selbst. |

Die Alpha-Pakete sind für Windows x64 verfügbar und enthalten die erforderlichen .NET- und Windows-App-SDK-Laufzeiten. Der x64-Build wurde unter Windows 11 geprüft. Setup-Installation, Windows 10 und die Laufzeitprüfung für x86 und ARM64 stehen für diesen Stand aus. Die Pakete sind unsigniert. [GitHub-Release mit Prüfsummen](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.4) · [Benutzeranleitung](docs/USER_GUIDE.md) · [Build-Status](docs/BUILD_STATUS.md)

### Anzeige bleibt leer

Prüfe unter **Einstellungen → Weitere Einstellungen → Erweiterte Einstellungen → Über Battery History** die vollständige Version. Die ältere Dienstversion `0.1.0-alpha.3` kann bei getrennter oder verweigerter Collector-Verbindung keine Messwerte anzeigen. Für einen Test der Erfassung kannst du das aktuelle portable Paket in einen eigenen Ordner entpacken und starten. Für den Wechsel zur neuen Benutzerinstallation deinstalliere zuerst die Dienstversion. Sichere bei Bedarf den bisherigen Verlauf. [Wechsel von der Dienstversion](docs/USER_GUIDE.md#von-der-dienstversion-wechseln)

Die Anwendung benötigt keine Registrierung und sendet keine externe Telemetrie. Die REST-API ist beim ersten Start deaktiviert. [Datenschutz](docs/PRIVACY.md)

## Entwicklung

Das Projekt verwendet C#, .NET 10, WinUI 3, SQLite und xUnit. Zum Bauen brauchst du Windows, PowerShell 7 und das .NET-SDK aus `global.json`.

```powershell
./scripts/Check-Environment.ps1
./scripts/Build.ps1 -Architecture x64
./scripts/Test.ps1 -NoBuild -Coverage
```

[Architektur](docs/ARCHITECTURE.md) · [Mitwirken](CONTRIBUTING.md) · [Änderungsverlauf](CHANGELOG.md)

## Credits und Lizenz

Projekt und fachliche Anforderungen von Christoph Sauer (CoSciBlog). Die Anwendung wurde mit Unterstützung von künstlicher Intelligenz entwickelt. **OpenAI Codex** half beim Entwurf, bei der Implementierung, bei Tests, Dokumentation und Paketierung. [Credits](CREDITS.md)

Der Projektquellcode steht unter der [MIT-Lizenz](LICENSE). Für gebündelte Laufzeiten und Bibliotheken gelten ihre jeweiligen [Lizenz- und Urheberrechtshinweise](THIRD_PARTY_NOTICES.md).

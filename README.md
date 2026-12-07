# Battery History

Battery History zeichnet unter Windows den Akkuverlauf und Energiesessions lokal in SQLite auf. Du kannst nachsehen, wie schnell sich der Akku entlädt, wie sich seine Kapazität entwickelt und welche Messwerte während einer Session vorlagen. Die Oberfläche verwendet WinUI 3 und ist auf Deutsch und Englisch verfügbar.

**Aktuelle Version `0.1.0-alpha.3`** · [Downloads und Prüfsummen](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.3) · [Kompatibilität](docs/COMPATIBILITY.md)

## Funktionen

- Live-Messwerte und historischer Verlauf für einen oder mehrere Akkus. Dazu gehören Ladezustand, Leistung, Kapazität, Akkugesundheit und verfügbare Schätzungen zur Restlaufzeit.
- Automatische Lade- und Entladesessions mit Statistiken, Notizen und Vergleichen.
- Tray mit Rich Tooltip, konfigurierbares Desktop-Widget, Windows-Benachrichtigungen und Gaming-Overlay.
- Benchmarks mit optionaler FPS-Erfassung über PresentMon. Die Hardware- und Prozessüberwachung hängt von der verfügbaren Messquelle und den gewählten Einstellungen ab.
- Sicherung und Wiederherstellung lokaler SQLite-Dateien, Import von Windows-Akkuberichten als XML und optionale lesende REST-API mit Token auf Loopback.

## Screenshots

**Übersicht**

![Übersicht mit Akkustand, Kapazität und aktuellem Verlauf](docs/screenshots/dashboard.jpg)

**Verlauf**

![Historischer Verlauf der Akkuleistung in der WinUI-Anwendung](docs/screenshots/verlauf.jpg)

## Starten

| Variante | Verwendung |
| --- | --- |
| Portable ZIP | Das vollständige Archiv in einen beschreibbaren Ordner entpacken und `BatteryHistory.Desktop.exe` starten. Die Aufzeichnung läuft weiter, solange Battery History im Infobereich aktiv ist. |
| Setup | Die passende Setup-EXE im vorgesehenen Windows-Konto starten. Setup erkennt dieses Konto automatisch und übernimmt bei Updates die bestehende Freigabe. Für den Windows-Dienst sind Administratorrechte erforderlich. |

Die Alpha-Pakete enthalten die erforderlichen .NET- und Windows-App-SDK-Laufzeiten. Die Anwendung wurde unter Windows 11 x64 und als x86-Prozess unter WoW64 getestet. ARM64 wurde gebaut. Die native ARM64-Laufzeit, Windows 10 22H2 und der vollständige Installationszyklus des Dienstes stehen zur Abnahme aus. Die Pakete sind unsigniert. [Benutzeranleitung](docs/USER_GUIDE.md) · [Release-Bericht](docs/RELEASE_REPORT.md)

Die Anwendung benötigt keine Registrierung und sendet keine externe Telemetrie. Prozessüberwachung und REST-API sind beim ersten Start deaktiviert. [Datenschutz](docs/PRIVACY.md)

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

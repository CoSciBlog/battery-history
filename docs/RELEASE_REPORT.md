# Battery History 0.1.0-alpha.3

Alpha vom 08.12.2026 mit automatischer Kontoerkennung im Setup. Runtime .NET und ASP.NET Core 10.0.15, Windows App SDK 2.7.0 und .NET SDK 10.0.404. Setup wird mit dem offiziellen Inno-Setup-Compiler 7.1.1 gebaut. [GitHub-Release](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.3)

Die Release-Verzeichnisse liegen unter `artifacts/release/0.1.0-alpha.3/`. Zu jeder Architektur gehören ein portables ZIP, das Windows-Setup und lokale SHA-256-Prüfsummen. Inno startet ein x86-Setup-Programm und prüft die Architektur des Windows-Systems. Jede Variante installiert die passenden Anwendungsdateien. Die enthaltenen ARM64-Anwendungsdateien sind nativ gebaut.

## Status und Nutzung

| Architektur | Portables ZIP | Setup-EXE | Laufzeitnachweis |
| --- | ---: | ---: | --- |
| x64 | 333 MiB | 212 MiB | Portables Paket auf Windows 11 x64 gestartet |
| x86 | 290 MiB | 183 MiB | Portables Paket unter WoW64 gestartet |
| ARM64 | 325 MiB | 203 MiB | Cross-Build und PE-Prüfung |

Die Alpha-Dateien sind unsigniert. Mit `Get-FileHash -Algorithm SHA256` lässt sich jede Datei mit der lokalen `SHA256SUMS.txt` abgleichen. Jedes Paket enthält die Projekthauptlizenz, Paketstückliste und verfügbare Drittanbieterhinweise. [Signierung](SIGNING.md) · [Drittanbieterhinweise](../THIRD_PARTY_NOTICES.md)

Die Freigabe für eine stabile Version bleibt bis zur vollständigen Systemabnahme offen. Für den Installer sind Registrierung, Upgrade und Deinstallation in einer freigegebenen VM offen. Ein ARM64-Cross-Build weist die Binärdateien nach. Native ARM64- und Windows-10-Laufzeiten stehen separat aus.

## Toolchain-Entscheidung

Inno Setup wurde für die eigenständige EXE, drei Architektur-Payloads, Windows-Integration und einen überprüfbaren Kommandozeilen-Build gewählt. Die Registrierung erfolgt durch den Collector-Helfer im Administratorprozess und der Dienst läuft als LocalService. WiX bietet eigene MSI-Dienstaktionen, Transaktionen und administrative Deployment-Tools. Ein zusätzliches EXE-Bundle und die WiX-Wartungsbedingungen wären hier weitere Komponenten. [Inno-Architekturen](https://jrsoftware.org/inno-setup/documentation/topic_archidentifiers.htm) · [WiX-Wartungsbedingungen](https://docs.firegiant.com/wix/whatsnew/)

```powershell
$compiler = ./scripts/Get-InstallerCompiler.ps1
./scripts/Publish.ps1 -Architecture x64 -Compiler $compiler
```

Der Compiler-Download wird per SHA-256 und Authenticode geprüft. Der Build erstellt ausschließlich lokale Artefakte. GitHub Actions hat getrennte Build- und Testjobs. Paketartefakte erzeugt der Workflow nur bei manueller Ausführung. Ein gehosteter Lauf wurde noch nicht ausgeführt.

[Benutzeranleitung](USER_GUIDE.md) · [Release-Checkliste](RELEASE_CHECKLIST.md) · [Teil-5-Bericht](reports/PART_05_REPORT.md)

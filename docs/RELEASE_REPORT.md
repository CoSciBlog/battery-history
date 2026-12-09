# Battery History 0.1.0-alpha.6

Alpha vom 09.12.2026 mit vereinfachter Sessions-Ansicht und automatischen Session-Grenzen nach Stromquelle, Ladephase und Windows-Energiezustand. Die Pakete verwenden .NET und ASP.NET Core 10.0.15, Windows App SDK 2.7.0, .NET SDK 10.0.405 und Inno Setup 7.1.1. [GitHub-Release](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.6)

Die lokalen Release-Verzeichnisse liegen unter `artifacts/release/0.1.0-alpha.6/`. Das Release enthält ein portables ZIP und ein Setup je Architektur sowie eine gemeinsame `SHA256SUMS.txt`. Jede Setup-Variante prüft das Zielsystem und installiert die passenden Anwendungsdateien in das Windows-Benutzerkonto.

## Status und Nutzung

Architektur, Paketprüfungen und Laufzeitergebnisse stehen im [Build-Status](BUILD_STATUS.md).

Die Alpha-Dateien sind unsigniert. Mit `Get-FileHash -Algorithm SHA256` lässt sich jede Datei mit der lokalen `SHA256SUMS.txt` abgleichen. Jedes Paket enthält die Projekthauptlizenz, Paketstückliste und verfügbare Drittanbieterhinweise. [Signierung](SIGNING.md) · [Drittanbieterhinweise](../THIRD_PARTY_NOTICES.md)

Setup-Installation, Update und Deinstallation in einer Test-VM stehen aus. Native ARM64- und Windows-10-Laufzeittests bleiben offen.

## Paketbuild

```powershell
$compiler = ./scripts/Get-InstallerCompiler.ps1
./scripts/Publish.ps1 -Architecture x64 -Compiler $compiler
```

Der Compiler-Download wird per SHA-256 und Authenticode geprüft. `Publish.ps1` akzeptiert `x64`, `x86` und `ARM64`. Der GitHub-Workflow bietet einen manuell auslösbaren Paketbuild.

[Benutzeranleitung](USER_GUIDE.md) · [Release-Checkliste](RELEASE_CHECKLIST.md)

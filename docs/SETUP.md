# Einrichtung

1. Verwende PowerShell 7 auf Windows. Installiere bei Bedarf die SDK-Version aus `global.json` und eine passende [Windows App Runtime 2.7](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads).
2. Prüfe mit `./scripts/Check-Environment.ps1` die verfügbaren Werkzeuge. Für ein bereits bereitgestelltes lokales SDK kann `BATTERY_HISTORY_DOTNET` auf dessen `dotnet.exe` zeigen.
3. Führst du Visual Studio nativ aus, verwende Visual Studio Community 2026 mit **WinUI application development** und **.NET desktop development**. Der Setup-Befehl bietet zunächst einen Prüfmodus.

```powershell
./scripts/Setup-Environment.ps1
./scripts/Setup-Environment.ps1 -Install -IncludeVisualStudio -WhatIf
```

Die Installation mit `-Install -IncludeVisualStudio` ruft WinGet für fehlende Komponenten auf und fordert bei Bedarf die reguläre Windows-Bestätigung an. Für eine vorhandene IDE zeigt das Skript die zu ergänzenden Komponenten an. Die Microsoft-Konfiguration unter `https://aka.ms/winui-config` aktiviert zusätzlich den Windows-Entwicklermodus. Der Framework-abhängige, unverpackte CLI-Entwicklungsbuild verwendet die installierte Windows App Runtime.

```powershell
./scripts/Restore-Dependencies.ps1 -Architecture x64
./scripts/Build.ps1 -Configuration Debug -Architecture x64 -NoRestore
./scripts/Test.ps1 -NoBuild -Coverage
./scripts/Run-Development.ps1 -NoBuild
```

Für x86 oder ARM64 wiederhole Restore und Build mit der jeweiligen Architektur. Installiere vor einem Start den zu dieser Architektur passenden Runtime-Host.

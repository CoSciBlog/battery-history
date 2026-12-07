# Entwicklungsumgebung

Erfasst am 07.12.2026 auf dem nativen Windows-Host. Die Codex-Shell verwendet standardmäßig eine Dateisystem- und Netzwerk-Sandbox. Live-Hardwareabfrage, Paket-Restore und Installationsbefehle wurden im dafür freigegebenen Kontext geprüft.

| Prüfpunkt | Ergebnis |
| --- | --- |
| Arbeitsverzeichnis | `C:\300git\battery-history`, Git-Branch `main` |
| OS | Windows 11 Pro x64, Build 26300 |
| CPU und RAM | AMD Ryzen AI 9 HX 470, 31,1 GiB |
| Freier Platz auf C: vor Installation | Rund 1,16 TiB |
| Prozessrechte | Standardbenutzer bei der Inventur |
| PowerShell, WinGet, Git | 7.6.9, 1.30.310, 2.56.0.windows.4 |
| .NET vor Einrichtung | Systemhost mit älterer .NET Core 3.1 Runtime, kein SDK |
| .NET nach Einrichtung | SDK 10.0.404, .NET-/WindowsDesktop-/ASP.NET-Core-Runtime 10.0.15, CLI-MSBuild 18.9.15 |
| Windows SDK | 10.0.19041.0 bereits vorhanden, Build-Werkzeuge zusätzlich aus NuGet |
| Windows App Runtime | 2.7.0.0 für x64 und x86 bereits vorhanden, ältere 1.7-/1.8-Installationen erfasst |
| Visual Studio vor Einrichtung | Visual Studio Installer und Build Tools 2019 16.11.63. Für .NET 10 wurde CLI-MSBuild 18 verwendet. |
| Visual Studio nach Einrichtung | Visual Studio Community 2026 18.12.1, Installationsbuild 18.12.12412.261. MSBuild 18.12.3 und WinUI-C#-Vorlagendateien vorhanden. |
| Installierte Visual-Studio-Komponenten | Managed Desktop, Universal und Windows App SDK C#-Support. Der Installer meldete keinen ausstehenden Neustart. |
| NuGet | Benutzerkonfiguration vorhanden. Projekt verwendet die eigene `NuGet.Config` mit nuget.org. |
| Akku-Schnittstellen | Ein Akku vorhanden. SetupAPI und GetSystemPowerStatus erreichbar. Ergebnis im lokalen JSON-Diagnosebericht. |
| Git-Konfiguration | Repository und Remote waren vorhanden. Git für Windows lieferte `core.autocrlf=true`; die Projektregeln stehen in `.gitattributes`. |

Das .NET-SDK wurde zunächst aus dem Microsoft-Archiv im temporären Verzeichnis bereitgestellt und per SHA-512 verifiziert. Nach Freigabe wurden das x64-SDK und Visual Studio über WinGet dauerhaft installiert. Die Visual-Studio-Komponenten brachten zusätzlich .NET 11 und mehrere Laufzeitversionen mit. Die Solution verwendet gemäß `global.json` .NET 10. Die x86-Runtime 10.0.15 wurde im 32-Bit-Testlauf verifiziert. Beim SDK-Erststart meldete .NET automatisch ein lokales ASP.NET-Entwicklungszertifikat. Die Projektskripte deaktivieren diesen CLI-Standardschritt für weitere Prüfungen.

[SDK-Installation](https://learn.microsoft.com/dotnet/core/install/windows) · [WinUI-Einrichtung](https://learn.microsoft.com/windows/apps/get-started/start-here)

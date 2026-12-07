# Kompatibilität

| Ziel | .NET 10 und Windows App SDK 2.7 | Verifikation |
| --- | --- | --- |
| Windows 11 x64 | `win-x64`, Framework-abhängige App und selbstenthaltenes Paket | Debug- und Release-Build, native Akku-/IPC-Prüfung, portabler Lauf und 59 Tests auf Build 26300 |
| Windows 11 x86-Prozess | `win-x86`, Ausführung auf x64 über WoW64 | Release-Build, native Akku-/IPC-Prüfung, portabler Lauf und 59 Tests im 32-Bit-Prozess |
| Windows 11 ARM64 | `win-arm64`, Framework-abhängige App und selbstenthaltenes Paket | Release-Cross-Build und lokaler Paket-Build auf x64. Laufzeit auf ARM64 offen. |
| Windows 10 22H2 x86 | Technisches Projektziel für Build 19045 | x86-Payload kompiliert. Nativer Windows-10-Start und Hardwareprüfung offen. |
| Windows 10 22H2 x64 | Technisches Projektziel für Build 19045 | x64-Payload kompiliert. Windows-10-Start und Hardwareprüfung offen. |
| Windows 10 22H2 ARM64 | Technisches Projektziel für Build 19045 | ARM64-Payload auf x64 kompiliert. Windows-10-Start und Hardwareprüfung offen. |

Das TFM der Windows-Projekte verwendet `net10.0-windows10.0.19041.0`. Dieser SDK-API-Stand gilt unabhängig von der getesteten Betriebssystemversion. Der Build verwendet den vom Windows App SDK gelieferten Ressourcen- und XAML-Toolchain. Windows App Runtime muss zur Prozessarchitektur passen. CI kompiliert alle drei Architekturen und führt Tests auf x64 aus.

Die optionale PresentMon-2.6.1-Konsole benötigt x64-Windows und vorhandene ETW-Rechte. Die übrigen Funktionen erhalten eigene Builds für alle drei Zielarchitekturen. [Teil-4-Bericht](reports/PART_04_REPORT.md)

Microsoft führt Windows 10 22H2 in der aktuellen .NET-10-Supporttabelle nicht auf. Die dort aufgeführten Windows-10-LTSC-/Enterprise-Ziele haben eigene Lebenszyklen. Der Installer verwendet Build 19045 als technische Untergrenze. Das Projekt behält 22H2 zur Kompatibilitätsprüfung bei. [Microsoft-.NET-Supporttabelle](https://learn.microsoft.com/dotnet/core/install/windows#supported-versions)

[Windows App SDK und Windows-Versionen](https://learn.microsoft.com/windows/apps/windows-app-sdk/support) · [Windows-App-SDK-Releases](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads) · [Unterstützte .NET-Versionen auf Windows](https://learn.microsoft.com/dotnet/core/install/windows)

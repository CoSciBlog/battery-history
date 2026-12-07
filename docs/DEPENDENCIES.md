# Abhängigkeiten

Direkt verwendete Versionen stehen in [Directory.Packages.props](../Directory.Packages.props). `NuGet.Config` legt nuget.org für Restore und Audit fest. MSBuild behandelt Warnungen als Fehler.

| Abhängigkeit | Version | Lizenz und Aufgabe |
| --- | --- | --- |
| [Microsoft.WindowsAppSDK](https://www.nuget.org/packages/Microsoft.WindowsAppSDK/2.7.0) | 2.7.0 | Microsoft-Paketlizenz. WinUI, MRT und native Windows-App-Runtime-Komponenten für x86, x64, ARM64. |
| [CommunityToolkit.Mvvm](https://www.nuget.org/packages/CommunityToolkit.Mvvm/8.4.2) | 8.4.2 | MIT. Verwaltete MVVM-Basis und Source Generator im WinUI-Build. |
| [LiveChartsCore.SkiaSharpView.WinUI](https://www.nuget.org/packages/LiveChartsCore.SkiaSharpView.WinUI/2.2.0) | 2.2.0 | MIT. Stabiles Community-Paket für Zeitachsen, Linien, Flächen und Balken. Windows-Assets für .NET 6/8 sind mit .NET 10 und WinUI 2.7 gebaut und unter x64 aufgerufen. |
| [Microsoft.Data.Sqlite](https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.15) | 10.0.15 | MIT. Verwalteter Provider mit transitiver nativer SQLite-Bibliothek über SQLitePCLRaw. Die SQLite-Integration ist auf x64 ausgeführt. |
| Microsoft.Extensions.DependencyInjection und Abstractions | 10.0.15 | MIT. DI für Desktop und Repository-Registrierung. |
| Microsoft.Extensions.Hosting.WindowsServices | 10.0.15 | MIT. Windows-Lebenszyklus und Generic Host, einschließlich Konfiguration, Optionen und DI als transitive Abhängigkeiten. |
| Serilog, Serilog.Extensions.Hosting, Serilog.Sinks.File | 4.4.2, 10.0.0, 8.0.0 | Apache-2.0. Strukturierte lokale Logs, Host-Einbindung, Dateirotation. |
| [xunit.v3](https://www.nuget.org/packages/xunit.v3/4.0.4) | 4.0.4 | Apache-2.0. Tests über Microsoft Testing Platform 2 im .NET-10-SDK. |
| [Microsoft.Testing.Extensions.TrxReport](https://www.nuget.org/packages/Microsoft.Testing.Extensions.TrxReport/2.5.3) | 2.5.3 | MIT. TRX-Report für Microsoft Testing Platform. |
| [coverlet.MTP](https://www.nuget.org/packages/coverlet.MTP/10.1.1) | 10.1.1 | MIT. Test-Coverage als Cobertura-Datei. |
| [System.Management](https://www.nuget.org/packages/System.Management/10.0.15) | 10.0.15 | MIT. WMI-Fallback und Boot-Zeit für Windows. |
| [System.Diagnostics.EventLog](https://www.nuget.org/packages/System.Diagnostics.EventLog/10.0.15) | 10.0.15 | MIT. Liest relevante Boot- und Energieereignisse im Windows-Systemprotokoll. |

`Microsoft.NET.Test.Sdk` 18.12.0 (MIT), `xunit.runner.visualstudio` 4.0.2 (Apache-2.0) und `coverlet.collector` 10.1.1 (MIT) sind verfügbar. Die anfängliche VSTest-Konfiguration war in dieser Kombination mit xUnit und .NET 10 inkompatibel. Die Solution verwendet deshalb den nativen MTP-Runner. [MTP und xUnit](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform) · [Coverlet für MTP](https://github.com/coverlet-coverage/coverlet/blob/master/Documentation/Coverlet.MTP.Integration.md)

## Geprüfte Kandidaten für spätere Etappen

Die stabilen Veröffentlichungen und Ziel-Frameworks wurden am 07.12.2026 über die offiziellen NuGet-Paketmetadaten geprüft. Die abgefragten Katalogeinträge wiesen keine direkten Advisories aus. Transitive Prüfung, Zielarchitektur und API-Verhalten sind mit dem jeweiligen späteren Feature zu verifizieren.

| Kandidat | Registrierte stabile Version | Lizenz und Kompatibilitätsprüfung |
| --- | --- | --- |
| Microsoft.Extensions.Hosting, Configuration und Options | 11.0.0 | MIT. Registrierte net10.0-Assets verfügbar. Der Setup-Host verwendet die kompatible 10.x-Linie. |
| Microsoft.Windows.CsWin32 | 0.3.371 | MIT. Buildzeit-Generator mit .NET-Standard-Metadaten. ABI der generierten P/Invokes je Architektur prüfen. |
| System.Management und System.Diagnostics.PerformanceCounter | 11.0.0 | MIT. net10.0-Assets, Windows-APIs. Rechte und optionale WMI-Provider am Zielgerät prüfen. |
| Microsoft.Diagnostics.Tracing.TraceEvent | 4.0.2 | MIT. .NET Standard 2.0. Vor Annahme Windows-ETW-Rechte und Native Assets prüfen. |
| LibreHardwareMonitorLib | 0.9.6 | MPL-2.0. net10.0 und weitere TFMs. Sensortreiber, Rechte und ARM64-Unterstützung sind gesondert zu prüfen. |
| MQTTnet | 5.2.0.1603 | [MIT laut Projektlizenz](https://github.com/dotnet/MQTTnet/blob/master/LICENSE). net8.0 und net10.0. |
| CsvHelper | 34.1.0 | MS-PL oder Apache-2.0. net10.0 und weitere TFMs. Exportformat und Escaping in der Integrationsetappe prüfen. |
| PDFsharp | 6.5.0 | Katalogmetadaten für die geprüfte Version melden AGPL-3.0-only. Für die spätere Auswahl ist eine Lizenzprüfung erforderlich. |

LiveCharts bringt SkiaSharp 3.119.2 und HarfBuzzSharp 8.3.1.3 mit. Die Release-Ausgaben enthalten die nativen Win32-Bibliotheken für x86, x64 und ARM64. Der Infobereich verwendet Windows-APIs. Der NuGet-Audit meldete für Teil 2 keine direkten oder transitiven Advisories. [LiveCharts-Installation](https://livecharts.dev/docs/winui/2.2.0/overview.installation)

Teil 4 verwendet ASP.NET Core aus dem .NET-10-Shared-Framework für das separate API-Programm. Portable Pakete enthalten die jeweilige selbstenthaltene Laufzeit. PresentMon 2.6.1 ist ein optionaler externer MIT-Konsolenadapter für x64-Windows. Nutzer geben den Pfad zur offiziellen Binärdatei an. [Teil-4-Bericht](reports/PART_04_REPORT.md)

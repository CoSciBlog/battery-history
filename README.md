# Battery History

Battery History records battery measurements and power sessions on Windows in a local SQLite database. It shows how quickly the battery drains, how its capacity changes over time, and what happened during each session. The WinUI 3 interface is available in English and German.

**Current alpha `0.1.0-alpha.10`** · [Download on GitHub](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.10) · [Changelog](CHANGELOG.md) · [Compatibility](docs/COMPATIBILITY.md)

## Features

- Live readings and history for one or more batteries, including charge level, power, capacity, battery health, and available runtime estimates.
- A dashboard with the last 12 hours of battery level, Windows uptime, and the duration of the current session.
- Battery charts distinguish charging from AC power and show estimated remaining runtime or time to full charge on a separate hours axis. Color legends explain the series and markers.
- Automatic sessions for battery power, AC power, charging, sleep, hibernation, and shutdown periods, with horizontal bars showing when each session started and ended.
- Dashboard, History, Sessions, Batteries, and Settings. Find statistics, comparisons, and energy analysis under **History → History views**. Hold **Ctrl** and scroll to zoom in the history chart.
- CSV export for all battery history, a selected date range, or one session.
- Right-click the tray icon and choose **Power plans** to switch Windows power plans. A check mark identifies the current plan.
- The tray popup shows battery level, discharge rate, remaining time, session start, rated CPU TDP, live CPU package power, and embedded-controller temperature when available. Windows notifications can be configured per rule.
- Hardware monitoring based on available data sources and selected settings.
- Local SQLite backup and restore, Windows battery report import from XML, and an optional token-protected, read-only REST API on loopback.

## Screenshots

**Dashboard in an earlier build**

![Dashboard with battery level, capacity, and recent history](docs/screenshots/dashboard.jpg)

**History**

![Battery power history in the WinUI app](docs/screenshots/verlauf.jpg)

## Install or run

| Package | How to use it |
| --- | --- |
| Portable ZIP | Extract the full archive to a writable folder and run `BatteryHistory.Desktop.exe`. Recording continues while Battery History is active in the system tray. |
| Setup | Installs for the signed-in Windows account. By default, Battery History starts in the system tray at sign-in and begins recording. |

Choose x64, x86, or ARM64 to match your Windows installation. The versioned downloads bundle the required .NET and Windows App SDK runtimes. The alpha installers are unsigned. [GitHub release and checksums](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.10) · [User guide (German)](docs/USER_GUIDE.md) · [Build status (German)](docs/BUILD_STATUS.md)

### Tray CPU readings

CPU TDP is the manufacturer's rated thermal design power. Battery History detects the default 28 W rating for the AMD Ryzen AI 9 HX 370 and HX 470. For other models, enter the manufacturer's rating under **Settings → More settings → Notification area → Tray tooltip**. [AMD processor specifications](https://www.amd.com/en/products/specifications/processors.html?product-0=AMD+Ryzen%E2%84%A2+AI+9+HX+470&product-1=AMD+Ryzen%E2%84%A2+AI+9+HX+370)

Live package power requires a Windows Energy Meter Interface CPU package channel. The EC temperature requires the corresponding Windows thermal zone. Hardware or drivers that omit a reading display a dash. [Windows Energy Meter Interface](https://learn.microsoft.com/en-us/windows-hardware/drivers/powermeter/energy-meter-interface)

### If the dashboard is empty

Check the full version below **Battery History** in the expanded sidebar or on the **About Battery History** page. In the older service-based version `0.1.0-alpha.3`, a disconnected or denied collector connection leaves the dashboard empty. To check recording independently, extract the current portable ZIP to a separate folder and run it. To switch to the user installation, back up any history you want to keep and uninstall the service-based version first. [Migration guide (German)](docs/USER_GUIDE.md#von-der-dienstversion-wechseln)

Battery History requires no account and sends no external telemetry. The optional REST API is disabled by default. [Privacy (German)](docs/PRIVACY.md)

## Development

The project uses C#, .NET 10, WinUI 3, SQLite, and xUnit. To build it, use Windows, PowerShell 7, and the .NET SDK specified in `global.json`.

```powershell
./scripts/Check-Environment.ps1
./scripts/Build.ps1 -Architecture x64
./scripts/Test.ps1 -NoBuild -Coverage
```

[Architecture](docs/ARCHITECTURE.md) · [Contributing](CONTRIBUTING.md) · [Changelog](CHANGELOG.md)

## Credits and license

Christoph Sauer (CoSciBlog) created the project and defined its requirements. **OpenAI Codex** assisted with design, implementation, testing, documentation, and packaging. [Credits](CREDITS.md)

The project's source code is available under the MIT license. Bundled runtimes and libraries are covered by their respective licenses and copyright notices. [MIT license](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)

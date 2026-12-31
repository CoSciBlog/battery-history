# Battery History

Battery History records battery measurements and power sessions on Windows in a local SQLite database. It shows how quickly the battery drains, how its capacity changes over time, and what happened during each session. The WinUI 3 interface is available in English and German.

**Current alpha `0.1.0-alpha.15`** · [Download on GitHub](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.15) · [Changelog](CHANGELOG.md) · [Compatibility](docs/COMPATIBILITY.md)

## Features

- Live readings and history for one or more batteries, including charge level, power, capacity, battery health, and available runtime estimates.
- A dashboard with up to 12 hours of battery history, a five-minute live battery power chart, and cards for energy, power, and the current session. It also shows Windows uptime.
- On supported laptops, the dashboard shows input power from the adapter separately from the battery charging rate. This live reading requires a compatible Windows sensor.
- Battery charts distinguish charging from AC power and show estimated remaining runtime or time to full charge on a separate hours axis. Color legends explain the series and markers.
- History projects remaining battery runtime into the future and displays the estimated end time at the current usage rate.
- Automatic sessions for battery power, AC power, charging, sleep, hibernation, and shutdown periods. A shared timeline above the session list shows up to 12 hours of activity.
- Shutdown sessions compare the last battery reading before shutdown with the first after startup. The net change includes startup and appears in percentage points and, when available, watt-hours.
- Open **Current Session** from the sidebar for details and CSV export. Find statistics, comparisons, and energy analysis under **History → History views**. Hold **Ctrl** and scroll to zoom in the history chart.
- CSV export for all battery history, a selected date range, or one session.
- Check GitHub for a newer version from **Settings → Updates**.
- Right-click the tray icon and choose **Power plans** to switch Windows power plans. A check mark identifies the current plan.
- The tray popup shows battery level, discharge rate, remaining time, session start, rated CPU TDP, live CPU package power, and embedded-controller temperature when available. Windows notifications can be configured per rule.
- Hardware monitoring based on available data sources and selected settings.
- Local SQLite backup and restore, Windows battery report import from XML, and an optional token-protected, read-only REST API on loopback.

## Screenshots

**Dashboard in an earlier build**

![Dashboard with battery level, capacity, and recent history](docs/screenshots/dashboard.jpg)

**History**

![Battery power history in the WinUI app](docs/screenshots/verlauf.jpg)

## Install

Download the versioned Setup installer for your Windows architecture (x64, x86, or ARM64). It bundles the required .NET and Windows App SDK runtimes and installs for the signed-in user. By default, Battery History starts recording in the system tray at sign-in. The alpha installers are unsigned. [GitHub release and checksums](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.15) · [User guide (German)](docs/USER_GUIDE.md) · [Build status (German)](docs/BUILD_STATUS.md)

### Tray CPU readings

CPU TDP is the manufacturer's rated thermal design power. Battery History detects the default 28 W rating for the AMD Ryzen AI 9 HX 370 and HX 470. For other models, enter the manufacturer's rating under **Settings → More settings → Notification area → Tray tooltip**. [AMD processor specifications](https://www.amd.com/en/products/specifications/processors.html?product-0=AMD+Ryzen%E2%84%A2+AI+9+HX+470&product-1=AMD+Ryzen%E2%84%A2+AI+9+HX+370)

Live package power requires a Windows Energy Meter Interface CPU package channel. The EC temperature requires the corresponding Windows thermal zone. Hardware or drivers that omit a reading display a dash. [Windows Energy Meter Interface](https://learn.microsoft.com/en-us/windows-hardware/drivers/powermeter/energy-meter-interface)

### If the dashboard is empty

Check the full version below **Battery History** in the expanded sidebar or on the **About Battery History** page. In the older service-based version `0.1.0-alpha.3`, a disconnected or denied collector connection leaves the dashboard empty. To switch to the user installation, back up any history you want to keep and uninstall the service-based version first. [Migration guide (German)](docs/USER_GUIDE.md#von-der-dienstversion-wechseln)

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

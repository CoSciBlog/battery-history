# Änderungsverlauf

## 0.1.0-alpha.15 – 2026-12-31

- The dashboard shows adapter input power alongside battery power when Windows reports a reliable input measurement. The card explains why a USB-C meter can show a higher reading and indicates when the sensor is unavailable.

## 0.1.0-alpha.14 – 2026-12-31

- Shutdown sessions show the net change in battery level and energy between shutdown and the first reading after startup. The session CSV includes the same changes. Existing sessions are updated when matching raw readings are available.

## 0.1.0-alpha.13 – 2026-12-17

- Check GitHub for newer Battery History releases from Settings. The app compares version numbers and links to the available release.
- Alpha installations can find newer prereleases. Stable installations look for stable releases.

## 0.1.0-alpha.12 – 2026-12-16

- History extends the remaining-runtime curve to the estimated end of battery operation and displays the expected duration and local end time.
- The Dashboard includes a five-minute live battery power chart, Energy and power cards, and a Current Session summary. These replace the separate Live Monitor page.
- The tray icon checks the Windows battery percentage every two seconds, including while the main window is minimized or hidden.
- Collapsing the sidebar gives the cards and charts the available width and aligns them with the page heading.

## 0.1.0-alpha.11 – 2026-12-10

- The Dashboard battery chart starts at the first reading available within the last 12 hours.
- Live Monitor and Current Session have their own sidebar entries.
- A shared timeline above the Sessions list shows up to 12 hours of color-coded session phases.
- Release downloads include versioned Setup installers for x64, x86, and ARM64 and a SHA-256 checksum file.

## 0.1.0-alpha.10 – 2026-12-10

- The sidebar shows the full installed version below the Battery History name.

## 0.1.0-alpha.9 – 2026-12-09

- Right-click the tray icon to switch Windows power plans. The menu marks the active plan and includes custom plans.
- The tray popup shows CPU TDP, live CPU package power, and EC temperature when available. Set the rated TDP manually for other CPU models in the tray tooltip settings.

- The Sessions page shows horizontal bars on a shared time axis with each session's start and end.
- The Dashboard and History distinguish active charging from AC power without charging. Both charts show estimated time to full charge when battery readings support it.
- Isolated readings, including a full battery after a measurement gap, remain visible on line and area charts.

## 0.1.0-alpha.8 – 2026-12-09

- The Dashboard and History battery level charts include a dashed line for estimated remaining runtime on a separate hours axis. History also offers runtime as its own metric.
- Chart legends explain data series and the markers for charging, discharging, measurement gaps, and session or system events.
- Remaining runtime is calculated from available battery readings and preserved when new history is compacted. It is also available in CSV exports.

## 0.1.0-alpha.7 – 2026-12-09

- The dashboard shows Windows uptime and current session duration in hours and minutes.
- The dashboard includes a compact chart of battery level over the last 12 hours.
- Hold Ctrl and scroll to zoom in or out in the history chart. Zoom stays within the selected period and works with a single measurement.
- Installers, portable ZIPs, and SHA-256 checksum files include the full version number in their filenames.
- The README and release notes are now in English.

## 0.1.0-alpha.6 – 09.12.2026

- Die Sessions-Ansicht zeigt die Betriebsphasen in zeitlicher Reihenfolge und bietet Filter für Zeitraum und Betriebsart. Notizen, Tags und Verbrauchsfilter entfallen in der Oberfläche.
- Automatische Session-Grenzen richten sich nach Stromquelle, Ladephase und Windows-Energiezustand. Ein und derselbe Wechsel in den Energiesparmodus oder Ruhezustand kann mehrere Windows-Meldungen liefern. Die Aufzeichnung fasst kurz aufeinanderfolgende Meldungen zu einer Phase zusammen.

## 0.1.0-alpha.5 – 09.12.2026

- CSV-Export für den gesamten gespeicherten Akkuverlauf, den gewählten Zeitraum oder eine einzelne Session. Die Datei enthält Einzelmessungen und verdichtete Zeitintervalle.

## 0.1.0-alpha.4 – 09.12.2026

- Die installierte App zeichnet im Benutzerkonto auf. Setup aktiviert standardmäßig den Start bei der Anmeldung. Ein erneuter Start öffnet das bereits laufende Fenster.
- Übersicht, Verlauf, Sessions, Akkus und Einstellungen bilden die fünf Hauptbereiche. Weiterführende Ansichten liegen beim jeweiligen Thema. Das Tray-Menü bietet vier Aktionen.
- Der Hinweis im Infobereich zeigt Akkustand, Entladerate, Restlaufzeit und Sessionbeginn.
- Anwendungsüberwachung, Spiele-Benchmarks, Desktop-Widget, Gaming-Overlay und FPS-Erfassung wurden entfernt. Frühere Anwendungs- und Benchmarkdaten bleiben in SQLite und lassen sich gezielt offline löschen.
- Collector und Clients verwenden Protokollversion 3. Der Info-Dialog zeigt die vollständige Alpha-Version.
- Der portable Collector beendet sich sauber, wenn die Desktop-App geschlossen wird.

## 0.1.0-alpha.3 – 08.12.2026

- Setup ermittelt das Konto der Windows-Sitzung automatisch. Bei erfolgreicher Erkennung entfällt die manuelle SID-Eingabe.
- Updates übernehmen das bestehende Konto für den Collector-Zugriff. Die manuelle Eingabe bleibt als Rückfall und für verwaltete Installationen verfügbar.

## 0.1.0-alpha.2 – 07.12.2026

- README mit Projektbeschreibung, Screenshots, Startanleitung und Hinweis zur Entwicklung mit OpenAI Codex.
- Credits und neue, einheitliche Versionsangabe für Anwendung, Installer und Release-Build.
- Portable ZIPs und Setup-Dateien für x64, x86 und ARM64 mit SHA-256-Prüfsummen.

## 0.1.0-alpha.1 – 07.12.2026

- Automatische Sicherung vor SQLite-Migrationen und transaktionaler Zähler für schnelle Statusabfragen in Schema 10.
- Wiederaufnahme ausstehender Benchmark-Auswertungen über SQLite, unabhängig vom Benachrichtigungspuffer.
- Geschützte Dienstkonfiguration und lokaler Setup-Build für x86, x64 und ARM64. Portable ZIP-Dateien mit Prüfsummen, Paketstückliste und Drittanbieterhinweisen.
- Bestätigte Offline-Wartung für Messwerte, Sessions, Anwendungen, Benchmarks, Logs und lokale Daten.

- Konfigurierbares Desktop-Widget, Gaming-Overlay und 14 native Erinnerungs- und Statusregeln.
- Benchmarks mit aktiven Messintervallen, Vergleichsansicht und optionalen PresentMon-Framezeiten. SQLite-Schema 8 speichert Zusatzdaten.
- Optionale lesende Loopback-API, Windows-XML-Berichtimport in Schema 9 und SQLite-Sicherungen.
- Eigenständige portable Windows-Pakete mit Tray-Aufzeichnung und paketlokalen Daten.

- Schaltbare Windows-Hardwareprovider und historische Geräte- und Energiezustände. Lokaler User Session Agent mit freiwilliger Prozessmessung, Vordergrundzeiten, App-Kategorien und Löschung.
- Kalenderstatistiken, Runtime- und Ladeprognosen, Session-Vergleiche, lokale Energieauswertung und gestaffelte Aufbewahrung ab SQLite-Schema 7.
- WinUI-Oberfläche für Übersicht, Live-Monitor, Verlauf, Sessions, Akkus, Ladehistorie, Gesundheit, Vergleiche, Statistik, Ereignisse und Diagnose.
- Zeitreihen mit Verdichtung, Zeitbereichen, Messlücken und Ladephasen. Session-Filter, Notizen und Tags über die lokale Pipe und SQLite-Schema 4.
- Windows-Infobereich mit dynamischem Symbol, kompakter Übersicht, konfigurierbarem Tooltip, Autostart und separater Aufzeichnungssteuerung.
- Dauerhafte Einstellungen für Sprache, Design, Fenster, Diagramme und Tooltip. DE/EN-Ressourcen für die neuen Ansichten.
- Native Windows-Akkuabfrage mit WMI-Fallback, getrennter Demo und kapazitätsgewichteten Gesamtwerten.
- SQLite-Zeitreihen, Akkugesundheit, Session-Statistiken und transaktionaler Wiederanlauf. Online-Backup und Restore in eine neue Datei.
- Daueraufzeichnung, lokales IPC-Protokoll und Skripte für einen automatisch startenden Collector-Dienst.

- Modulare .NET-10-Solution mit WinUI-3-Startfenster, Collector, lokaler SQLite-Grundlage und Umgebungsdiagnose.
- Deutsch und Englisch für das Startfenster, mit Systemdesign und expliziter Hell-/Dunkel-Auswahl.
- PowerShell-Skripte, Windows-CI, automatisierte Tests und Projektdokumentation.

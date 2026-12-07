# Änderungsverlauf

## Unveröffentlicht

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

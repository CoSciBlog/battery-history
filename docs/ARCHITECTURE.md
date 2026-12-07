# Architektur

| Projekt | Rolle | Direkte Projektabhängigkeiten |
| --- | --- | --- |
| Domain | Akku- und Session-Modelle, Aggregation und Energieintegration | – |
| Contracts | Versionierte IPC-Nachrichten, Framing und interaktiver Session-Kontext | – |
| Application | Provider- und Speicherschnittstellen, Session-Engine, Speichermodi und Demo | Domain, Contracts |
| Windows | Akku-IOCTLs, WMI-Fallback, Windows-Ereignisse, Pipe-Client und Infobereich-Interop | Application, Contracts |
| Persistence | SQLite-Migration, Single-Writer-Transaktionen, Abfragen und Backup | Application |
| Collector | Worker-Host, Messplan, Schreibwarteschlange und Pipe-Server | Application, Contracts, Windows, Persistence |
| Desktop | WinUI-3-Oberfläche, MVVM, LiveCharts, Tray, RESW und DI | Application, Contracts, Windows |
| Diagnostics | Direkte Akku- und Datenbankdiagnose sowie IPC-Client | Windows, Persistence |
| Integrations | Platz für optionale Adapter | Application, Contracts |

Der Collector schreibt die Aufzeichnung über einen exklusiven Prozess-Lock und genau einen Writer. Der Producer legt Beobachtungen in eine begrenzte Queue. Der Writer speichert Messwerte, Ereignisse und Session-Checkpoint in derselben SQLite-Transaktion. Bei Backendfehlern hält er das ausstehende Batch zurück und begrenzt Wiederholungen durch Wartezeiten. Der Desktop bezieht seine Daten im Betrieb ausschließlich über den Collector.

## Aufzeichnung und Sessions

Standard sind 5 Sekunden für Akkustatus und Leistung, 30 Minuten für Gesundheit und 15 Sekunden für Heartbeat. Die Datei `collector.json` im jeweiligen Config-Ordner, Umgebungsvariablen mit Präfix `BATTERY_HISTORY_` oder Kommandozeilenargumente konfigurieren `Recording`. Ein Beispiel liegt in [samples/collector.json](../samples/collector.json). Die Kommandozeile hat Vorrang. Collector-Messintervalle verwenden Windows-Timer ohne Wake-Anforderung.

Strukturgrößen und Antwortlängen werden vor nativen Lesezugriffen geprüft. Windows-Systemereignisse und Stromquellenbenachrichtigungen ergänzen die regulären Messungen. Systemzustand, Stromquelle und Akkuladezustand sind unabhängige Felder. Für eine Session hält der Checkpoint den letzten beobachteten Zustand, die Systemlaufzeit und die aktuellen Statistiken fest.

Der Provider nutzt SetupAPI, die Akku-IOCTLs und `GetSystemPowerStatus`. `CallNtPowerInformation` kann die Systemrestlaufzeit ergänzen. WMI liefert Ersatzdaten aus `root\wmi` bzw. `Win32_Battery`, sobald die nativen Abfragen keine Einzelwerte liefern. Die aggregierte Anzeige von Windows wird separat ausgegeben. Ein Treiberwert von 0 bleibt erhalten, unbekannte Sentinels werden zu `null`. Der Gesamtwert für Wh und W setzt vergleichbare absolute Werte aller erfassten Akkus voraus. Laufzeit, Ladezeit, Gesundheit, Verschleiß und Stromstärke sind abgeleitete Werte. Die Akkuleistung gilt für die Akkus. [Windows-Akkuinformationen](https://learn.microsoft.com/windows/win32/power/battery-information) · [Windows-Energiebenachrichtigungen](https://learn.microsoft.com/windows/win32/power/registering-for-power-events)

## IPC und Dienstbetrieb

Jede Anfrage verbindet sich lokal mit einem pro Operator-SID und Instanz benannten Pipe-Endpunkt. Ein 4-Byte-Präfix begrenzt JSON-Nachrichten auf 256 KiB. Der Dienst legt eine explizite ACL an, verweigert Netzwerk-Tokens und prüft nach Empfang die Benutzer-SID. Der Client prüft den Pipe-Eigentümer vor dem Senden. Leseabfragen öffnen bei einem Transportfehler eine neue Verbindung. Die manuelle Session-Beendigung wird einmal gesendet.

Teil 2 ergänzt dem Protokoll 1 die Operationen `Overview`, `Catalog`, `Series`, `SessionPage`, `SessionDetails`, `SaveAnnotation` und `SetRecording`. Der Desktop bricht seine ausstehenden Abfragen bei Navigation ab. Der Collector begrenzt jede Verbindung auf vier Sekunden und unterbricht lange Reihen- und Seitenabfragen über SQLite. Schreibanforderungen werden einmal gesendet. Die Datenbankannotation ändert den Recorder-Checkpoint nicht.

Die Aufnahmeoption `recording-preference.json` liegt im Collector-Konfigurationsordner. Der Collector validiert das Messintervall gegen die Health- und Lückenintervalle und speichert Änderungen atomar. Eine Pause beendet die aktuelle Aufzeichnungssession. Der Collector liefert weiterhin Live-Beobachtungen aus dem Arbeitsspeicher und pflegt den Datenbank-Heartbeat. Bei Fortsetzung beginnt ein neues Segment und die Pause erscheint als Messlücke.

## Oberfläche und Infobereich

Die Desktop-App speichert `desktop.json` im benutzerspezifischen Konfigurationsordner. WinUI stellt Navigation und Steuerelemente bereit. LiveCharts rendert die vom Collector verdichteten Zeitreihen. Der Tray verwendet `Shell_NotifyIcon` mit Version 4 und erneuter Registrierung bei `TaskbarCreated`. Der Rich Tooltip verwendet ein separates passives WinUI-Fenster, dessen Position auf Symbolbereich und Monitor-Arbeitsfläche basiert. Der Autostart verwendet den benutzerspezifischen Windows-Run-Schlüssel. [Win32-Infobereich](https://learn.microsoft.com/windows/win32/shell/notification-area)

Windows-Dienstbetrieb verwendet LocalService mit automatischem Start und konfigurierten SCM-Wiederholungen. Die Installations- und Deinstallationsskripte befinden sich in `scripts/`. Der Dienst benötigt eine explizite Operator-SID. Der installierte Desktop und die Diagnose wählen ihn über `--installed`. Der User Session Agent läuft im Desktop oder eigenständig mit `--session-agent`. Die Pipe prüft für eingehende Agent-Daten zusätzlich die tatsächliche Windows-Sitzungs-ID.

Das Dienstskript erwartet ein vollständiges Collector-Programmverzeichnis unter Program Files. In einer erhöhten PowerShell kann ein Administrator den für den IPC-Zugriff vorgesehenen Operator anhand seiner SID konfigurieren. `-StartNow` startet den Dienst sofort; sonst greift der automatische Start beim nächsten Windows-Start. Die Deinstallation löscht die Dienstregistrierung und erhält die historischen Daten.

```powershell
./scripts/Install-CollectorService.ps1 -CollectorExecutable '<Pfad unter Program Files>\BatteryHistory.Collector.exe' -OperatorSid '<SID>' -WhatIf
./scripts/Uninstall-CollectorService.ps1 -WhatIf
```

## Speicherorte

| Modus | Datenbank | Einstellungen und Logs |
| --- | --- | --- |
| Entwicklung | `%LocalAppData%/BatteryHistory/Development/data/` | `Development/config/`, `Development/logs/` |
| Installiert | `%ProgramData%/BatteryHistory/data/` | Für UI `%LocalAppData%/BatteryHistory/`, für Dienst `%ProgramData%/BatteryHistory/` |
| Portabel | `data/` neben der portablen Anwendung | `config/`, `logs/` und `backups/` im portablen Ordner |

`StoragePaths` löst die Verzeichnisse zentral auf. Die Entwicklung verwendet lokale Benutzerrechte. Das Dienstskript berechtigt LocalService, SYSTEM und Administratoren am maschinenweiten Root. Der Operator erhält die für IPC benötigten Rechte. Ein portabler Root muss vom ausführenden Benutzer beschreibbar sein.

Desktop und Collector schreiben strukturierte lokale JSON-Logs. Pro Komponente gelten fünf Dateien mit je höchstens rund 4 MiB.

## Hardware- und Energieanalyse

Der Collector fragt CPU, GPU, VRAM, RAM, Datenträger, Netzwerk, Energieprofile, ACPI und USB unabhängig vom UI-Thread ab. Jeder Provider hat eine eigene Abtastrate und begrenzte Wartezeiten nach Fehlern. Der User Session Agent liefert interaktive Display-, Radio- und auf Wunsch eigene Prozessdaten. Die Pause unterbricht historische Schreibvorgänge für Akku-, Hardware- und App-Messungen. [Entscheidung und Implementierungsplan](decisions/0009-local-analysis.md)

Teil 3 erweitert Protokoll 1 um Hardware, Zeitreihen, Gerätezustände, Agent-Übermittlung, App-Kategorien und Analyse. Die Anwendung speichert Operatorbereiche getrennt. Sie begrenzt übermittelte Messungen, Abfragegrößen und Timeout. Der aufrufende Desktop hat keinen SQLite-Direktzugriff.

## Widget, Benchmarks und lokale Schnittstelle

Widget und Gaming-Overlay verwenden WinUI und die vorhandene lokale Pipe. Fensterzustand und Benachrichtigungsregeln liegen in `desktop.json`. Die Benchmark-Steuerung läuft im Collector. Ein optionaler PresentMon-Adapter liefert zeitlich zuordenbare Framezeiten aus der Benutzersitzung.

`BatteryHistory.LocalApi` ist ein eigenständiges, abschaltbares ASP.NET-Core-Programm. Es nutzt die bestehende autorisierte Pipe und einen festen Satz lesender Operationen. Die lokale Bearer-Authentifizierung und die App-Freigabe wirken zusätzlich. Im portablen Modus verwenden Desktop, Collector und API eine gemeinsame Paketwurzel und getrennte Prozesse. Datenbank und laufender Collector sind pro Wurzel abgegrenzt. [API](API.md) · [Portabler Modus](PORTABLE.md) · [Entscheidung](decisions/0010-local-extensions.md)

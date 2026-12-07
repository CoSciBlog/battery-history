# Review und Anforderungsabgleich

## Vorgehen

1. Ausgangsbuild, Tests, Projektstruktur, übermittelte Aufträge und Teilberichte abgleichen.
2. Datenpfade, Nebenläufigkeit, Dienstrechte, IPC, API und Import am Quellcode prüfen. Reproduzierbare Fehler korrigieren.
3. Messwert- und Session-Nachweise nach Quelle trennen. Mit einer Ersatzdatenbank Migration, Filter, Diagramme und Integrität prüfen.
4. Architekturen bauen, lokale Pakete samt Prüfsummen erstellen und ausführbare Zielarchitekturen testen.
5. Offene Abnahme und Freigabegrenzen im Release-Bericht festhalten.

Maßgeblich sind die eingefügten Aufträge. `LASTENHEFT.md`, `CODEX_ENTWICKLUNGSAUFTRAG.md` und das externe `schema.sql` fehlen im Checkout. Teil 1 bis 4 und die eingebetteten Migrationen sind verfügbar. Die Tabelle gruppiert zusammenhängende Anforderungen und verweist auf die betroffenen Module. **Getestet** umfasst automatisierte Prüfungen und bei angegebener Plattform auch Laufzeittests. **Hardwareabhängig** kennzeichnet fehlende Messquellen oder Prüfgeräte.

## Teil 1

| Anforderung | Status | Nachweis oder Grenze |
| --- | --- | --- |
| C#, .NET 10, Plattformziele und Modulgrenzen | Getestet | Solution, Projektreferenzen, x64, x86 und ARM64-Buildmatrix |
| Native Windows-Akkuabfrage und WMI-Fallback | Getestet | SetupAPI, Akku-IOCTL, GetSystemPowerStatus, WMI und Diagnose im Windows-Modul |
| Anwesenheit, Ladezustand, Akkustand, Hersteller, Modell, Chemie | Getestet | Native Daten und dokumentierte Fallbacks |
| Design-, Voll- und Restkapazität, Leistung, Spannung, Stromstärke | Getestet | Normalisierung mWh/Wh, mW/W, mV/V und (P/U); unbekannte Werte als NULL |
| Temperatur, Zyklen und treiberseitige Restlaufzeit | Hardwareabhängig | Nur Daten aus verfügbarer Firmwarequelle. Die Temperatur kann unbekannt bleiben. |
| Mehrakku, Wechsel, Geräteidentität und Aggregate | Getestet | Mehrakku-Fixtures, Gewichtung, gemischte Zustände und unbekannte Teildaten. Physischer Wechsel offen. |
| Durchschnitt, Spitzenwerte, Ladezeiten, Gesundheit, Verschleiß und Energie | Getestet | Domain-, Session- und Prognosetests, getrennte gemessene und rekonstruierte Energie |
| SQLite-Schema, Fremdschlüssel, WAL, Batch, Migration, Backup und Restore | Getestet | Migrationen 1–10, Versionsprüfung, automatische Sicherung vor Upgrade, geprüfte Restore-Kopie |
| Aufzeichnung, Pause, Resume, Intervalle, begrenzte Warteschlangen | Getestet | Collector- und Desktop-Regressionen mit eigener Testdatenbank |
| Windows-Dienst mit Least Privilege und Recovery | Implementiert | LocalService und Recovery-Konfiguration, echte SCM-Installation, Kontenwechsel und Neustart offen |
| Autorisierter lokaler IPC | Getestet | SID, DACL, Framing, Versions- und Größenlimits; reale Zwei-Konten-Abnahme offen |
| Automatische Sessions, Boot- und Energiegrenzen, Wiederanlauf | Getestet | Modell- und Crash-Recovery-Tests. Physische Zustandswechsel in der Hardwarematrix offen. |
| Session-Statistiken, Messlücken und Kennzeichnung | Getestet | Integration, Session-Rechner und Collector-Smoketest |
| Diagnose und expliziter Demo-Modus | Getestet | Reale native Messungen, getrennte Testdaten und Diagnose-Checks |

## Teil 2

| Anforderung | Status | Nachweis oder Grenze |
| --- | --- | --- |
| WinUI 3, MVVM und Navigation | Getestet | Desktop-Smoke x64 und x86 |
| Dashboard, Live-Monitor, Verlauf, Sessions, Akku und Gesundheit | Getestet | WinUI-Navigation und echte Collector-Daten |
| Kurven, Zeiträume, Einheiten, Messlücken, mehrere Akkus | Getestet | Chart-Abfragen und aggregierte Daten; Interaktionsprüfung auf Touch ausstehend |
| Session-Filter, Notizen, Tags, Vergleich und Export-Anknüpfung | Getestet | Session-Paging und SQLite-Test. CSV und PDF sind optional. |
| Tray, Rich Tooltip, anpassbare Inhalte und Kontextmenü | Getestet | Registrierung, beide Popup-Modi, Aufzeichnung beim Ausblenden, Aktionsmenü |
| Feldreihenfolge und frei benannte Tooltip-Gruppen | Teilweise implementiert | Reihenfolge und Gruppendarstellung vorhanden. Frei benannte Gruppen fehlen. |
| Startverhalten, Themen und Einstellungen | Getestet | Hell, Dunkel, System und Sichtbarkeitswechsel in der WinUI-Suite |
| Englisch und Deutsch | Getestet | Abgleich der Ressourcen und Sprachwechsel. Vollständiges sprachliches Lektorat offen. |
| Layout, Skalierung, Barrierefreiheit und Eingabegeräte | Teilweise implementiert | Tastaturnavigation, Beschriftungen und kleine Fenster vorhanden. Screenreader, Touch und echte gemischte DPI bleiben offen. |
| Aktualisierung bei sichtbaren Komponenten | Getestet | Abbruch beim Ausblenden, gedrosselte Diagrammabfragen und Prozessprofile |

## Teil 3

| Anforderung | Status | Nachweis oder Grenze |
| --- | --- | --- |
| Modulare Hardware-Provider mit Intervallen und Backoff | Getestet | Collector, eigenständiger User Session Agent, opt-in Provider |
| CPU-Takte, Kerne, Nutzung und Last | Getestet | Windows-Counter und WMI-Metadaten. Modell- und treiberabhängige Werte können fehlen. |
| GPU-Anbieter, Nutzung, VRAM und Gerätezuordnung | Hardwareabhängig | Verfügbare Windows-Counter und Treiberdaten, keine geschätzte Leistungsaufnahme einzelner Chips |
| RAM, Datenträger, aktive Displays und Helligkeit | Getestet | Windows-Quellen und echte interaktive Sitzung. HDR, VRR, DDC/CI und externe Helligkeit können fehlen. |
| Netzwerk, WLAN, WWAN, Ethernet und Bluetooth | Hardwareabhängig | Soweit Windows die Schnittstelle meldet. Kein Prüfgerät für jede Radioart. |
| Energieprofil, Display-Zustand, USB und Geräteereignisse | Getestet | Zustandswechsel und Quellenstatus. Aktive Gerätesteuerung ist optional. |
| Opt-in-Anwendungsaktivität, Gruppen, Kategorien und Löschung | Getestet | Windows-Session- und SID-Trennung, Generation gegen verspätete Meldungen |
| Zugeordnete Anwendungsenergie | Teilweise implementiert | Statistische Zusammenhänge und Ressourcenmessung verfügbar. Exakte Energie pro Prozess ist ohne geeignete Quelle nicht unterstützt. |
| Erweiterte Sessions, Tages-/Wochen-/Monatsstatistik, Prognoseintervalle | Getestet | Abdeckung, Reserve, Zeitfenster und Kontext in automatisierten Tests |
| Vergleiche und automatische Energiehinweise | Getestet | Schwellwerte, Qualität und Mindeststichproben |
| Aufbewahrung, Verdichtung und transaktionaler Rollback | Getestet | Rohdaten, Minuten- und Stundenstufen, Aggregate, Erhalt von Gesundheitsdaten |
| Geräte- und Analyseansichten, Privacy und Datenschutzoptionen | Getestet | Navigations- und IPC-Smoke, Prozessdaten standardmäßig aus |
| Performance je Provider und Gerätekombination | Teilweise implementiert | Begrenzte lokale Messungen, Hardware- und Energieabnahme offen |

## Teil 4

| Anforderung | Status | Nachweis oder Grenze |
| --- | --- | --- |
| Widget, dynamisches Symbol, Akku-, Session-, CPU-/GPU-Felder und Minidiagramme | Getestet | WinUI-MonitorSurface, gemeinsamer Collector |
| Widgetprofile, Schrift, Opazität, Theme, Position und Monitorwahl | Getestet | Natives Fenster, Geometrie-Fixtures. Physischer Monitorwechsel und gemischte DPI offen. |
| Schlagwortabhängige Benachrichtigungen | Getestet | 14 Regeln, native Shell, Hysterese, Cooldown, Offline-Entprellung |
| Externes Gaming-Overlay, Profile, Hotkey, Klick-durch | Getestet | Natives Overlay und Fensterstile geprüft. Exklusives Vollbild und Spiele offen. |
| CPU- und GPU-Temperatur | Hardwareabhängig | Keine eindeutig zuordenbare Quelle auf dem Prüfgerät. |
| FPS und Framezeiten über PresentMon | Getestet | Offizielle x64-Konsole, echte WPF-Frames, optionale x64-Windows-Integration |
| PresentMon auf nativem x86 und ARM64 | Nicht unterstützt | Geprüftes Release bietet ausschließlich x64-Konsolenbinary. |
| Benchmark-Start, Pause, Ende, Vergleich, Leistungsbezug und Qualitätsgrenzen | Getestet | SQLite-Runs, reale Session-Aktionen, zeitlich abgeglichene FPS/W und Tests |
| Abgesicherte, lesende REST-API mit App-Freigabe | Getestet | Loopback, Bearer, Limits, Fehler und explizites Opt-in in x64/x86 |
| Vorhandene Akkuberichte aus Windows-XML | Getestet | Echter Report, DTD-Schutz, Vorschau, Dedupe, getrennte Herkunft und Archiv |
| HTML-Import und SleepStudy | Optional | Keine belastbare gemeinsame Feldzuordnung implementiert. |
| Portable Aufnahme, Paketpfade, tray und optionale REST-API | Getestet | x64/x86. Parallelstart, Aufzeichnung im Tray, App-Ende und Datentrennung. ARM64 erstellt. |
| Einstellungsseiten, Datenschutz, Aufbewahrung, Backup und Restore | Getestet | Deutsche/englische UI, Sicherung und Restore-Kopie. Vollständige Löschung separat als Offline-Wartung. |
| Home Assistant, MQTT, Rainmeter, Gerätesteuerung, CSV und PDF | Optional | Dokumentierte Erweiterungspunkte. |

## Quellcodebefunde

| Befund | Änderung oder offener Nachweis |
| --- | --- |
| SQLite-Upgrade brauchte eine geprüfte Vorher-Kopie | Upgrade bricht bei fehlgeschlagener Sicherung ab und ändert kein Schema. Frühere Migrationen bleiben erhalten. |
| Status holte den Rohdatenbestand bei häufigen Lesezugriffen per `count(*)` | Schema 10 pflegt den exakten Transaktionszähler. Direkte Diagnosen älterer Sicherungen können weiterhin zählen. |
| Benchmarks konnten bei einer vollen Übergabewarteschlange unvollständig bleiben | SQLite enthält die chronologische Arbeitsliste. Ein einzelnes koalesziertes Signal weckt die Auswertung. |
| Dienstkonfiguration sollte keine Defaults aus dem Prozess-Arbeitsordner übernehmen | Dienstmodus verwendet den Anwendungsverzeichniskontext, geschützte Collector-Konfiguration und explizite Argumente. |
| Löschung fehlte für weitere Datenbereiche | Bestätigte Offline-Wartung mit Writer-Lease und transaktionaler Datenbanklöschung. |
| Native Handles, UI-Cancellation, Timer und Hintergrundabfragen | SafeHandle und `using` im Windows-Code. Windows-Smoketests prüfen Tray, Popup und Abschluss. Langzeitprofil und vollständiger Screenreader-Test offen. |
| Lizenz- und Buildartefakte fehlten | ZIP und Setup je Architektur, Prüfsummen und Paketstückliste. Signierung und öffentliche Freigabe ausstehend. |

[Build-Status](BUILD_STATUS.md) · [Testplan](TESTING.md) · [Abschlussbericht](reports/PART_05_REPORT.md)

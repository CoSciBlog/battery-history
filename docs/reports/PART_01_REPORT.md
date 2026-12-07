# Teil 1 – Kernsystem und Akkuaufzeichnung

Stand 07.12.2026 · Windows 11 Pro x64, Build 26300

## Ausgangslage und Entscheidungen

Die Solution und alle 14 Tests des Setup-Stands liefen vor den Änderungen. `LASTENHEFT.md`, `CODEX_ENTWICKLUNGSAUFTRAG.md` und das originale `schema.sql` waren im Checkout nicht vorhanden. Der eingefügte Auftrag und die bestehende Datenbankversion 1 waren die Grundlage. Die Umsetzung folgte den Etappen Akkuerfassung, SQLite, Collector/IPC und Sessions.

## Implementiert

| Bereich | Ergebnis |
| --- | --- |
| [Domain](../../src/BatteryHistory.Domain) und [Application](../../src/BatteryHistory.Application) | Einheitenmodell, Messqualität, Kapazitätsgewichtung, getrennte Lade- und Entladeenergie, Session-Zustandsmaschine und reproduzierbarer Demo-Provider. |
| [Windows](../../src/BatteryHistory.Windows) | SetupAPI und Akku-IOCTLs für Einzelakkus, Windows-Gesamtstatus, WMI-Fallback, gehashte Kennungen und optionale Energie-/Boot-Ereignisse. WinRT ist für spätere UI-Integration verfügbar. |
| [Persistence](../../src/BatteryHistory.Persistence) | Migration 1 → 3, numerische UTC-Zeitreihen, Akkugesundheit, System-/Energiesessions, transaktionaler Checkpoint, Online-Backup, Restore in eine neue Datei und Integritätsprüfung. |
| [Collector](../../src/BatteryHistory.Collector) und [Contracts](../../src/BatteryHistory.Contracts) | Konfigurierbare Hintergrundaufzeichnung, exklusiver Writer, begrenzte Queue, Heartbeat und Wiederanlauf. Lokales IPC mit Version, Byte-Limit, Zeitlimit, SID-Prüfung, ACL und Client-Prüfung des Pipe-Eigentümers. |
| [Diagnostics](../../src/BatteryHistory.Diagnostics) und [Desktop](../../src/BatteryHistory.Desktop) | Text- und JSON-Ausgabe, nativer Modus, WMI, getrennte Demo, IPC-Abfragen, manuelle Session-Grenze und SQLite-Wartung. WinUI prüft die IPC-Verbindung beim Start. |
| [Skripte](../../scripts) und [Beispielkonfiguration](../../samples/collector.json) | Isolierter Live-Test, explizite Dienstinstallation und Deinstallation sowie dokumentierte Standardintervalle. |

Die historischen Akkumessungen und der Session-Checkpoint werden pro Batch in einer Transaktion gespeichert. Ein tatsächlicher Nullwert bleibt erhalten. Unbekannte oder nicht vergleichbare absolute Werte können im Gesamtwert leer sein. Die Leistungsintegration nutzt gültige monotone Intervalle und trennt Vorzeichenwechsel. Rekonstruierter Verbrauch während gemeldeter Schlafzustände beruht auf vergleichbaren Kapazitätsmessungen.

## Verifikation und Korrekturen

Der erste Build hat Compiler- und Analyzerfehler bei der nativen Integration gefunden. Die korrigierte Schnittstelle prüft P/Invoke-Ergebnisse und verwendet geprüfte ABI-Größen. Der erste Live-Test konnte die IPC-Verbindung beim kalten Prozessstart noch nicht nutzen. Der Test wartet jetzt auf den ersten über IPC abrufbaren Checkpoint. Der nächste Lauf zeichnete 25 Messungen zu einem physischen Akku auf, las sie über die Named Pipe und verifizierte SQLite-Integrität, manuelle Session-Grenze, Wiederanlauf nach Prozessabbruch und kontrollierten Stopp.

Die direkte native Abfrage lieferte auf dem Prüfgerät 100 %, 80,08 Wh verbleibende und maximale Kapazität sowie 0 W im Netzbetrieb. Die spätere native Diagnose bestätigte die Entladung im Akkubetrieb mit 99,0 %, 79,279 Wh und −12,866 W. Spannung war verfügbar. Temperatur und Ladezyklen blieben in der ersten Diagnose unbekannt. Die separat erzwungene WMI-Diagnose lieferte 100 % und 80,08 Wh im Netzbetrieb. Die Demo lief als ausdrücklich gewählter Diagnostikmodus. [Build- und Testmatrix](../BUILD_STATUS.md)

Debug x64 und Release x64, x86 und ARM64 bauten erfolgreich. Die PE-Zielarchitektur wurde für alle drei Release-Programme kontrolliert. Je 36 Tests bestanden in x64 Debug, x64 Release und x86 Release. Der WinUI-Starttest lief anschließend in x64 und x86. Das NuGet-Audit meldete für direkte und transitive Abhängigkeiten keine Advisories.

Der vor dem Ruhezustand gestartete Live-Test lief in ein Timeout. Nach der Wiederaufnahme bestanden die Release-Läufe in x86 und x64. Beide lieferten je 24 Messungen, drei Session-Segmente und `integrity_check = ok`. Die Ergebnisse stehen in `artifacts/collector-tests/verify-d00510eac0f5/` (x86) und `artifacts/collector-tests/verify-3b243ca2fc53/` (x64). Der Windows-Systemlog bestätigte Suspend und Resume für Hibernate sowie Ereignisse für Modern Standby. Der vollständige Collector-Verlauf über einen physischen Wechsel bleibt zur Abnahme offen.

## Offene Systemabnahme

Physische Mehrakkuwechsel, ein Rechner ohne Akku, Standby, Ruhezustand und Fast Startup wurden per Testdaten abgedeckt. Echte Hardware-/Windows-Übergänge sowie Windows 10 und native ARM64-Ausführung bleiben zur Abnahme offen. Dienstregistrierung und echte SCM-Recovery setzen eine gesonderte Freigabe und ein passendes Testsystem voraus. IPC unter verschiedenen realen lokalen Konten ist ergänzend zu den Token-/ACL-Tests zu prüfen. Die Fehlerbehandlung für SQLite-E/A und belegten Datenträger ist implementiert. Die Testdatenbank wurde für den Rollback-Test gezielt mit einem ungültigen Batch belastet.

Die visuelle Oberfläche, Taskleistenintegration und die Erfassung personenbezogener interaktiver Prozessdaten gehören zu den folgenden Entwicklungsteilen. [Roadmap](../ROADMAP.md) · [Bekannte Einschränkungen](../KNOWN_ISSUES.md)

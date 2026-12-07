# Battery History – Teil 3

Stand 07.12.2026 auf Windows 11 Pro x64 mit .NET SDK 10.0.404 und Windows App Runtime 2.7.

## Ausgangslage

Der Ausgangsstand aus Teil 2 baute unter x64. Alle 38 Tests bestanden. `LASTENHEFT.md` und `CODEX_ENTWICKLUNGSAUFTRAG.md` waren weiterhin nicht im Checkout. Der eingefügte Auftrag und die bestehende Projektarchitektur bildeten die Grundlage. [Implementierungsplan](../decisions/0009-local-analysis.md)

## Messquellen und tatsächliche Unterstützung

| Quelle | Implementiert | Geräteabhängige Grenzen |
| --- | --- | --- |
| CPU | Windows-PDH für Gesamtauslastung, logische Prozessoren und Frequenzzähler. WMI liefert Modell, Hersteller, Kerne und Threads. | Frequenz hängt vom verfügbaren Windows-Zähler ab. CPU-Package-Leistung, CPU-Temperatur, Watt-Limits und Throttling sind unbekannt. Die konfigurierten Min-/Max-Prozessorzustände erscheinen separat. |
| GPU | PDH gruppiert WDDM-Engines nach LUID und physischem Adapter. GPU-Auslastung ist die stärkst ausgelastete Engine. WMI liefert Adaptermodelle. | Vendor-Sensoren, Speichertakt, Temperatur und gemessene Watt fehlen. Die WMI-Adapterinventarliste und die PDH-Kennungen werden getrennt angezeigt. Die Erfassung fragt keine diskrete GPU über eine Vendor-API ab. Der Einfluss auf D3cold ist noch zu messen. |
| RAM und VRAM | `GlobalMemoryStatusEx` für physischen RAM. WDDM-Zähler für dedizierte, geteilte und zugesicherte Grafikspeichernutzung. | Die VRAM-Felder sind Nutzungszähler. Ein verlässliches freies VRAM-Budget ist offen. |
| Datenträger | PDH liest physische Lese-/Schreibraten und aktive Zeit pro Instanz. | Verfügbarkeit hängt vom jeweiligen Windows-Zähler ab. |
| Displays | Aktive Pfade und Auflösung, effektive Skalierung, nominelle oder virtuelle Bildwiederholrate, DRR auf unterstütztem Windows, internes/externes Ziel, Advanced Color und interne WMI-Helligkeit. Ein natives Ereignis liefert den Bildschirmzustand an den integrierten Agent. | Adaptive Sync oder herstellerspezifische VRR-Fähigkeiten sind unbekannt. Externe Helligkeit und HDR-Details hängen von Windows und Gerät ab. Der eigenständige Agent ohne Fenster erhält keine Fensterbenachrichtigung zum Bildschirmzustand. |
| Netzwerk | WLAN, Ethernet und WWAN mit Schnittstellenzahl, Verbindungszustand und Raten. Native Wi-Fi ergänzt Funkzustand und gegebenenfalls RSSI. WinRT-Radios ergänzen Bluetooth und WWAN. | Keine SSIDs, Adressen oder Funkprofile im Verlauf. RSSI hängt von Treiber und Windows-Zugriff ab. Flugzeugmodus bleibt unbekannt. Ein verfügbarer Provider belegt keine vorhandene Mobilfunkhardware. |
| Energie | Klassische Schemas, Auswahl, Netz-/Akkubetrieb, Energiesparstatus, effektiver Windows-Leistungsmodus und konfigurierte Prozessorgrenzen. | Windows kann einzelne Werte auslassen. Die Erfassung ist lesend. |
| Hardware-Sensoren und USB | Optionale ACPI-Thermalzonen und PnP-Zahlen je USB-Treiberklasse. | ACPI-Thermalzonen sind Plattformwerte. Aktive Vendor-Sensoren, Seriennummern und USB-Leistungsaufnahme werden nicht erhoben. |

Jeder Provider kann separat deaktiviert werden. PDH, WMI und die zusätzlichen Win32-/WinRT-Abfragen verwenden vorhandene Windows-Schnittstellen. Teil 3 fügt keine Paketabhängigkeit und keinen Hardwaretreiber hinzu. [PDH](https://learn.microsoft.com/windows/win32/perfctrs/using-the-pdh-functions-to-consume-counter-data) · [DisplayConfig](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-querydisplayconfig) · [Leistungsmodus](https://learn.microsoft.com/windows/win32/api/powersetting/nf-powersetting-powerregisterforeffectivepowermodenotifications)

## Anwendungen und Datenschutz

Die Aufzeichnung ist standardmäßig ausgeschaltet. Der User Session Agent liefert nach Aktivierung ausschließlich Prozesse desselben Windows-Kontos in seiner Sitzung. Prozess-ID, Startzeit, Boot und Windows-Sitzung trennen wiederverwendete IDs. Ein Windows-Hook ermittelt Vordergrundzeiten anhand der Prozess-ID. Die Methode erfasst keine Fenstertitel. Die Erfassung speichert ausführbare Dateinamen ohne vollständigen Pfad sowie Ressourcenwerte und beobachtete Zeiten. Prozessenden zwischen Messungen werden als erkanntes Ende angezeigt. Kurzlebige Prozesse zwischen den Stichproben können fehlen.

Bekannte Programm- und Helfernamen werden lokal gruppiert. Kategorien lassen sich korrigieren und mit eigenen Bezeichnungen versehen. Das Löschen entfernt die aktuellen Operator-Daten und schaltet die Erfassung in derselben Datenbanktransaktion aus. Ein Generationswechsel verwirft veraltete Prozessmeldungen. Vorhandene externe Backups gehören zu ihrem jeweiligen Speicherstand.

CPU und GPU zeigen gemessene Windows-Zähler. Allgemeine Prozess-E/A kann Datenträger-, Geräte- und Kommunikationsoperationen enthalten. Per-Prozess-Netzvolumen wird mangels verifizierter Quelle ausgelassen. `powercfg /srumutil` ist ein dokumentierter Export für Windows-Energieschätzungen. Ein fortlaufender, hinreichend genauer Join mit den erfassten Prozessen und der gemessenen Akkuenergie wurde für dieses System nicht belegt. Die Anwendung zeigt daher Ressourcenaktivität und Zusammenhänge. Die gesamte Akkuenergie bleibt dem Gerät und seiner Session zugeordnet. [Powercfg und SRUM](https://learn.microsoft.com/windows-hardware/design/device-experiences/powercfg-command-line-options#srumutil)

PDH liefert für diesen Anwendungsfall Ressourcenaktivität. ETW könnte zusätzliche E/A-Ereignisse und genauere Prozessgrenzen liefern, würde aber weiterhin eine validierte Energiezuordnung und passende Aufzeichnungsrechte erfordern. Teil 3 liest und verändert die SRUM-Datenbank nicht.

## Auswertungen und Aufbewahrung

- Die Analyse zeigt kalenderbezogene Zeiträume, Energie, Nutzungsdauer, Lade- und Entladeleistung, Standby-Verbrauch, Akku-Gesundheit und Firmware- bzw. Äquivalentzyklen. Angezeigte Energiesummen berücksichtigen vollständig im Zeitraum liegende Sessions mit gültiger Messung oder Rekonstruktion.
- Prognosen geben einen Bereich und Konfidenz an. Quellen sind Momentanleistung, abgedeckte 1-/5-/15-/30-/60-Minuten-Fenster, aktuelle Session, vergleichbare frühere Sessions und bei ausreichenden Daten ein ähnliches Anwendungsszenario. Die Mindestreserve ist einstellbar. Für das Laden gibt es eine gesonderte Schätzung mit langsamerem Endbereich.
- Session-Details zeigen die zum Zeitfenster passenden Akku-, CPU-, GPU-, App- und Zustandsdaten. Der Vergleich von zwei bis vier Sessions zeigt Startladung, Kapazität, Abdeckung und Rahmenbedingungen. Die automatische Auswertung prüft Mindestabdeckung und Stichprobengrößen. Sie ändert keine Geräteeinstellungen.
- Die Aufbewahrung beginnt mit 30 Tagen Rohdaten, danach Minutenwerte bis Tag 90, 5-Minuten-Werte bis Tag 365, Stundenwerte bis Tag 1095 und anschließend Tageswerte. Die Zeitgrenzen sind einstellbar. Aggregate erhalten Anzahl, Minimum, Maximum, Gewichtung, Abdeckung und Qualität. App-Aggregate erhalten die gruppierten Ressourcenwerte. Sessions bewahren die integrierte Energie und die Akku-Gesundheitsproben bleiben erhalten. Abfragen alter, angeschnittener Zeitbereiche verwenden die Auflösung des vorhandenen Aggregats. [Datenbank](../DATABASE.md)
- Nach der Verdichtung bleibt der Ressourcenverlauf pro Anwendungsgruppe auswertbar. Start und erkanntes Ende einzelner Prozesse bleiben gespeichert. Ressourcendetails pro Prozess sind im Rohzeitraum verfügbar.

## Prüfungen

| Nachweis | Ergebnis |
| --- | --- |
| Etappe 8 | x64 Debug und 42 Tests. Eine echte interaktive Display-Meldung wurde angenommen, eine falsche Sitzungs-ID abgelehnt. RAM-Historie war über die Pipe abrufbar. |
| Etappe 9 | x64 Debug und 44 Tests. Echter Prozess des Operators, Vordergrund-Hook, authentifizierte Übermittlung, Ausschalten und Löschen im getrennten Testprofil. |
| Etappe 10 | 50 Tests im finalen Stand. Prognosebereiche, Abdeckung, Statistik, Mindeststichprobe für Korrelation, idempotente Verdichtung und transaktionaler Rollback bei blockiertem Löschen sind geprüft. |
| Architekturmatrix | Debug x64 und Release x64, x86 und ARM64 ohne Warnungen und Fehler gebaut. Je 50 Tests in x64 Debug, x64 Release und x86 Release bestanden. |
| Live x64 und x86 | Reale Akkudaten und RAM-Zeitreihe, authentifizierter eigenständiger Agent, Prozessmessung mit Löschtest, Replay-Schutz, Analyse-Endpunkte und Tray geprüft. Der Collector zeichnete nach dem Desktop-Ende weiter auf. |
| Wiederanlauf x64 | 24 Messungen, drei Sessions, manueller Schnitt, Wiederanlauf nach Prozessabbruch und `integrity_check = ok`. |
| Audit und Ressourcen | Keine direkten oder transitiven NuGet-Advisories. 534 deutsch-englische Ressourcenschlüssel stimmen überein. Alle PowerShell-Skripte geparst. |

Die finalen Nachweise liegen in `artifacts/desktop-tests/verify-ui-51491503ac/` (x64) und `artifacts/desktop-tests/verify-ui-c9f7d31f49/` (x86). Der Collector-Wiederanlauf steht in `artifacts/collector-tests/verify-ffd2ea73d9e0/`. TRX, Coverage und 32-Bit-XML liegen unter `artifacts/TestResults/`. [Build-Status](../BUILD_STATUS.md)

Die SQLite-Prüfung eines x86-Live-Laufs ergab Schema 7, eine aktive Anzeige, 24 logische CPU-Instanzen, drei getrennte WDDM-Adapterkennungen und einen erfassten effektiven Leistungsmodus. Die Zahl der WDDM-Kennungen belegt keine Zahl physischer GPUs. Nach dem Löschtest waren im isolierten Profil keine Anwendungsgruppen mehr vorhanden. `integrity_check` meldete `ok`.

## Verbleibende Abnahme

Windows 10 22H2, ein natives ARM64-Gerät, mehrere physische GPUs und Displays, echte WWAN-Hardware, externe Helligkeit, GPU-D3cold-Verhalten und Kontotrennung über zwei echte Konten bleiben zur Systemabnahme offen. Die Prozess- und Hardware-Korrelation wurde auf einem einzelnen Rechner und mit reproduzierbaren Testdaten geprüft. Die langfristige CPU-, Energie- und Datenbanklast über mehrere Wochen ist noch zu messen.

[Roadmap](../ROADMAP.md) · [Bekannte Einschränkungen](../KNOWN_ISSUES.md)

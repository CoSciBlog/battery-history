# Battery History – Teil 5 von 5

Stand 07.12.2026. **Lokaler Alpha-Kandidat 0.1.0-alpha.1.** Die technische Entwicklung ist dokumentiert. Die Freigabe einer stabilen Version hängt von den unten genannten Abnahmen ab. Die Testbasis ist Windows 11 Pro x64, Build 26300, mit einem physischen Akku und einem Monitor.

## Anforderungen und Änderungen

Die Kernfunktionen für Akku, Sessions, Desktop, Statistiken, Hardware, Widget, Gaming, Benchmark, XML-Import, API und portable Speicherung wurden ab Teil 1 anhand des Quellcodes und der Teilberichte abgeglichen. Der [Anforderungsabgleich](../REVIEW.md) enthält Status und Lücken je Funktionsgruppe. Im Checkout fehlen die Originaldateien `LASTENHEFT.md` und `CODEX_ENTWICKLUNGSAUFTRAG.md`. Referenz sind die eingefügten Teilaufträge.

Schema 10 fügt eine geprüfte Sicherung vor der Migration einer vorhandenen Datenbank hinzu. Der Rohdatenzähler bleibt bei Einfügungen, Aggregation und Löschung transaktional konsistent. Die Benchmark-Auswertung findet ausstehende Läufe anhand ihres SQLite-Status und kann sie nach einem Prozessabbruch wieder aufnehmen. Der Installer wurde für lokale Builds ergänzt. Die dazugehörigen Routinen prüfen den Installationspfad, konfigurieren einen LocalService-Collector mit festgelegter Operator-SID und schützen das maschinenweite Datenverzeichnis.

## Akku- und Session-Nachweis

Die native Erfassung und der ausdrücklich gewählte WMI-Pfad meldeten 80 %, 64,064 Wh Restkapazität und je 80,080 Wh für Voll- und Auslegungskapazität. Beide meldeten 36,648 W Ladeleistung bei 16,842 V am Netz. `Win32_Battery` meldete ebenfalls 80 %. Der in dieser Netzsituation gemeldete WMI-Sentinel 71.582.788 Minuten wurde als unbekannte Restlaufzeit behandelt. Das Gerät meldete keine Zykluszahl und keine Akkutemperatur. Der Vergleich war ein zeitnaher Schnappschuss. Er ist keine Kalibrierung der Firmware. Messwerte und Vergleichszeit wurden ohne Seriennummer im lokalen Prüfergebnis abgelegt.

Die Collector-Tests speicherten mit dem echten Akku 23 Messungen unter x64 und 24 unter WoW64. Beide Läufe enthielten drei Sessions und meldeten SQLite-Integrität `ok`. Manuelles Ende, Prozessabbruch, Wiederanlauf und kontrollierter Prozessstopp waren nachweisbar. Die Modelltests decken Energieintegration, gemischte Leistung, Packwechsel, Treiberlücken, Fast Startup, Schlafzustandsrekonstruktion und monotone Dauer bei Uhrkorrektur ab. Echte Neustarts, Shutdown, Hibernate, Modern Standby, Uhrumstellung und Stromverlust wurden auf dem Arbeitsgerät nicht ausgelöst.

## Datenbank, Sicherheit und Datenschutz

Die Suite bestätigt den Erhalt der Vorversion im Backup, das Upgrade auf Schema 10, Writer-Sperre und Löschung mit konsistentem Zähler. Der erste neue Löschtest fand einen nach Migration 7 umbenannten Tabellennamen. Der Löschvorgang wurde zurückgerollt. Nach der Korrektur bestand der Test. Ein-Tag-, 30-Tage-, Ein-Jahr- und Vier-Jahres-Datenbanken mit zwei konstruierten Akkupacks liefen durch Integritäts-, Diagramm- und Sessionprüfungen. Der größte synthetische Bestand enthielt 210.240 Akkuaufnahmen, 8.760 Energiesessions und 186.880 Anwendungsressourcen-Zeilen. Die zusammen ausgeführten Abfragen für die große Kurve, die Kurzreihe und den Session-Filter benötigten in dieser Ausführung 431 ms.

Die API bleibt standardmäßig deaktiviert und verwendet IPv4-Loopback, Bearer-Authentifizierung und ein gesondertes Opt-in für Anwendungsdaten. Named Pipe und Collector prüfen lokale SID und Zugriffsrechte. Windows-XML wird begrenzt und ohne DTD oder externe Ressourcen verarbeitet. Die App speichert beobachtete Prozessdaten erst nach Aktivierung. Bestätigte Offline-Wartung ergänzt den vorhandenen UI-Löschdialog. Diagnoseausgaben und Backups können weiterhin sensible Daten enthalten. [Datenschutz](../PRIVACY.md) · [API](../API.md)

## Performance

Der Collector liest den Rohdatenbestand für Statusantworten jetzt über den SQLite-Zähler. Ausgeblendete Fenster und deaktivierte Provider begrenzen ihre Berechnung und Abfragen. In der zwölfsekündigen Messung nutzte der Collector allein 0,231 % Gesamt-CPU und 82,6 MiB Working Set. Der integrierte PresentMon-Adapter bestätigte in einem separaten Lauf 237 echte Framezeiten aus einer lokalen Animation. Die Kurzserie belegt keinen zusätzlichen Verbrauch in Watt. [Performance-Bericht](../PERFORMANCE.md)

## Release, Tests und offene Abnahme

Je 62 automatisierte Tests bestanden unter x64 Debug, x64 Release und im x86-Runtime-Prozess. Die x64-Laufzeitsuite prüfte die UI mit realem Akku, Hardware, Prozessdaten, Analyse, Widget, Overlay, Benchmarks, Windows-Benachrichtigungen und XML-Berichtimport. Die Loopback-API bestand die Zugriffsbeschränkungen in x64 und x86. Die portablen Payloads wurden aus den Alpha-ZIPs entpackt und in x64 und x86 erfolgreich ausgeführt. Die Prüfsummen, Runtime-Versionen und Architekturgrenzen stehen im [Release-Bericht](../RELEASE_REPORT.md). Der [Build-Status](../BUILD_STATUS.md) dokumentiert die Builds und den NuGet-Audit.

Für eine stabile Fassung fehlen die vollständige SCM- und Mehrkontenabnahme, eine Hardwarematrix für Windows 10 und ARM64, tatsächliche Stromzustands- und Mehrakkutests, Speicherfehler auf kontrollierter VM, gemischte DPI, Touch, Screenreader, reale Spiele sowie wiederholte Verbrauchsmessungen. CPU- und GPU-Temperatur bleiben auf geeignete Quellen angewiesen. HTML und SleepStudy sowie die langfristigen Integrationen bleiben optional. Signierung benötigt ein geeignetes Zertifikat. Ein öffentlicher Upload steht unter separater Freigabe.

[Freigabe-Checkliste](../RELEASE_CHECKLIST.md) · [Hardwaretestplan](../HARDWARE_TEST_PLAN.md) · [Benutzeranleitung](../USER_GUIDE.md)

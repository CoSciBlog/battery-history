# Battery History – Teil 2

Stand 07.12.2026 auf Windows 11 Pro x64 mit .NET SDK 10.0.404 und Windows App Runtime 2.7.

## Funktionsumfang

| Bereich | Ergebnis |
| --- | --- |
| Übersicht und Live-Monitor | Gesamtladung, Kapazitäten, Leistung, Restzeiten, Gesundheitswerte, Session und Systemlaufzeit. Einzelakkuwerte zeigen Quelle, Qualität und fehlende Messwerte. |
| Verlauf, Vergleiche und Statistik | Zeitbereiche von fünf Minuten bis zum gesamten Bestand und freie Zeitwahl. Linie, Fläche, Balken, Zoom, Verschieben, Tooltip, Serienauswahl, Ladephasen und Messlücken. Vergleich zweier Zeitreihen derselben Einheit. |
| Sessions, Ladehistorie und Ereignisse | Paginierte Filter nach Zeitraum, Typ, Dauer, Energie, Leistung und Akku. Details mit Lade- und Leistungskurve, Ereignissen, Datenqualität und zugehörigen Akkus. Tags und Notizen sind speicherbar. |
| Akkus und Gesundheit | Aktuelle sowie historisch erkannte Akkus, Kapazitätsentwicklung, Zyklen, Spannung, Temperatur und Verschleiß nach Provider-Verfügbarkeit. |
| Diagnose und Einstellungen | Collector-Status, Heartbeat, Datenbankversion, Messanzahl und lokale Pfade. Persistente Darstellung, Sprache, Diagramme, Start, Fenster, Tooltip und Aufzeichnungsparameter. |
| Windows-Infobereich | Sieben Symbolmodi, Warnschwellen und Farben, Wiederanmeldung bei `TaskbarCreated`, Standard- und Rich Tooltip, kompakte Übersicht und Kontextmenü. Die Oberfläche kann geschlossen werden, während der Collector weiter misst. |

Der Desktop verwendet die authentifizierte lokale Pipe aus Teil 1. SQLite-Schema 4 ergänzt Anmerkungen und einen Ladezustand-Zeitindex. Beim Pausieren beginnt eine Messlücke. Der Collector liefert währenddessen Live-Daten aus dem Speicher. Die Energieansicht weist abgelegten Sessions die Energie zum jeweiligen Endzeitpunkt zu. Für Pack-Spannung, -Strom und -Temperatur benötigt die Ansicht einen ausgewählten Akku.

## Prüfung

| Prüfung | Nachweis |
| --- | --- |
| Debug x64 | Vollständiger Build ohne Warnungen und Fehler. 38 xUnit-Tests mit Coverage bestanden. |
| Release x64, x86 und ARM64 | Die Solution und nativen Grafikpakete sind für die drei Zielplattformen ohne Warnungen und Fehler gebaut. Je 38 xUnit-Tests auf x64 und unter der 32-Bit-Runtime bestanden. ARM64 wurde auf x64 kompiliert. |
| Live-Desktop x64 und x86 | Je ein Akku über den Windows-Akkutreiber, reale Zeitreihen, Session-Notiz, Pause bei weiterhin laufenden Live-Abfragen, Fortsetzung und Datenbankfortschritt nach Desktop-Ende. Tray-Registrierung, passives Rich-Tooltip-Fenster, kompakte Übersicht und Ausblenden programmatisch geprüft. |
| Live-Collector x64 | Wiederanlauf nach einem Prozessabbruch, manuelle Grenze, kontrollierter Stopp, 23 Messungen und drei Sessions. Schema 4 und `integrity_check = ok`. |
| Sicherheits-Audit | Keine Advisories für die direkten oder transitiven Abhängigkeiten der 14 Projekte gemeldet. |
| PowerShell | Skripte wurden geparst. Entwicklungs- und Live-Prüfungen liefen in isolierten Datenverzeichnissen. |

Lokale Nachweise liegen unter `artifacts/TestResults/` und den isolierten Testverzeichnissen `artifacts/desktop-tests/verify-ui-f40fa4d345/` (x64), `artifacts/desktop-tests/verify-ui-7db59955c9/` (x86) sowie `artifacts/collector-tests/verify-7e380de0d246/` (x64).

## Sichtprüfung

[Dashboard mit echten Hardwaredaten](screenshots/part-02-dashboard.jpg)

Das native WinUI-Fenster wurde auf dem x64-Prüfgerät über Windows-UI-Automation und eine Fensteraufnahme mit 1069 × 615 Pixeln geprüft. Sichtbar waren 86 % Ladezustand, 68,87 Wh verbleibende Energie und 80,08 Wh maximale Ladekapazität. Die Prüfung deckte den Aufbau der Navigation, die Hierarchie von Titel und Status, den grünen Ladeindikator, die ausgerichteten Kapazitätswerte und die beschriftete Zeitachse ab. Der Verlauf ließ sich über die Navigation öffnen und per Tastatur auf die letzten 15 Minuten umstellen. Die Optionen wurden danach eingeklappt, damit bei derselben Fensterhöhe mehr vom Diagramm sichtbar bleibt. Der Screenshot dokumentiert die Live-Ansicht vor dieser abschließenden Layoutanpassung. Die anschließende interaktive Prüfung wurde per Escape beendet.

## Verbleibende Systemabnahme

- Native ARM64-Ausführung und Windows 10 22H2. Die SkiaSharp- und HarfBuzzSharp-DLLs liegen für alle drei Release-Ziele vor.
- Mehrere physische Akkus, ein physischer Rechner ohne Akku, Touch und mehrere Monitore mit gemischter Skalierung. Die automatisierten Tests decken mehrere getrennte Akku-IDs und nicht verfügbare Messwerte ab.
- Echter Explorer-Neustart, Maus-Hover im Tray-Überlauf und SCM-Dienstneustart. Die Native-Window-Prüfung deckt Registrierung und Aufruf der Fenster ab. Der lokale Collector-Wiederanlauf wurde mit dem Konsolenprozess geprüft.
- Die Firmware des Prüfgeräts meldete Temperatur und Zyklenzahl als unbekannt. Die Oberfläche stellt sie entsprechend dar.
- Tooltip-Gruppen stammen aus dem Feldtyp. Profilwahl, Reihenfolge, Sichtbarkeit und Gruppenüberschriften sind konfigurierbar. Individuelle Gruppenzuordnung bleibt offen.
- System- und Anwendungsüberwachung, erweiterte Energieanalyse, Widget, Overlay sowie Benchmarks gehören zu den folgenden Teilen.

[Roadmap](../ROADMAP.md) · [Build-Status](../BUILD_STATUS.md) · [Bekannte Einschränkungen](../KNOWN_ISSUES.md)

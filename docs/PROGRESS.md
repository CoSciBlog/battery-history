# Projektfortschritt

## 07.12.2026 – Teil 5, Abschlussreview

Schema 10 schützt bestehende Daten bei der Migration, zählt Messwerte transaktional und nutzt SQLite für ausstehende Benchmark-Auswertungen. Die lokale Alpha 0.1.0-alpha.1 enthält drei ZIP-Dateien und drei Installer mit SHA-256-Prüfsummen. Release, Datenschutz, Benutzeranleitung und Hardwaretestplan sind dokumentiert. [Teil-5-Bericht](reports/PART_05_REPORT.md)

## 07.12.2026 – Teil 4, Etappen 11 bis 13

Widget, Benachrichtigungen, Gaming-Overlay und Benchmarks verwenden den Collector-Datenstrom. Die optionale PresentMon-Integration nutzt eine eigenständige ETW-Sitzung. Die lokale API, der XML-Berichtimport, SQLite-Sicherungen und der portable Benutzerbetrieb sind verfügbar. Diagnostik und Plattformabnahme stehen im [Teil-4-Bericht](reports/PART_04_REPORT.md).

## 07.12.2026 – Teil 3, Etappe 8

Modulare Windows-Provider, Hardwarezeitreihen, Gerätezustandsänderungen und der interaktive Gerätekanal sind integriert. Der x64-Live-Test und 42 Tests waren erfolgreich.

Etappe 9 ergänzt den User Session Agent, die freiwillige Erfassung eigener Prozesse, Gruppen, Kategorien und lokalen Verlauf mit Löschfunktion. Der x64-Live-Test und 44 Tests waren erfolgreich.

Etappe 10 ergänzt gerätebezogene Energieanalyse, Zeitraumstatistiken, Prognoseintervalle, Session-Vergleiche und gestaffelte Datenverdichtung. Die Tests bestätigen die Erhaltung der Rohdaten bei einer fehlgeschlagenen Verdichtung und das Verwerfen alter Prozessmeldungen nach einem Datenschutzwechsel. [Teil-3-Bericht](reports/PART_03_REPORT.md)

## 07.12.2026 – Teil 2, WinUI und Infobereich

Die WinUI-App zeigt echte Collector-Messwerte, historische Zeitreihen, Sessions und Akkugesundheit. Die neuen Ansichten sprechen über die lokale Pipe mit dem Collector. SQLite-Schema 4 speichert Session-Notizen und Tags. Der Tray bietet eine kompakte Übersicht, ein anpassbares Symbol und einen Rich Tooltip. Aufzeichnung und Oberfläche lassen sich getrennt steuern. [Teil-2-Bericht](reports/PART_02_REPORT.md)

## 07.12.2026 – Teil 1, technischer Kern

Der Collector verarbeitet reale Windows-Akkuwerte, speichert Messungen und Sessions in SQLite und stellt sie über eine lokale Named Pipe bereit. Das Diagnoseprogramm unterstützt direkte Hardwareabfragen, WMI, Demo-Daten, IPC und Datenbankwartung. [Teil-1-Bericht](reports/PART_01_REPORT.md)

Etappen 2 bis 5 sind umgesetzt. Live-Läufe unter x64 und x86 haben Aufzeichnung, Zugriff über IPC und Wiederanlauf nach einem Prozessabbruch bestätigt. Die verbleibende Systemabnahme ist im Bericht aufgeführt.

## 07.12.2026 – Einrichtung und Projektgrundlage

Der Checkout enthielt zu Beginn nur die README aus dem Initial-Commit. Die neue Solution umfasst neun Quellprojekte und fünf Testprojekte. WinUI-Startfenster, Worker-Host, Diagnose und SQLite-Migration wurden umgesetzt. Die Paketversionen, Speicher- und Logregeln, Entwicklungsskripte und Windows-CI sind Teil der Projektdateien.

.NET SDK 10.0.404 und Visual Studio Community 2026 wurden nach Freigabe dauerhaft installiert. Die CLI-Builds und die Tests auf x64 und x86 sind erfolgreich. Der [Build-Status](BUILD_STATUS.md) hält auch die geprüften WinUI-Starts und die Grenzen der ARM64-Ausführung fest.

Der eingefügte Setup-Auftrag endet mit Etappen 0 und 1. Etappe 2 ist in der [Roadmap](ROADMAP.md) vorbereitet.

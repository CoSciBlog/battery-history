# Projektfortschritt

## 31.12.2026 – Eingangsleistung in der Übersicht

Die Übersicht zeigt die gemeldete Eingangsleistung getrennt von der Akkuleistung. Bei neuer Akkuaufnahme im Netzbetrieb prüft die sichtbare Übersicht frühestens nach fünf Sekunden erneut, bei fehlendem Messwert nach einer Minute. Das Windows-Modul prüft den [Windows-Leistungsmesser](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/powermeterprov/win32-powermeter) auf einen Eingangsmesser mit Systemzuordnung und alternativ die Treiberkanäle der [Energy Meter Interface](https://learn.microsoft.com/en-us/windows-hardware/drivers/powermeter/energy-meter-interface). Die CPU-Anzeige verwendet denselben EMI-Leser mit eigener Kanalauswahl.

## 31.12.2026 – Akkuänderung während der Ausschaltzeit

Nach erkanntem Herunterfahren vergleicht der Collector beim nächsten Start die letzten und ersten Werte derselben Akkus. Sessions, Zeitbalken und Session-CSV zeigen die Nettoänderung in Prozentpunkten und bei bekannten Kapazitäten in Wh. Die Statistik berücksichtigt die Energiedifferenz einmal für vollständig ausgewählte Sessions. Messlücke und fehlende Leistungswerte bleiben erhalten. SQLite-Migration 11 ergänzt ältere Ausschaltzeiten aus passenden Rohmessungen. [Benutzeranleitung](USER_GUIDE.md#automatische-sessions)

## 17.12.2026 – Updateprüfung in den Einstellungen

Die manuelle Prüfung vergleicht die installierte Version mit den veröffentlichten GitHub-Releases und verlinkt bei Bedarf die zugehörige Release-Seite. Alpha-Installationen berücksichtigen Vorabversionen. [Benutzeranleitung](USER_GUIDE.md#nach-updates-suchen)

## 16.12.2026 – Seitenlayout bei eingeklappter Navigation

Überschrift, Karten und Diagramme beginnen am selben Seitenrand. Beim Einklappen der Seitenleiste füllt der Inhalt den frei gewordenen Platz. Im schmalen Fenster stehen die Akkuwerte unter dem Ladestand, bei ausreichend Platz daneben.

## 16.12.2026 – Akkustand im Infobereich

Das Symbol prüft den von Windows gemeldeten Akkustand alle zwei Sekunden, auch bei ausgeblendetem oder minimiertem Hauptfenster. Falls Windows keinen Prozentwert liefert, verwendet es den Collector-Wert. Fehlgeschlagene Symbolaktualisierungen werden erneut versucht. [Windows-Systemenergiestatus](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getsystempowerstatus)

## 16.12.2026 – Akkuleistung und aktuelle Sitzung in der Übersicht

Die separate Seite Live-Monitor entfällt. Die Übersicht enthält ein Live-Diagramm für bis zu fünf Minuten Akkuleistung sowie Karten zu Energie, Leistung und der laufenden Sitzung. Die Sitzungsdetails einschließlich CSV-Export sind weiterhin über die Seitenleiste erreichbar. Hardware- und Einzelakkudaten stehen unter Akkus.

## 16.12.2026 – Laufzeitprognose im Verlauf

Bei Akkustand und geschätzter Restlaufzeit reicht die Zeitachse im Akkubetrieb bis zum voraussichtlichen Ende. Eine eigene Linie im schattierten Bereich zählt die geschätzte Restlaufzeit ab der letzten Messung bis auf null herunter. Der Verlauf zeigt Dauer und lokalen Endzeitpunkt für alle Akkus oder den gewählten Einzelakku. Die Schätzung verwendet den aktuellen Entladeverbrauch beziehungsweise die verfügbare Windows- oder Treiberschätzung. Vergangene und benutzerdefinierte Zeiträume behalten ihre Zeitgrenzen.

## 10.12.2026 – Übersicht und direkte Navigation

Das Übersichtsdiagramm beginnt beim ersten verfügbaren Messwert innerhalb der letzten zwölf Stunden. Live-Monitor und aktuelle Sitzung haben eigene Einträge in der Seitenleiste. Die aktuelle Sitzung zeigt ihre Details und aktualisiert den Akkuverlauf während der Aufzeichnung.

## 10.12.2026 – Gemeinsame Zeitachse für Sessions

Ein Zeitbalken oberhalb der Session-Liste zeigt bis zu zwölf Stunden mit farbigen Betriebsphasen. Die Achse beginnt am ersten verfügbaren Eintrag im Zeitfenster und lässt Lücken zwischen Sessions sichtbar. Die Liste enthält Zeitpunkt, Dauer und Akkuwerte mit eigener Filterung und Blätterfunktion.

## 10.12.2026 – Versionsanzeige in der Seitenleiste

Die geöffnete Seitenleiste zeigt die vollständige Version unter dem App-Namen. Seitenleiste und Info-Seite beziehen die Version aus denselben Assembly-Metadaten.

## 09.12.2026 – Energiesparpläne und CPU-Werte im Infobereich

Das Kontextmenü liest die Windows-Energiesparpläne beim Öffnen, markiert den aktiven Plan und aktiviert den gewählten Plan über Windows. Das Tray-Popup zeigt Hersteller-TDP, gemessene CPU-Package-Leistung und die Temperatur der EC-Zone. Live-Sensoren werden nur bei geöffnetem Popup abgefragt. Für weitere CPU-Modelle lässt sich die Hersteller-TDP in den Tray-Einstellungen eingeben.

## 09.12.2026 – Zeitbalken für Sessions

Die Sessions-Liste zeigt Beginn und Ende mit horizontalen Balken auf einer gemeinsamen Zeitachse. Der Balken einer laufenden Session wächst mit der zuletzt aufgezeichneten Dauer. Datum und Uhrzeit stehen zusätzlich in der Zeile.

## 09.12.2026 – Laden und Netzbetrieb im Verlauf

Übersicht und Verlauf unterscheiden Ladephasen und Netzbetrieb ohne Laden. Aus vorhandener Kapazität und Ladeleistung lässt sich die geschätzte Restladezeit ergänzen. Einzelne aufgezeichnete Messpunkte bleiben auch nach einer Unterbrechung sichtbar.

## 09.12.2026 – Restlaufzeit und Farblegende

Übersicht und Verlauf zeigen die geschätzte Restlaufzeit neben dem Akkustand auf einer eigenen Achse. Der Verlauf bietet sie auch als einzelne Messgröße an. Die Legende erklärt die Messreihen, Phasen und Ereignisse. Verfügbare Rohmesswerte und künftig verdichtete Zeiträume liefern Schätzwerte ohne neue SQLite-Migration.

## 09.12.2026 – Laufzeiten in der Übersicht

Die Akkukarte zeigt die Windows-Systemlaufzeit und die Dauer der aktuellen Aufzeichnungssession getrennt in Stunden und Minuten. Beide Angaben nutzen die vorhandenen Collector-Daten.

## 09.12.2026 – 12-Stunden-Verlauf in der Übersicht

Unter dem aktuellen Akkustand zeigt ein kompaktes Diagramm die aufgezeichneten Ladestände der letzten 12 Stunden. Die sichtbare Übersicht aktualisiert den Verlauf etwa einmal pro Minute.

## 09.12.2026 – Zoom im Verlaufsdiagramm

Strg + Mausrad zoomt um den Mauszeiger und bleibt innerhalb des gewählten Zeitraums. Das Hineinzoomen funktioniert auch bei einem einzelnen Messpunkt. Mit dem Mausrad allein scrollt die Seite.

## 09.12.2026 – Versionierte Paketnamen

Die Paketskripte übernehmen die vollständige Projektversion aus `Directory.Build.props` in die Dateinamen von Installer, portablem ZIP und Prüfsummendatei. [Paketbuild](RELEASE_REPORT.md#building-the-packages)

## 09.12.2026 – Sessions nach Betriebsphasen

Seit `0.1.0-alpha.6` bietet die Session-Ansicht eine chronologische Liste mit Zeitraum- und Betriebsartfilter. Die Detailansicht enthält Zeitpunkte, Akkudaten und CSV-Export. Die Aufzeichnung nutzt stabile Ladephasen, Stromquellen und Windows-Energiezustände als Grenzen. Bei erfasstem Herunterfahren wird die Ausschaltzeit beim nächsten Start ergänzt. [Benutzeranleitung](USER_GUIDE.md#automatische-sessions) · [GitHub-Release](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.6)

## 09.12.2026 – CSV-Export für den Akkuverlauf

Seit `0.1.0-alpha.5` stehen im Verlauf der Gesamtexport und der Export des gewählten Zeitraums zur Verfügung. Jede Session hat einen eigenen Export. Die CSV enthält gemessene Einzelwerte und die Statistiken verdichteter Zeitintervalle für Gesamt- und Einzelakkus. Der Collector liefert einen konsistenten, lesenden SQLite-Stand über eine lokale Export-Pipe. [Benutzeranleitung](USER_GUIDE.md#akkuverlauf-als-csv-exportieren) · [GitHub-Release](https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.5)

## 09.12.2026 – 0.1.0-alpha.4 und leere Messansicht

Die installierte Dienstversion `0.1.0-alpha.3` zeigte `0.1.0` an. Bei laufendem Windows-Dienst verweigerte Windows das Öffnen der Named Pipe durch den installierten Desktop. Damit konnte die Oberfläche keine Messwerte abrufen. Ob der alte Dienst in dieser Situation weiter in seine Datenbank schrieb, wurde nicht geprüft. `0.1.0-alpha.4` startet die Aufzeichnung im Prozess der installierten Benutzer-App und zeigt in der Info-Ansicht auch den Alpha-Zusatz. Der manuelle Wechsel mit vorhandenen Verlaufsdaten ist dokumentiert. [Benutzeranleitung](USER_GUIDE.md#von-der-dienstversion-wechseln)

## 09.12.2026 – Navigation und Übersicht vereinfacht

Die Seitenleiste enthält Übersicht, Verlauf, Sessions, Akkus und Einstellungen. Detailansichten sind thematisch zugeordnet. Die Übersicht zeigt Akkustand, Leistung, Restzeit und Sessionbeginn. Das Tray-Menü bietet vier Aktionen. Selten genutzte Optionen stehen in den erweiterten Einstellungen. [Benutzeranleitung](USER_GUIDE.md)

## 09.12.2026 – Hinweis im Infobereich vereinfacht

Beim Überfahren des Symbols zeigt Battery History Akkustand, Entladerate in Watt, Restlaufzeit und Sessionbeginn. Die vier Werte stammen aus der aktuellen Übersicht. Tooltip-Profile, Feldauswahl, Gruppen und Mini-Diagramme entfallen.

## 09.12.2026 – Desktop-Widget entfernt

Einstellungen, Tray-Eintrag, Fenster, Platzierungslogik und zusätzliche Messabfragen für das Desktop-Widget wurden entfernt. Die Desktop-App verarbeitet Windows-Benachrichtigungen über den Infobereich. Bisherige Widget- und Overlay-Einstellungen werden beim Laden ignoriert.

## 09.12.2026 – Spielfunktionen entfernt

Benchmark-Ansicht, Gaming-Overlay, globaler Overlay-Hotkey und FPS-Erfassung wurden aus Desktop, Collector und lokaler API entfernt. Die Pipe verwendet Protokollversion 3. Frühere Benchmarkläufe und Framezeiten bleiben in SQLite und lassen sich offline über `benchmarks` löschen. [Datenschutz](PRIVACY.md)

## 09.12.2026 – Anwendungsüberwachung entfernt

Die Ansicht **Anwendungen**, die Prozessmessung und alle Ausgaben der Anwendungsaktivität entfallen. Collector und Clients verwenden Protokollversion 2. Bisherige Daten verbleiben in SQLite und lassen sich über den Wartungsbereich `applications` löschen. [Datenschutz](PRIVACY.md)

## 09.12.2026 – Autostart im Benutzerkonto

Das Setup installiert Battery History im Benutzerprofil und aktiviert standardmäßig den Start bei der Anmeldung. Die Tray-App hostet die Aufzeichnung im selben Prozess. Ausblenden lässt sie weiterlaufen, und ein erneuter Start öffnet das bestehende Fenster. Der Wechsel von alten Dienstinstallationen und die Übernahme der SQLite-Sicherung sind dokumentiert. [Benutzeranleitung](USER_GUIDE.md) · [Architekturentscheidung](decisions/0011-user-background.md)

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

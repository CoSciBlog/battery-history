# Build-Status

## 31.12.2026 – 0.1.0-alpha.15

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug- und Release-Build ohne Warnungen und Fehler. Je 88 Tests mit Coverage bestanden. Testdaten prüfen Eingangs- und Ausgangsmesser, Einheiten, unbekannte Werte sowie die Auswahl der EMI-Kanäle. |
| Laufzeit x64 | WinUI-Test unter Windows 11 mit Übersicht, Hardwareabfrage und Infobereich in Debug und Release bestanden. CSV-Export im Release geprüft. Die App aus dem Setup bestand Hintergrundstart, erneute Aktivierung und Versionsprüfung. |
| Hardware x64 | XMG EVO (E25) im Netzbetrieb mit 100 % Akkustand. Die direkte .NET-Abfrage lieferte CPU-Package-Leistung und keinen bestätigten Eingangsmesswert. Der Windows-Leistungsmesser meldete 0 ohne Messart und Einheit. Ein Vergleich bei aktivem Laden mit einem geeigneten Eingangssensor und USB-C-Messgerät steht aus. |
| Laufzeit x86 | Die App aus dem Setup bestand unter Windows 11 x64 in der 32-Bit-Kompatibilitätsschicht Hintergrundstart, erneute Aktivierung, Infobereich und Versionsprüfung. |
| Pakete x64, x86 und ARM64 | Setup-Version, PE-Zielarchitektur, Quellrevision `0bdb570` und SHA-256 aller drei unsignierten Installer geprüft. Die gemeinsame Datei enthält drei Prüfsummen. |
| Weitere Abnahme | Native ARM64- und Windows-10-Laufzeittests sowie der vollständige Installationszyklus stehen aus. |

## 31.12.2026 – 0.1.0-alpha.14

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug- und Release-Build ohne Warnungen und Fehler. Je 80 Tests mit Coverage bestanden. 541 übereinstimmende deutsche und englische Sprachschlüssel. |
| Aufzeichnung und SQLite | Simulierte Systemstarts prüfen Laden, Entladen, unveränderte Kapazität, fehlende Werte, relative Einheiten, Akkuwechsel und mehrere Akkus. Schema 11 ergänzt passende Altdaten mit und ohne getrennte Startphase. Datenbankintegrität und Session-CSV geprüft. |
| Laufzeit x64 | WinUI-Test unter Windows 11 inklusive Sitzungszeile, Tooltip, Energieanalyse, Infobereich und CSV-Export in Debug und Release bestanden. Die App aus dem Setup bestand zusätzlich Hintergrundstart, erneute Aktivierung und Versionsprüfung. |
| Hardware x64 | Der isolierte Collector erfasste einen physischen Akku und zeichnete nach dem Schließen des Desktops weiter auf. Ein vollständiges Herunterfahren und erneutes Einschalten mit realem Akku steht aus. |
| Laufzeit x86 | Die App aus dem Setup bestand unter Windows 11 x64 in der 32-Bit-Kompatibilitätsschicht Hintergrundstart, erneute Aktivierung, Infobereich und Versionsprüfung. |
| Pakete x64, x86 und ARM64 | Version, PE-Zielarchitektur, Quellrevision `e45ac98` und SHA-256 aller drei unsignierten Setups geprüft. Die gemeinsame Prüfsummendatei enthält die drei Setup-Dateinamen. |
| Weitere Abnahme | Native ARM64- und Windows-10-Laufzeittests sowie der vollständige Installationszyklus stehen aus. |

## 17.12.2026 – 0.1.0-alpha.13

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Release-Build mit 0 Warnungen und 0 Fehlern. Alle 71 Tests mit Coverage bestanden. |
| Updateprüfung | Der anonyme Abruf der GitHub-API fand für Alpha 11 die neuere Alpha 12 und meldete für Alpha 12 keine neuere Version. Automatisierte Tests prüfen Versionsreihenfolge, Vorabversionen, Entwürfe und HTTP-Fehler. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 inklusive Update-Schaltfläche, Infobereich und CSV-Export bestanden. Der Setup-Payload bestand den Start im Hintergrund und die erneute Aktivierung. |
| Laufzeit x86 | Der Setup-Payload bestand unter Windows 11 x64 in der 32-Bit-Kompatibilitätsschicht. Geprüft wurden Version, Hintergrundstart, erneute Aktivierung und WinUI-Navigation. |
| Hardware x64 | Der isolierte Collector erfasste einen physischen Akku und zeichnete nach dem Schließen des Desktops weiter auf. |
| Pakete x64, x86 und ARM64 | Setup-Version, SHA-256, PE-Zielarchitektur und Quellrevision aller drei unsignierten Installer geprüft. Die gemeinsame SHA-256-Datei enthält genau die drei Installer. |
| Weitere Abnahme | Native ARM64- und Windows-10-Laufzeittests sowie der vollständige Installationszyklus stehen aus. |

## 16.12.2026 – 0.1.0-alpha.12

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Release-Build mit 0 Warnungen und 0 Fehlern. Alle 64 Tests mit Coverage bestanden. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 inklusive Infobereich, Seitenleisten-Layout und CSV-Export bestanden. Der Setup-Payload bestand zusätzlich den Start im Hintergrund und die erneute Aktivierung. |
| Hardware x64 | Der isolierte Collector erfasste einen physischen Akku und zeichnete nach dem Schließen des Desktops weiter auf. |
| Laufzeit x86 | Der Setup-Payload bestand unter Windows 11 x64 in der 32-Bit-Kompatibilitätsschicht. Geprüft wurden Version, Hintergrundstart, erneute Aktivierung, Infobereich und WinUI-Navigation. |
| Pakete x64, x86 und ARM64 | Drei unsignierte Installer erstellt. Setup-Version, SHA-256, PE-Zielarchitektur und Quellrevision der Payloads geprüft. Die gemeinsame SHA-256-Datei enthält genau die drei Installer. |
| Weitere Abnahme | Native ARM64- und Windows-10-Laufzeittests sowie der vollständige Installationszyklus stehen aus. |

## 16.12.2026 – Seitenlayout bei eingeklappter Navigation

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 64 Tests mit Coverage bestanden. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 inklusive Infobereich und CSV-Export bestanden. Der Test reproduzierte den horizontalen Versatz vor der Korrektur. Danach prüfte er die Ausrichtung von Übersicht und Verlauf, die zusätzliche Breite beim Einklappen und die gestapelten Akkuwerte im schmalen Fenster. |
| Hardware x64 | Der isolierte Collector erfasste einen physischen Akku und zeichnete nach dem Schließen des Desktops weiter auf. Die Layoutprüfung lief mit der Skalierung des Testbildschirms. |
| x86 und ARM64 | Build und Laufzeit für diese Änderung offen. |

## 16.12.2026 – Aktualisierung des Akkusymbols im Infobereich

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 64 Tests mit Coverage bestanden. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 bestanden. Ein simulierter Windows-Prozentwechsel wurde bei ausgeblendetem Hauptfenster von der Taskleiste angenommen. Beide Modi des Infobereich-Popups wurden geprüft. |
| Hardware x64 | Der isolierte Collector erfasste einen physischen Akku über WindowsBattery und zeichnete nach dem Schließen des Desktops weiter auf. Der Prozentwechsel im Symbol wurde mit einem Testwert ausgelöst. |
| x86 und ARM64 | Build, Laufzeit und Hardware für diese Änderung offen. |

## 16.12.2026 – Akkuleistung und aktuelle Sitzung in der Übersicht

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 64 Tests mit Coverage bestanden. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 inklusive CSV-Export bestanden. Geprüft wurden die Navigation, die neuen Karten, das Fünf-Minuten-Fenster, Vorzeichen und Messlücken im Leistungsdiagramm sowie dessen Leerzustand bei Verbindungsverlust. |
| Hardware x64 | Der isolierte Collector erfasste einen physischen Akku über WindowsBattery und zeichnete nach dem Schließen des Desktops weiter auf. |
| x86 und ARM64 | Build, Laufzeit und Hardware für diese Änderung offen. |

## 16.12.2026 – Laufzeitprognose im Verlauf

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 64 Tests mit Coverage bestanden. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 inklusive CSV-Export bestanden. Testdaten prüfen die Prognose auf beiden Stundenachsen, den Endpunkt bei null Stunden, den Zoom beim Aktualisieren und den historischen Bereich nach Wegfall der Prognose. |
| Hardware x64 | Der separate Collector im Smoke-Test erfasste einen physischen Akku über WindowsBattery und zeichnete nach dem Schließen des Desktops weiter auf. Ein vollständiger Entladeversuch zur Prüfung der Prognosegenauigkeit steht aus. |
| x86 und ARM64 | Build, Laufzeit und Hardware für diese Änderung offen. |

## 10.12.2026 – 0.1.0-alpha.11

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 64 Tests mit Coverage bestanden. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 mit einem physischen Akku, Tray und CSV-Export bestanden. Geprüft wurden der verkürzte Diagrammzeitraum, erhaltene Messlücken, beide neuen Navigationseinträge und die aktuelle Sitzung. |
| Weitere Abnahme | Native ARM64- und Windows-10-Laufzeittests sowie der vollständige Installationszyklus stehen aus. |

## 10.12.2026 – 12-Stunden-Zeitachse für Sessions

Der x64-Debug-Build lief ohne Warnungen und Fehler. Alle 64 Tests mit Coverage und der WinUI-Smoke-Test unter Windows 11 mit einem physischen Akku waren erfolgreich. Der Smoke-Test prüfte das kürzere Zeitfenster, ausgesparte Lücken, die Zwölf-Stunden-Grenze, die Aktualisierung einer laufenden Session und die getrennte Liste. Die Zeitachse und der Aufruf der Session-Details wurden mit farbigen Testdaten im WinUI-Fenster geprüft.

## 10.12.2026 – Release-Pakete als Installer

Der neue Release-Ablauf erzeugte im isolierten x64-Test genau eine versionierte Setup-EXE und die zugehörige SHA-256-Datei. Geprüft wurden PE-Zielarchitektur des Installationsinhalts, Setup-Version, Signaturstatus und Prüfsumme. Der x64-Debug-Build lief ohne Warnungen und Fehler. Alle 64 Tests mit Coverage waren erfolgreich.

## 10.12.2026 – 0.1.0-alpha.10

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 64 Tests mit Coverage bestanden. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 mit physischem Akku, Infobereich und CSV-Export bestanden. Die Sichtprüfung bestätigte die vollständige Versionszeile in der geöffneten Sidebar und die Symbolleiste beim Einklappen. |
| Weitere Abnahme | Native ARM64- und Windows-10-Laufzeittests sowie der vollständige Installationszyklus stehen aus. |

## 09.12.2026 – 0.1.0-alpha.9

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 64 Tests mit Coverage bestanden, einschließlich EMI-Datenformat, Einheitenumrechnung und Zähler-Reset. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 mit einem physischen Akku, Tray-Popup und CSV-Export bestanden. |
| Hardware und Windows-API x64 | Der Ryzen AI 9 HX 470 meldete die hinterlegte Standard-TDP von 28 W. Windows lieferte Live-Package-Leistung und die EC-Temperatur. Windows listete fünf Energiesparpläne mit genau einem aktiven Plan und bestätigte dessen erneute Aktivierung. |
| Weitere Abnahme | Der Wechsel zwischen zwei verschiedenen Energiesparplänen, native ARM64- und Windows-10-Laufzeittests und der vollständige Installationszyklus stehen aus. |

## 09.12.2026 – Zeitbalken für Sessions

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 62 Tests mit Coverage bestanden. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 mit einem physischen Akku und CSV-Export bestanden. Geprüft wurden die Position und Länge der Zeitbalken, sehr kurze und laufende Sessions sowie der Klick auf einen Balken zum Öffnen der Details. |

## 09.12.2026 – Laden und Netzbetrieb im Verlauf

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 62 Tests mit Coverage bestanden. Geprüft wurden Restladezeit aus Rohdaten und verdichteten Werten, Phasengrenzen und Leerlauf am Netzteil. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 mit einem physischen Akku und CSV-Export bestanden. In Übersicht und Verlauf wurden die Restladezeit, die Legende für Laden und Netzbetrieb sowie ein isolierter Messpunkt bei 100 % mit Testdaten geprüft. |

## 09.12.2026 – 0.1.0-alpha.8

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 61 Tests mit Coverage bestanden. Die neue Messreihe wurde mit vorhandenen Rohdaten, Datenlücken und verdichteten Werten geprüft. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 mit einem physischen Akku bestanden. Rechte Stundenachse, gestrichelte Prognose und Farblegende in beiden Ansichten mit isolierten Testdaten gesichtet. Die Übersicht wurde auch mit dem Collector aus `0.1.0-alpha.7` geprüft. |
| Portable Laufzeit x64 und x86 | Beide Pakete liefen unter Windows 11 x64, x86 in der 32-Bit-Kompatibilitätsschicht. Geprüft wurden Version, Akkuaufzeichnung, Diagramme und CSV-Export. |
| Pakete x64, x86 und ARM64 | Drei Installer und drei portable ZIPs gebaut. Geprüft wurden SHA-256, PE-Zielarchitektur der portablen Programme und Version der Setup-Payloads. Die Installer sind unsigniert. |
| Weitere Abnahme | Native ARM64- und Windows-10-Laufzeittests sowie der vollständige Installationszyklus stehen aus. |

## 09.12.2026 – 0.1.0-alpha.7

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Release-Build mit 0 Warnungen und 0 Fehlern. Alle 60 Tests mit Coverage bestanden. |
| Laufzeit x64 und x86 | Beide portablen Pakete liefen unter Windows 11 x64, x86 in der 32-Bit-Kompatibilitätsschicht. Geprüft wurden Version, Akkuaufzeichnung, Übersicht und CSV-Export. |
| Pakete x64, x86 und ARM64 | Drei portable ZIPs und drei unsignierte Installer mit vollständiger Versionsnummer gebaut. Alle SHA-256-Prüfsummen, die PE-Zielarchitektur der ZIP-Dateien und die gemeldete Projektversion der Setup-Payloads wurden geprüft. |
| Weitere Abnahme | Native ARM64- und Windows-10-Laufzeittests sowie der vollständige Installationszyklus stehen aus. |

## 09.12.2026 – Laufzeiten in der Übersicht

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 60 Tests mit Coverage bestanden. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 bestanden. Geprüft wurden beide Laufzeiten in der Akkukarte sowie die Formatierung für fehlende Werte, Zeiten unter einer Minute und Laufzeiten über 24 Stunden. |

## 09.12.2026 – 12-Stunden-Verlauf in der Übersicht

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 60 Tests mit Coverage bestanden. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 mit einem physischen Akku bestanden. Geprüft wurden Leerzustand, Laden gespeicherter Akkustände und die Zeitachse über genau 12 Stunden. |

## 09.12.2026 – Zoom im Verlaufsdiagramm

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 60 Tests mit Coverage bestanden. |
| Laufzeit x64 | WinUI-Smoke-Test unter Windows 11 bestanden. Er prüft die Mausradlogik mit einem einzelnen Messpunkt, beide Zoomrichtungen und die Grenze des ausgewählten Zeitraums. Der Test ruft die Eingabelogik direkt auf. |

## 09.12.2026 – Versionierte Paketnamen

| Prüfung | Ergebnis |
| --- | --- |
| Build und Tests x64 | Umgebung und Restore geprüft. Debug-Build mit 0 Warnungen und 0 Fehlern. Alle 60 Tests mit Coverage bestanden. |
| Paketierung x64 | Installer, portables ZIP und Prüfsummendatei mit der vollständigen Version `0.1.0-alpha.6` im Namen erzeugt. Die Prüfsummeneinträge und die PE-Zielarchitektur des ZIP-Inhalts wurden geprüft. |
| Namensprüfung x86 und ARM64 | Die versionierten Namen und Prüfsummeneinträge wurden mit den vorhandenen Binärpaketen in einem isolierten Prüfverzeichnis geprüft. |

## 09.12.2026 – 0.1.0-alpha.6

| Prüfung | Ergebnis |
| --- | --- |
| Build x64 | Umgebung und Restore geprüft. Debug-Build erfolgreich, 0 Warnungen und 0 Fehler. |
| Automatisierte Tests | Alle 60 Tests mit Coverage bestanden. Geprüft wurden Änderungen der Stromquelle und Ladephase, Schlaf- und Ruhezustand, Aufwecken, Neustart und Ausschaltzeit. |
| Laufzeit x64 | Windows 11 mit einem physischen Akku. Sessions-Liste, Details, CSV-Export und Energieanalyse im WinUI-Test geprüft. Das portable ZIP und die App-Dateien des Setups bestanden den Laufzeittest mit Session-Ansicht und CSV-Export. |
| Laufzeit x86 | Das portable ZIP bestand den Laufzeittest unter Windows 11 x64 in der 32-Bit-Kompatibilitätsschicht. Die Prüfung deckte die Sessions-Ansicht, den CSV-Export und die Versionsanzeige ab. |
| Pakete x64, x86 und ARM64 | Drei portable ZIPs und drei unsignierte Setups mit .NET 10.0.15 gebaut. Alle SHA-256-Prüfsummen und die PE-Zielarchitektur der jeweiligen ZIP-Programme wurden geprüft. Die Programme in allen Setup-Payloads melden `0.1.0-alpha.6`. |
| Weitere Abnahme | Wechsel in den Ruhezustand und Herunterfahren wurden für die automatisierten Tests simuliert. Native ARM64- und Windows-10-Laufzeittests sowie der vollständige Installationszyklus stehen aus. |

## 09.12.2026 – 0.1.0-alpha.5

| Prüfung | Ergebnis |
| --- | --- |
| Build x64 | Umgebung und Restore geprüft. Debug-Build erfolgreich, 0 Warnungen und 0 Fehler. |
| Automatisierte Tests | Alle 58 Tests mit Coverage bestanden. Geprüft wurden Umfang, Zeitgrenzen, Session-Zuordnung und verdichtete Tagesintervalle. |
| Laufzeit x64 | Unter Windows 11 erzeugten die App-Dateien des Setups im isolierten Benutzerbetrieb sowie das portable ZIP gültige CSV-Dateien für alle drei Exportarten. Die Tests prüften auch leere Exporte, Infobereich und Versionsanzeige. Der Windows-Speicherdialog wurde geöffnet und zeigte den CSV-Dateityp. |
| Laufzeit x86 | Das portable ZIP bestand unter Windows 11 x64 in der 32-Bit-Kompatibilitätsschicht. Der Laufzeittest prüfte alle drei Exporte, die Versionsanzeige und das saubere Beenden. |
| Pakete x64, x86 und ARM64 | Drei portable ZIPs und drei unsignierte Setups mit .NET 10.0.15 gebaut. Alle SHA-256-Prüfsummen und die PE-Zielarchitektur der jeweiligen ZIP-Programme wurden geprüft. Die Programme in allen Setup-Payloads melden `0.1.0-alpha.5`. |
| Weitere Abnahme | Setup-Installation, Update und Deinstallation im vollständigen Ablauf sowie native ARM64- und Windows-10-Laufzeittests stehen aus. |

## 09.12.2026 – 0.1.0-alpha.4

| Prüfung | Ergebnis |
| --- | --- |
| Umgebung, Restore und Build x64 | Windows 11 x64, SDK 10.0.405. Restore und Debug-Build erfolgreich, 0 Warnungen und 0 Fehler. |
| Automatisierte Tests | Alle 57 Tests mit Coverage bestanden. |
| Hintergrundbetrieb x64 | Der gepackte Desktop im installierten Modus legte im isolierten Profil 14 echte Akkumessungen in SQLite ab. Hintergrundstart, fortlaufende Messung, Öffnen beim zweiten Start, Tray, Energieanalyse, Versionsanzeige und Freigabe der Schreibsperre geprüft. SQLite-Integritätsprüfung erfolgreich. |
| Portabler Betrieb x64 | Das fertige ZIP entpackt und getestet. Messung bei ausgeblendetem Fenster, Infobereich, Versionsanzeige, Verhalten beim zweiten Start und sauberes Beenden des Collectors bestätigt. |
| Pakete x64 | Portables ZIP und unsigniertes Setup lokal mit .NET-Runtime-Paketen 10.0.15 gebaut. Beide SHA-256-Prüfsummen verifiziert. |
| Weitere Abnahme | Setup-Installation, Datenübernahme aus der Dienstversion, Windows-Anmeldung, Windows 10, x86 und ARM64 stehen aus. Die vorhandene Dienstinstallation wurde für die Diagnose unverändert gelassen. |

## 09.12.2026 – Navigation und Übersicht vereinfacht

| Prüfung | Ergebnis |
| --- | --- |
| Build x64 | Debug-Build der Solution, 0 Warnungen und 0 Fehler. |
| Automatisierte Tests | Alle 57 Tests mit Coverage bestanden. |
| Laufzeit x64 | Fünf Hauptbereiche, Detailseiten und Rücksprung zum übergeordneten Bereich geprüft. Übersicht, Verlauf und Einstellungen mit echtem Akku in WinUI visuell geprüft. Hintergrundstart, erneutes Öffnen, Tray und Energieanalyse mit gepackter App bestanden. |
| Installer x64 | Unsigniertes Setup mit lokal verfügbaren .NET-Runtime-Paketen 10.0.15 gebaut und SHA-256 berechnet. |
| Weitere Abnahme | Setup-Installation, x86 und ARM64 stehen für diesen Stand aus. |

## 09.12.2026 – Kompakter Hinweis im Infobereich

| Prüfung | Ergebnis |
| --- | --- |
| Build x64 | Debug-Build der Solution, 0 Warnungen und 0 Fehler. |
| Automatisierte Tests | 57 x64-Tests mit Coverage bestanden. |
| Laufzeit x64 | Überfahren zeigt vier Zeilen. Die Klickansicht zeigt dieselben Werte und die Schaltfläche für die Übersicht. Echtakku und Aufzeichnung beim Ausblenden geprüft. Auch die gepackte App zeigte mit einer älteren Profilkonfiguration die vier Werte. |
| Installer x64 | Unsigniertes Setup mit lokal verfügbaren .NET-Runtime-Paketen 10.0.15 gebaut und SHA-256 berechnet. |
| Weitere Abnahme | Setup-Installation, x86 und ARM64 stehen für diesen Stand aus. |

## 09.12.2026 – Desktop-Widget entfernt

| Prüfung | Ergebnis |
| --- | --- |
| Build x64 | Debug-Build der Solution, 0 Warnungen und 0 Fehler. |
| Automatisierte Tests | 57 x64-Tests mit Coverage bestanden. |
| Laufzeit x64 | Tray, Windows-Benachrichtigung, Akku- und Hardwareerfassung und Geräteanalyse geprüft. Die gepackte App hat mit zuvor aktivierten Widget- und Overlay-Optionen im Hintergrund gestartet und das Hauptfenster beim zweiten Start geöffnet. |
| Installer x64 | Unsigniertes Setup mit lokal verfügbaren .NET-Runtime-Paketen 10.0.15 gebaut und SHA-256 berechnet. |
| Weitere Abnahme | Setup-Installation, x86 und ARM64 stehen für diesen Stand aus. |

## 09.12.2026 – Spielfunktionen entfernt

| Prüfung | Ergebnis |
| --- | --- |
| Build x64 | Debug-Build der Solution, 0 Warnungen und 0 Fehler. |
| Automatisierte Tests | 58 Tests mit Coverage bestanden. Der neue SQLite-Regressionstest prüft Erhalt und gezielte Offline-Löschung früherer Benchmarkläufe und Framezeiten. |
| Laufzeit x64 | WinUI mit Tray, echter Akku- und Hardwareerfassung, Geräteanalyse und Desktop-Widget geprüft. Die gepackte App hat mit älteren Overlay- und FPS-Einstellungen im Hintergrund gestartet und das Desktop-Widget angezeigt. |
| Lokale REST-API x64 | Die früheren Endpunkte für Anwendungen und Benchmarks liefern HTTP 404. Die übrigen Endpunkte und die Zugriffskontrollen wurden geprüft. |
| Installer x64 | Unsigniertes Setup mit lokal verfügbaren .NET-Runtime-Paketen 10.0.15 gebaut und SHA-256 berechnet. |
| Weitere Abnahme | Setup-Installation, x86 und ARM64 stehen für diesen Stand aus. |

## 09.12.2026 – Anwendungsüberwachung entfernt

| Prüfung | Ergebnis |
| --- | --- |
| Build x64 | Debug-Build der Solution, 0 Warnungen und 0 Fehler. |
| Automatisierte Tests | 62 x64-Tests mit Coverage bestanden. Der neue SQLite-Regressionstest prüft Erhalt und gezielte Offline-Löschung früherer Anwendungsdaten. |
| Laufzeit x64 | WinUI mit Tray, echter Akku- und Hardwareerfassung, Geräteanalyse und interaktivem Agent geprüft. Die gepackte App hat im Hintergrund gemessen und sich bei erneutem Start geöffnet. |
| Lokale REST-API x64 | Der frühere Anwendungsendpunkt liefert mit und ohne Freigabe von Benchmark-Metadaten HTTP 404. Die übrigen Endpunkte und die Zugriffskontrollen wurden geprüft. |
| Installer x64 | Unsigniertes Setup mit lokal verfügbaren .NET-Runtime-Paketen 10.0.15 gebaut und SHA-256 berechnet. |
| Weitere Abnahme | Setup-Installation, x86 und ARM64 stehen für diesen Stand aus. |

## 09.12.2026 – Autostart im Benutzerkonto

| Prüfung | Ergebnis |
| --- | --- |
| Umgebung | Windows 11 x64, SDK 10.0.405, Visual Studio mit WinUI-Komponenten erkannt. |
| Build x64 | Debug-Build der Solution mit der installierten Laufzeit, 0 Warnungen und 0 Fehler. Unsigniertes x64-Setup mit den lokal verfügbaren .NET-Runtime-Paketen 10.0.15 gebaut und per SHA-256 geprüft. |
| Automatisierte Tests | 62 x64-Tests mit Coverage bestanden. |
| NuGet-Audit | Keine bekannten Schwachstellen für direkte oder transitive Pakete in den 15 Projekten gemeldet. |
| Laufzeit x64 | Debug und self-contained Release-Payload im installierten Modus geprüft. Start im Tray, neue Messwerte bei verborgenem Fenster, erneute Aktivierung und Freigabe der SQLite-Schreibsperre beim Beenden bestätigt. |
| Weitere Abnahme | Setup-Installation, Wechsel von einer vorhandenen Dienstinstallation, Windows-An- und Abmeldung sowie die Builds und Laufzeitprüfung für x86 und ARM64 stehen für diesen Stand aus. |

## Frühere Builds

Stand 07.12.2026 auf Windows 11 Pro x64 mit SDK 10.0.404.

## Automatische Kontoerkennung im Installer

Am 08.12.2026 wurden die korrigierten Installer für x64, x86 und ARM64 lokal gebaut. Ein Inno-Setup-Test unter Windows 11 hat die automatisch ermittelte SID mit der SID des angemeldeten Kontos abgeglichen. Der Test hat keinen Dienst registriert. Die 62 x64-Release-Tests sind bestanden. Ein Systemtest der Kontoerkennung mit separatem Administratorkonto bei der Windows-Sicherheitsabfrage und die SCM-Abnahme stehen aus.

## Teil 5

| Prüfung | Ergebnis |
| --- | --- |
| Builds | Debug x64 und Release x64, x86 und ARM64 erfolgreich. 0 Compilerwarnungen und Fehler. |
| Automatisierte Tests | Je 62 bestanden in x64 Debug und Release mit Coverage sowie im x86-Runtime-Prozess. |
| SQLite | Schema 10, Sicherung vor Upgrade, verworfene Änderungen bei Fehlern, Wartungssperre, defektes Inputfile und 40 nachgelagerte Benchmarks geprüft. |
| Datenbanklast | Vier synthetische Bestände mit jeweils zwei Akkus und bis zu 210.240 Akkuaufnahmen geprüft. |
| Collector | x64 und x86 am echten Akku. Je drei Sessions, Integrität `ok`, Prozesswiederanlauf und kontrollierter Stopp. |
| Desktop und API | x64 mit echter WinUI, Hardware-, Anwendungs-, Analyse-, Widget-, Overlay-, Benchmark- und Importprüfung. API-Sicherheitsprüfung auf x64 und x86. Portable x64- und x86-Payloads erfolgreich gestartet. |
| Release | Drei ZIPs und drei unsignierte Setup-EXE-Dateien durch Inno Setup 7.1.1. SHA-256, native PE-Ziele der Payloads, Ressourcen, Inventar und Ausschluss lokaler Daten geprüft. SCM-Laufzeit und natives ARM64 offen. |
| Code und Werkzeuge | NuGet meldete in 15 Projekten keine Advisories. 690 gleiche Sprachschlüssel, 26 erfolgreich geparste PowerShell-Skripte, Bereinigungsvorschau und isolierte Offline-Löschung geprüft. |
| Optionaler FPS-Adapter | PresentMon 2.6.1 über den integrierten x64-Release-Adapter, 237 reale Framezeiten aus einer lokalen Animation. |
| Ressourcen | Sechs lokale Profile. Collector allein 0,231 % Gesamt-CPU und 82,6 MiB Working Set. Energiedifferenz offen. |

[Teil-5-Bericht](reports/PART_05_REPORT.md)

## Teil 4

| Prüfung | Ergebnis |
| --- | --- |
| Ausgangsstand Teil 3 | Debug x64 und 50 Tests mit Coverage bestanden. |
| Etappe 11 | Debug x64 und 53 Tests. Native Fenster- und Benachrichtigungsprüfung in x64 und x86 bestanden. |
| Etappe 12 | Debug x64 und 56 Tests. Benchmark-Ablauf in x64 und x86, integrierter PresentMon-Test mit 359 Framezeiten in x64 bestanden. |
| Etappe 13 | Windows-XML-Import, Duplikaterkennung, Sicherung und Wiederherstellungskopie mit Schema 9 geprüft. API-Sicherheit und Abfragegrenzen unter x64 und x86 geprüft. |
| Automatisierte Tests | Je 59 in x64 Debug mit Coverage, x64 Release und im 32-Bit-Runtime-Prozess bestanden. |
| Release-Builds | x64, x86 und ARM64 ohne Warnungen und Fehler. |
| Portable Ausführung | x64 und x86 ohne registrierten Dienst geprüft. Aufzeichnung beim Ausblenden, Verzeichnisse, paralleler Start und Stopp beim Beenden bestätigt. Nach Korrektur der WinUI-Schließreihenfolge liefen zwei x86-Paketprüfungen erfolgreich. |
| Portabler API-Lebenszyklus | x64-Desktop startete die API, die Schema 9 vom Collector derselben Paketwurzel meldete. Die API endete beim Schließen. |
| Native PE-Ziele | Desktop, Collector und LocalApi aller drei Pakete geprüft. Nativer Windows-ARM64-Laufzeittest offen. |
| NuGet und Ressourcen | Audit aller 15 Projekte ohne Advisories. 690 übereinstimmende RESW-Schlüssel und 17 syntaktisch gültige PowerShell-Skripte. |
| Live-Collector x64 | 24 Messungen, drei Sessions, kontrollierter Wiederanlauf und SQLite-Integrität mit Schema 9 geprüft. |

[Teil-4-Bericht](reports/PART_04_REPORT.md)

## Teil 3

| Prüfung | Ergebnis |
| --- | --- |
| Ausgangsstand Teil 2 | Debug x64 und 38 Tests mit Coverage bestanden. |
| Etappe 8 | Debug x64 ohne Warnungen und Fehler, 42 Tests sowie Live-Prüfung mit nativer Hardware und lokaler Pipe bestanden. |
| Etappe 9 | Debug x64 und 44 Tests bestanden. Prozessmessung, Vordergrund-Hook, authentifizierte Übermittlung und Löschen mit Abschalten im isolierten Live-Test geprüft. |
| Etappe 10 | Debug x64 ohne Warnungen und Fehler. 50 Tests mit Coverage, einschließlich SQLite-Rollback bei blockiertem Löschen, bestanden. |
| Release | x64, x86 und ARM64 ohne Warnungen und Fehler gebaut. Je 50 Tests unter x64 und x86 bestanden. Native ARM64-Ausführung offen. |
| Live x64 und x86 | Hardware, Prozessmessung und Löschung, Analyse-Endpunkte, eigenständiger User Session Agent und Tray geprüft. Der Collector lief nach Desktop-Ende weiter. |
| SQLite und Wiederanlauf | Schema 7. Der x64-Collector-Test lieferte 24 Messungen, drei Sessions und `integrity_check = ok`. |
| NuGet und Ressourcen | Audit ohne direkte oder transitive Advisories, 534 übereinstimmende RESW-Schlüssel und PowerShell-Syntaxprüfung bestanden. |

[Teil-3-Bericht](reports/PART_03_REPORT.md)

## Teil 2

| Prüfung | Ergebnis |
| --- | --- |
| Etappe 6 – WinUI und Zeitreihen | Debug-x64-Build und 38 Tests mit Coverage bestanden. Navigation, Deutsch/Englisch, Systemdesign, Hell und Dunkel im nativen Fenster geprüft. |
| Etappe 7 – Infobereich | x64- und x86-Smoketest mit Tray, passivem Popup, kompakter Übersicht und Ausblenden bestanden. Der Collector hat nach Desktop-Ende weiter aufgezeichnet. |
| Schema 4 | Migration, mehrere Akku-IDs, Buckets, Messlücken, Sessionsuche und Anmerkungen getestet. Live-Collector x64 mit 23 Messungen, drei Sessions und `integrity_check = ok`. |
| Release | x64, x86 und ARM64 ohne Warnungen und Fehler gebaut. Je 38 Tests unter x64 und x86 bestanden. ARM64-Laufzeitprüfung offen. |
| NuGet-Sicherheitsaudit | Keine Advisories für direkte und transitive Pakete gemeldet. |

[Teil-2-Bericht](reports/PART_02_REPORT.md)

## Teil 1

| Prüfung | Ergebnis |
| --- | --- |
| Etappe 2 – native Akkuerfassung | Ein echter Akku über die Windows-IOCTLs in x64- und x86-Prozessen erfasst. Der separat gewählte WMI-Fallback lieferte auf x64 dieselbe Kapazität. Mehrakku-, Wechsel- und Null-Akku-Szenarien liefen mit Testdaten. |
| Etappe 3 – SQLite | Migration von Version 1 auf 3, Rollback, Query, Backup und Restore geprüft. Die Live-Datenbanken bestanden die Integritätsprüfung. |
| Etappe 4 – Collector und IPC | Live-Prüfung in x64 und x86 bestanden. Je 24 Messungen, echte Pipe-Abfragen, kontrollierter Stopp nach Wiederanlauf. SCM-Registrierung und Kontenwechsel stehen zur Systemabnahme aus. |
| Etappe 5 – Sessions | Je drei Segmente im Live-Test. Manuelle Grenze, Prozessabbruch und kontrollierter Stopp nachgewiesen. Schlafzustände und Systemstartwechsel wurden per Testdaten ausgeführt. |
| Builds | Debug x64. Release x64, x86 und ARM64. Native PE-Zielarchitektur für Desktop, Collector und Diagnose bestätigt. |
| Automatisierte Tests | Je 36 bestanden in x64 Debug, x64 Release und x86 Release. |
| Desktop und Skripte | WinUI-Starttest in x64 und x86, aktuelle JSON-Diagnose, PowerShell-Parser und Deinstallations-Probelauf erfolgreich. |
| NuGet-Sicherheitsaudit | Für die 14 Projekte einschließlich transitiver Pakete keine Advisories gemeldet. |

Der vor dem Ruhezustand gestartete Live-Test lief in ein Timeout. Nach der Wiederaufnahme bestanden die x86- und x64-Läufe. Der Windows-Systemlog enthielt zu Hibernate passende Suspend-/Resume-Einträge. Das ist ein Abgleich der Ereignisquelle. Eine durchgängige Collector-Aufzeichnung über diesen physischen Zustandswechsel wurde getrennt offen gehalten. [Teil-1-Bericht](reports/PART_01_REPORT.md)

## Setup-Stand

| Prüfung | Ergebnis |
| --- | --- |
| Solution und Restore | 14 Projekte erkannt und wiederhergestellt |
| Debug x64 | Erfolg, 0 Warnungen, 0 Fehler |
| Visual Studio MSBuild 18.12.3 | Debug x64 erfolgreich. WinUI-C#-Vorlagen und Toolchain installiert. |
| Release x64 | Erfolg, 0 Warnungen, 0 Fehler |
| Release x86 | Erfolg, 0 Warnungen, 0 Fehler |
| Release ARM64 | Erfolg, 0 Warnungen, 0 Fehler. Cross-Build auf x64. |
| xUnit Debug und Release x64 | Je 14 bestanden, 0 fehlgeschlagen, 0 übersprungen |
| xUnit Release x86 | 14 bestanden im 32-Bit-Runtime-Prozess |
| WinUI x64 | Prozessstart, Navigation über alle Bereiche, Theme-Wechsel und Schließen erfolgreich |
| WinUI x86 | Starttest aus dem normalen Framework-abhängigen Release-Build auf x64 bestanden. |
| Sprachressourcen | Englischer und deutscher Eintrag im kompilierten PRI verifiziert |
| Collector x64 und x86 | Host gestartet und kontrolliert angehalten |
| Diagnose x64 und x86 | SetupAPI und GetSystemPowerStatus in beiden Prozessen erkannt |
| Native Release-Programmdateien | PE-Zielarchitektur von Desktop, Collector und Diagnose für x86, x64 und ARM64 bestätigt |
| NuGet-Sicherheitsaudit | Für die 14 Projekte einschließlich transitiver Pakete keine Advisories gemeldet |
| Bereinigung | `Clean.ps1 -WhatIf` erfolgreich, mit Build- und Testverzeichnissen als Zielen |
| GitHub Actions | Konfiguration im Repository vorhanden, gehosteter Lauf offen |

TRX und Cobertura liegen lokal in `artifacts/TestResults/`. Die Umgebungsdiagnose liegt in `artifacts/setup-diagnostics.json`. [Bekannte Einschränkungen](KNOWN_ISSUES.md)

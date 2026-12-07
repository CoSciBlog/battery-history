# Battery History benutzen

## Installieren und starten

Wähle das Paket für x64, x86 oder ARM64 passend zur Windows-Installation. Die Kompatibilitätstabelle nennt die tatsächlich geprüften Kombinationen. Die lokale Alpha enthält die benötigten .NET- und Windows-App-SDK-Dateien. Die EXE-Dateien von Battery History sind unsigniert. Prüfe Paketname und SHA-256 anhand des Release-Berichts. [Kompatibilität](COMPATIBILITY.md) · [Release](RELEASE_REPORT.md)

Starte Setup in der Windows-Sitzung, die Battery History verwenden soll. Das Programm wird systemweit installiert. Der Collector-Dienst gibt den Verlauf für das Konto dieser Sitzung frei. Setup ermittelt das Konto auch dann aus der Sitzung, wenn du für die Windows-Sicherheitsabfrage ein anderes Administratorkonto angibst. Bei einem Update übernimmt Setup die vorhandene Freigabe. Die Installation benötigt Administratorrechte, da sie den Windows-Dienst als LocalService anlegt. Öffne Battery History danach als normaler Benutzer über das Startmenü.

Falls die automatische Erkennung scheitert, fragt Setup nach der SID. Führe in diesem Fall `whoami /user` im vorgesehenen Konto aus und kopiere den Wert aus der Spalte SID. Für eine verwaltete Installation kann die Freigabe mit `/OPERATOR_SID=<SID>` vorgegeben werden. Die SCM-Laufzeitabnahme des Alpha-Installers ist ausstehend.

Für den portablen Betrieb entpacke das vollständige ZIP in einen beschreibbaren Ordner und starte `BatteryHistory.Desktop.exe`. Die portable App startet den Collector selbst. Beim Schließen in den Infobereich läuft die Messung weiter. Beim Beenden über das Tray-Menü endet sie. [Portabler Betrieb](PORTABLE.md)

## Messungen und Verlauf

![WinUI-Übersicht aus dem Laufzeittest von Teil 2](reports/screenshots/part-02-dashboard.jpg)

| Ansicht | Verwendung |
| --- | --- |
| Übersicht | Akkustand, aktuelle Leistung, laufende Session und Zustand des Collectors prüfen |
| Live-Monitor | Akkus, Spannungen, Kapazitäten und aktuelle Messwerte anzeigen |
| Verlauf und Ladehistorie | Zeitraum, Akku und Metrik einstellen. Messlücken als Unterbrechung lesen. |
| Sessions | Nach Art, Datum und Kennzahlen filtern. Eine Session öffnen und Notizen oder Tags ergänzen. |
| Akkus und Akkugesundheit | Voll- und Auslegungskapazität sowie gemeldete Zyklen ablesen. |
| Hardware | Abtastquellen und verfügbare CPU-, GPU-, RAM-, Datenträger-, Anzeige- und Netzwerkdaten prüfen. |
| Anwendungen | Unter Geräteeinstellungen bei Bedarf aktivieren und Kategorien oder Zeitbereiche wählen. |
| Statistiken, Vergleiche und Energieanalyse | Abdeckung, Prognoseintervalle und vergleichbare Zeiträume prüfen. |
| Ereignisse und Diagnose | Unterbrechungen, Quellenstatus und Collector-Zugriff prüfen. |

Werte hängen von Akku-Firmware, Geräten und Messqualitäten ab. Die Live-Ansichten verwenden Wh, W, V, A, °C, Prozent und Zeitangaben. Positive Akkuleistung ist Ladeleistung. Negative Akkuleistung ist Entladeleistung. Die Benchmark-Ansicht gibt Verbrauch aus dem Akku positiv an. Fehlende Werte erscheinen als unbekannt.

## Tray, Widget, Overlay und Benchmarks

Das Symbol im Infobereich öffnet die kompakte Ansicht oder das Hauptfenster. Im Tray-Kontextmenü stehen Pause, Fortsetzen, Widget, Gaming-Overlay und Beenden zur Verfügung. Passe Symbol, Schrift, Felder, Reihenfolge und Rich Tooltip unter Einstellungen an.

Widget und Overlay können beim Start erscheinen, auf einem Monitor positioniert und auf Klick-durch gestellt werden. Deaktiviere Klick-durch zum Ziehen oder ändere Position und Größe unter Einstellungen. Das externe Overlay benötigt einen kompatiblen Fenstermodus. Die FPS-Option hat eine eigene Einstellung für die offizielle PresentMon-Konsole und Ziel-EXE. Im Benchmark-Bereich kannst du einen Test benennen, pausieren, beenden und mit früheren Läufen vergleichen. Stelle TDP, FPS-Limit und Grafikeinstellungen als manuelle Angaben ein. [Messmethodik und Grenzen](reports/PART_04_REPORT.md)

Benachrichtigungen werden unter Einstellungen je Regel aktiviert. Schwellen und Sperrzeiten sind einstellbar. Windows berücksichtigt Fokus- und Ruhemodi.

## Import, API und Sicherungen

Erzeuge einen Akkubericht mit `powercfg /batteryreport /xml /output battery-report.xml`. Wähle die Datei unter **Einstellungen → Berichte und Sicherungen**. Die Vorschau zeigt normalisierte Einträge, die erst nach Bestätigung im separaten Archiv gespeichert werden. Über dieselbe Seite erstellst du eine SQLite-Sicherung oder stellst eine geprüfte Kopie aus dem Sicherungsordner her.

Unter **Einstellungen → Lokale REST-API** kannst du die API aktivieren, den Port wählen, ein Token erzeugen und es kopieren. Anwendungsdaten erfordern eine eigene Freigabe. Die API arbeitet auf dem eigenen Gerät. [Anfragen und Fehler](API.md)

## Speicherorte, Fehler und Deinstallation

Im portablen Paket befinden sich die Dateien in `data/`, `config/`, `logs/` und `backups/`. Bei der Installation speichert der Collector unter `%ProgramData%\BatteryHistory`, der Desktop unter `%LocalAppData%\BatteryHistory`. Der Deinstallationsassistent entfernt die Anwendung und den Dienst. Daten und Einstellungen bleiben erhalten.

Bei fehlenden Livewerten prüfe **Diagnose**, den Status des Collectors, die ausgewählte Aufzeichnungsart und bei installierter Ausführung die Operator-SID. Ein Portkonflikt erscheint in den API-Einstellungen. Wenn Widget und Overlay nicht reagieren, prüfe zuerst die Klick-durch-Einstellung und die Sichtbarkeit im Tray. Ein schreibgeschützter portabler Ordner muss an einen beschreibbaren Ort verschoben werden. Für Löschung und Weitergabe von Diagnosedaten gilt die Datenschutzanleitung. [Datenschutz](PRIVACY.md) · [Bekannte Einschränkungen](KNOWN_ISSUES.md)

# Battery History benutzen

## Installieren und starten

Wähle das Paket passend zur Windows-Installation. Der Build-Status nennt die tatsächlich geprüften Kombinationen. Die lokale Alpha enthält die benötigten .NET- und Windows-App-SDK-Dateien. Die EXE-Dateien von Battery History sind unsigniert. Die Prüfsummendatei (`SHA256SUMS-<Version>.txt`, bei früheren Releases `SHA256SUMS.txt`) steht neben den Paketen. [Kompatibilität](COMPATIBILITY.md) · [Build-Status](BUILD_STATUS.md)

Starte den Installer aus dem aktuellen Quellstand im Benutzerkonto, das den Akkuverlauf aufzeichnen soll. Die Installation benötigt reguläre Benutzerrechte. Beim nächsten Anmelden erscheint Battery History im Infobereich und beginnt mit der Erfassung. Du kannst den Autostart im Setup, in den Einstellungen oder über das Tray-Menü steuern.

Beim Schließen des Fensters läuft die Aufzeichnung standardmäßig im Infobereich weiter. Starte Battery History über das Startmenü erneut, um das bestehende Fenster zu öffnen. **Beenden** im Tray-Menü stoppt die Aufzeichnung bis zum nächsten App-Start. Bei der Windows-Abmeldung endet die Aufzeichnung ebenfalls.

### Von der Dienstversion wechseln

1. Erstelle in der alten Version unter **Einstellungen → Berichte und Sicherungen** eine SQLite-Sicherung des Verlaufs. Die Sicherung liegt unter `%ProgramData%\BatteryHistory\data\backups`. Wenn die alte Oberfläche den Collector nicht erreicht, kannst du die SQLite-Datei nach dem nächsten Schritt direkt kopieren. Für den Zugriff auf diesen Ordner können Administratorrechte nötig sein.
2. Deinstalliere die alte Version über **Installierte Apps**, damit Windows den alten Dienst entfernt. Die Daten dieser Version bleiben unter `%ProgramData%\BatteryHistory` erhalten.
3. Installiere die neue Version im gewünschten Benutzerkonto und lasse die App am Ende des Setups geschlossen. Erstelle bei Bedarf den Ordner `%LocalAppData%\BatteryHistory\data`. Wenn dort noch keine Datenbank liegt, kopiere die SQLite-Sicherung als `battery-history.sqlite` dorthin. Falls du keine Sicherung erstellen konntest, kopiere nach der Deinstallation die Datei `%ProgramData%\BatteryHistory\data\battery-history.sqlite` und die zugehörige Datei `battery-history.sqlite-wal`, sofern vorhanden. Starte anschließend Battery History.

## Portabler Betrieb älterer ZIP-Versionen

Für den portablen Betrieb entpacke das vollständige ZIP in einen beschreibbaren Ordner und starte `BatteryHistory.Desktop.exe`. Die portable App startet den Collector selbst. Beim Schließen in den Infobereich läuft die Messung weiter. Beim Beenden über das Tray-Menü endet sie. [Portabler Betrieb](PORTABLE.md)

## Messungen und Verlauf

![WinUI-Übersicht aus dem Laufzeittest von Teil 2](reports/screenshots/part-02-dashboard.jpg)

| Hauptbereich | Verwendung |
| --- | --- |
| Übersicht | Akkustandsverlauf von bis zu zwölf Stunden und ein Diagramm der letzten fünf Minuten Akkuleistung ansehen. **Energie und Leistung** zeigt Leistung, Restzeiten und Akkugesundheit. **Aktuelle Sitzung** zeigt Betriebsart, Beginn, Dauer, Startladestand und Energiewerte. Die Akkukarte zeigt auch die Windows-Systemlaufzeit. |
| Verlauf | Zeitreihen ansehen. Unter **Weitere Auswertungen** stehen Statistiken, Vergleiche, Energieanalyse und das Ereignisprotokoll. |
| Sessions | Betriebsphasen ansehen und nach Zeitraum oder Betriebsart filtern. Wähle **Laden**, um die Ladehistorie zu sehen. |
| Aktuelle Sitzung | Details, Akkuverlauf und CSV-Export der laufenden Sitzung öffnen. |
| Akkus | Einzelne Akkus, Akkugesundheit, Akkuvergleich und Hardware anzeigen. |
| Einstellungen | Darstellung und Startverhalten ändern. **Weitere Einstellungen** führt zu Infobereich, Benachrichtigungen und Sicherungen. Geräteoptionen, Aufzeichnung, REST-API und Diagnose liegen unter **Erweiterte Einstellungen**. |

Werte hängen von Akku-Firmware, Geräten und Messqualitäten ab. Die Live-Ansichten verwenden Wh, W, V, A, °C, Prozent und Zeitangaben. Positive Akkuleistung ist Ladeleistung. Negative Akkuleistung ist Entladeleistung. Fehlende Werte erscheinen als unbekannt.

Unter **Übersicht → Energie und Leistung** zeigt **Netzteil · Eingangsleistung** die Leistung am Geräteeingang, sofern Windows einen passenden Messwert liefert. Zeigt ein USB-C-Kabel beispielsweise 45 W und lädt der Akku mit 25 W, entfallen bei gleichzeitiger Messung rund 20 W auf den Laptop und die Ladeverluste. Die maximale Leistung des Netzteils sagt nichts über den momentanen Verbrauch aus.

Die App fragt den Eingangssensor nur bei sichtbarer Übersicht im Netzbetrieb ab. Bei **Nicht verfügbar** liefert Windows keinen eindeutig zugeordneten Messwert. In diesem Fall kannst du die Eingangsleistung am USB-C-Messgerät ablesen. Die App speichert diese Live-Anzeige nicht im Akkuverlauf.

Halte im Verlaufsdiagramm **Strg** gedrückt und drehe das Mausrad nach oben zum Hineinzoomen oder nach unten zum Herauszoomen. Der Zoom bleibt innerhalb des gewählten Zeitraums. Mit dem Mausrad allein scrollst du die Seite.

Im Akkustandsdiagramm der Übersicht und im Verlauf zeigen gestrichelte Linien die geschätzte Restlaufzeit im Akkubetrieb und die Restladezeit beim Laden. Lies die Werte in Stunden an der rechten Achse ab. Unter **Messgröße** im Verlauf kannst du beide Schätzungen auch einzeln wählen. Die Legende unterscheidet aktives Laden von Netzbetrieb ohne Laden. Ein voll geladener Akku am Netzteil liefert weiterhin Messwerte wie 100 % Akkustand und 0 W Akkuleistung. Für bereits verdichtete ältere Zeiträume können die Schätzwerte fehlen.

Im **Verlauf** verlängert eine schattierte Laufzeitprognose die Zeitachse bei **Akkustand** und **Geschätzte Restlaufzeit** bis auf null Stunden. Über dem Diagramm stehen die geschätzte Dauer und der voraussichtliche Endzeitpunkt für den gewählten Akku. Die Schätzung setzt gleichbleibenden Verbrauch voraus und erscheint bei aktuellen Entladedaten in Zeiträumen bis zur Gegenwart.

### Automatische Sessions

Im laufenden Betrieb trennt Battery History **Akkubetrieb**, **Laden** und **Netzbetrieb**. Windows meldet den Wechsel in den **Energiesparmodus**, in **Modern Standby**, in den **Ruhezustand** und das Aufwecken. Diese Wechsel schließen die bisherige Phase ab. Im Filter **Energiesparmodus** findest du auch Modern Standby.

Nach einem erkannten Herunterfahren ergänzt Battery History beim nächsten Start die **Ausschaltzeit** anhand der verfügbaren Windows-Startzeit. Liegt eine bekannte Startzeit vor der ersten Messung, erscheint die Zeit dazwischen als **Eingeschaltet**. Diese Abschnitte verwenden Zeitangaben aus Windows und enthalten gegebenenfalls keine Akkumessungen. [Windows-Meldung zum Sitzungsende](https://learn.microsoft.com/en-us/windows/win32/shutdown/wm-endsession)

Unter **Sessions → Ausgeschaltet** siehst du die Änderung zwischen der letzten Messung vor dem Ausschalten und der ersten nach dem Einschalten. Ein Anstieg von 13,53 % auf 22,05 % entspricht beispielsweise **+8,52 Prozentpunkten**. Positive Werte bedeuten netto geladen, negative netto entladen. Wenn beide Messungen die verbleibende Energie in Wh liefern, erscheint auch die Differenz in Wh.

Die Schätzung umfasst den Systemstart bis zur ersten Messung. Zwischenzeitliches Laden und Entladen lässt sich nur als Saldo erkennen. Ohne vergleichbare Messungen derselben Akkus bleibt die Änderung unbekannt. Die Messlücke im Verlauf bleibt sichtbar.

Wähle eine Session, um Beginn, Ende, Dauer, Akkustand, verfügbare Energiewerte und den CSV-Export zu öffnen.

Oberhalb der Session-Liste zeigt ein gemeinsamer Zeitbalken die letzten zwölf Stunden. Falls zu Beginn Einträge fehlen, startet er bei der ersten vorhandenen Session. Farben kennzeichnen die Betriebsphasen. Lücken im Verlauf bleiben sichtbar. Wähle einen Balken oder einen Listeneintrag, um die Session zu öffnen. Zeitraum und Session-Typ filtern die darunterliegende Liste.

### Akkuverlauf als CSV exportieren

- Öffne **Verlauf → Als CSV exportieren → Gesamter Akkuverlauf**, um alle gespeicherten Akkumesswerte zu exportieren.
- Wähle im Verlauf einen Zeitraum und dann **Als CSV exportieren → Gewählter Zeitraum**. Für ein eigenes Datum verwende **Benutzerdefiniert**.
- Öffne unter **Sessions** die gewünschte Session und wähle **Session als CSV exportieren**. Bei einer laufenden Session reicht der Export bis zum Start des Exports.

Wähle anschließend Speicherort und Dateiname. Jede Zeile enthält einen Messwert oder die Statistik für einen Messwert in einem verdichteten Intervall. Ein leeres Feld `battery_id` bezeichnet den Gesamtakku. Die Datei verwendet UTF-8, UTC-Zeitstempel, Kommas als Spaltentrenner und einen Punkt als Dezimalzeichen. Die angezeigte Diagrammreihe und der Akkufilter ändern den Exportumfang nicht.

Beim Einzelexport einer ausgeschalteten Session stehen `NetPercentagePoints` und `NetWh` für die verfügbaren Differenzen. Die Zeitgrenzen bezeichnen die Ausschaltzeit. Die beiden Vergleichswerte ergeben keine durchgehende Messung, daher beträgt die Zeitabdeckung null Sekunden.

Bei älteren Daten kennzeichnet `interval_end_utc` ein verdichtetes Intervall. Die Zeile enthält Mittelwert, Minimum, Maximum, Anzahl der zugrunde liegenden Werte und gemessene Zeitabdeckung in Sekunden. Überschneidet ein verdichtetes Intervall die gewählte Grenze, enthält die CSV dessen vollständige Statistik mit den ursprünglichen Zeitgrenzen. Einzelwerte werden aus diesen Intervallen nicht rekonstruiert.

## Nach Updates suchen

Wähle **Einstellungen → Updates → Nach Updates suchen**. Wenn eine neuere Version gefunden wird, führt der Link zur Release-Seite mit den Installern und Prüfsummen. Eine installierte Alpha berücksichtigt auch neuere Vorabversionen. Eine stabile Installation berücksichtigt stabile Releases.

Die Prüfung läuft auf Knopfdruck. Du wählst auf GitHub den Installer für deine Architektur und startest die Installation selbst.

## Infobereich und Benachrichtigungen

Battery History prüft den von Windows gemeldeten Akkustand für das Symbol etwa alle zwei Sekunden. Die Anzeige läuft auch bei minimiertem oder in den Infobereich ausgeblendetem Fenster weiter.

Mit einem Rechtsklick auf das Infobereich-Symbol öffnest du das Menü **Energiesparpläne**. Windows liefert auch selbst erstellte Pläne. Ein Häkchen kennzeichnet den aktuell aktiven Plan. Mit einem Klick auf einen Eintrag wechselst du den Plan.

Beim Überfahren zeigt das Tray-Popup Akkustand, Entladerate, Restlaufzeit und Sessionbeginn. Dazu kommen die Hersteller-TDP, die aktuelle CPU-Package-Leistung und die EC-Temperatur, sofern verfügbar. Für CPUs ohne automatische TDP-Erkennung kannst du unter **Einstellungen → Weitere Einstellungen → Infobereich → Hinweis im Infobereich** den Herstellerwert in Watt eintragen. Fehlende Werte erscheinen als Strich.

Benachrichtigungen werden unter Einstellungen je Regel aktiviert. Schwellen und Sperrzeiten sind einstellbar. Windows berücksichtigt Fokus- und Ruhemodi.

## Import, API und Sicherungen

Erzeuge einen Akkubericht mit `powercfg /batteryreport /xml /output battery-report.xml`. Wähle die Datei unter **Einstellungen → Weitere Einstellungen → Berichte und Sicherungen**. Die Vorschau zeigt normalisierte Einträge, die erst nach Bestätigung im separaten Archiv gespeichert werden. Über dieselbe Seite erstellst du eine SQLite-Sicherung oder stellst eine geprüfte Kopie aus dem Sicherungsordner her.

Unter **Einstellungen → Weitere Einstellungen → Erweiterte Einstellungen → Lokale REST-API** kannst du die API aktivieren, den Port wählen, ein Token erzeugen und es kopieren. Die API arbeitet auf dem eigenen Gerät. [Anfragen und Fehler](API.md)

## Speicherorte, Fehler und Deinstallation

Im portablen Paket befinden sich die Dateien in `data/`, `config/`, `logs/` und `backups/`. Die installierte App speichert Daten, Einstellungen und Logs unter `%LocalAppData%\BatteryHistory`. Die Deinstallation entfernt das Programm und dessen Autostart-Eintrag. Daten und Einstellungen bleiben erhalten.

Bei fehlenden Livewerten öffne **Diagnose** in den erweiterten Einstellungen. Ein Portkonflikt erscheint in den API-Einstellungen. Ein schreibgeschützter portabler Ordner muss an einen beschreibbaren Ort verschoben werden. Für Löschung und Weitergabe von Diagnosedaten gilt die Datenschutzanleitung. [Datenschutz](PRIVACY.md) · [Bekannte Einschränkungen](KNOWN_ISSUES.md)

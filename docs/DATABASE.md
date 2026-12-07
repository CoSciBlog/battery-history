# SQLite und historische Aufzeichnung

Der Checkout enthielt kein externes `schema.sql`. Die [eingebetteten Migrationen](../src/BatteryHistory.Persistence/Migrations) setzen auf dem vorhandenen Setup-Schema auf und übernehmen eine Datenbank der Version 1 ohne Neuanlage.

`SqliteDatabase.Open()` aktiviert Fremdschlüssel für jede Verbindung. `Initialize()` fordert WAL an und führt Migrationen und Versionsanhebung in einer Schreibtransaktion aus. Version 2 ergänzt Gerät, Akkus, Messwerte, Gesundheit, Ereignisse, Messlücken, Einstellungen und Checkpoint. Version 3 ergänzt System- und Energiesessions, Beziehungen zu Akkus und Tabellen für spätere Erfassungsarten. `CheckIntegrity()` liefert die Meldungen von `PRAGMA integrity_check`.

Version 4 ergänzt `session_annotations` mit Fremdschlüssel zur Energie-Session, Größenlimits für Tags und Notizen sowie einen Index für Ladezustand und Zeit. Annotationsänderungen erfolgen als einzelnes parametrisiertes UPSERT. Frühere Migrationen bleiben gültig.

Zeitstempel stehen als UTC-Unixmillisekunden in indizierten Spalten. Einzelmesswerte verwenden numerische Wh, W, V und °C. `NULL` kennzeichnet unbekannte Messwerte. Zeitreihenabfragen liefern höchstens die angeforderte Anzahl Frames im halboffenen Bereich `[from, until)`. Sessionabfragen liefern Segmente, die den Abfragebereich berühren. Checkpoint und Session-Statistiken sind versionierte Anwendungsobjekte im SQLite-Datensatz.

Der Collector bildet einen Schreibvorgang pro Batch aus Messwerten, Sessions, Ereignissen und Heartbeat. Andere Prozesse lesen über WAL oder den Pipe-Server. `--backup SOURCE DESTINATION` verwendet die SQLite-Backup-API und prüft das Ergebnis. `--restore BACKUP NEW-DATABASE` schreibt in eine neue Datei. Ein späterer Austausch der produktiven Datei setzt einen gestoppten Collector voraus.

Für Diagramme berechnet SQLite bis zu 128 Zeitintervalle je Messgröße mit Anzahl, Minimum, Maximum und Mittelwert. Bei Energie summiert es die abgeschlossenen Sessions nach Endzeit. Stromstärke, Temperatur und Spannung werden pro Einzelakku dargestellt, da die Gesamtansicht dafür keine Aggregationsregel voraussetzt. Messlücken unterbrechen die Linien und erscheinen als Markierungen. Session-Listen liefern höchstens 24 Treffer je Seite. Historische Akkus bleiben im Katalog auswählbar.

Version 5 ergänzt Hardwaremessungen, letztes Gerätesetting und eine deduplizierte Zustandsänderungshistorie. Version 6 ergänzt operatorbezogene Anwendungsgruppen, Prozessinstanzen und Ressourcenwerte. Version 7 ergänzt Aggregate für Akku-, Hardware- und Anwendungsreihen und erhält Gesundheitsmessungen unabhängig von den zugehörigen Rohmessungen.

Alle drei Aggregationspfade schreiben das Ziel und löschen die ausgewählten Rohdaten oder feineren Aggregate in derselben Transaktion. Hardwarewerte behalten Messzahl, Extrema, gewichtete Summe, abgedeckte Zeit und Confidence. Gemessene und rekonstruierte Lade-/Entladeenergie verbleibt in den Sessiondaten. `History` liefert weiterhin vollständige Roh-Snapshots im erhaltenen Rohzeitraum. `Series`, `HardwareSeries` und die Anwendungsstatistiken berücksichtigen auch erhaltene Aggregate. [Teil-3-Bericht](reports/PART_03_REPORT.md)

Schema 8 ergänzt Benchmarks mit Status, Metadaten, aktiven Zeitintervallen und zeitlich begrenzten Frames. Schema 9 ergänzt importierte Akkuberichte und normalisierte Zeilen, die über ihre Quelle und den Importzeitpunkt abrufbar bleiben. Ein eindeutiger Fingerabdruck schützt vor doppeltem Einfügen. Kapazitäten stehen in Wh, Laufzeitschätzungen in Sekunden. Das Berichtsarchiv lebt neben den bestehenden Live-Reihen. Die UI-Sicherung verwendet die SQLite-Backup-API und legt beim Wiederherstellen eine geprüfte neue Datei an.

Schema 10 zählt Rohmessungen innerhalb der Schreibtransaktion und indiziert ausstehende Benchmark-Auswertungen. Vor einem Upgrade einer bestehenden Datenbank erzeugt der Collector unter seiner exklusiven Writer-Sperre eine geprüfte Kopie. Ein nicht beschreibbarer Sicherungsordner lässt das Upgrade fehlschlagen. Eine neu angelegte leere Datenbank braucht keine Vorab-Kopie. [Daten löschen](PRIVACY.md)

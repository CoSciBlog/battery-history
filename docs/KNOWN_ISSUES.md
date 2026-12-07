# Bekannte Einschränkungen

- Die lokale Alpha enthält Installer für alle Zielarchitekturen. Registrierung, Update, Reparatur und Deinstallation eines realen Windows-Dienstes wurden auf dem Arbeitsgerät nicht ausgeführt. Die Installer sind unsigniert. [Release-Status](RELEASE_REPORT.md)
- Die Bereichslöschung ist eine bestätigte Offline-Wartungsfunktion. Sicherungsdateien und exportierte Diagnoseberichte bleiben bei der Bereichslöschung erhalten. [Datenschutz](PRIVACY.md)

- Das originale `LASTENHEFT.md`, `CODEX_ENTWICKLUNGSAUFTRAG.md` und `schema.sql` liegen weiterhin nicht im Checkout. Die eingefügten Aufträge und das vorhandene Schema 1 bilden die Grundlage.
- Windows 10 22H2 und native ARM64-Ausführung sind offen. Der [Build-Status](BUILD_STATUS.md) dokumentiert die Ergebnisse je Architektur.
- Der portable Build ergänzt anwendungseigene PRI- und XBF-Ressourcen aus dem passenden WinUI-Build, falls sie in `dotnet publish` fehlen. Die Paketskripte prüfen diese Dateien.
- Auf dem Prüfgerät ist ein physischer Akku verfügbar. Mehrakku-, Wechsel- und Null-Akku-Fälle wurden mit Testdaten geprüft. Die Firmware meldete im Live-Test keine Temperatur oder Zykluszahl.
- Ein WMI-Akku übernimmt eine bekannte native Identität bei übereinstimmender PnP-Instanz und Serienkennung. Fehlt diese Korrelationsgrundlage, erhält der Fallback eine eigene Kennung. Der Snapshot verwendet jeweils eine Liste physischer Akkus aus einer Quelle.
- Boottyp, Hibernate und Modern Standby hängen von Windows-Ereignissen und Treiberunterstützung ab. Physische Schlaf-/Startwechsel und die SCM-Wiederherstellung wurden auf diesem Host nicht ausgelöst.
- Dienstinstallation, SCM-Recovery und der IPC-Zugriff über zwei echte Windows-Konten stehen zur Systemabnahme aus. Die Konsole, Zugriffskontrollregeln und Wiederaufnahme nach einem isolierten Prozessabbruch sind geprüft.
- Physischer Explorer-Neustart, mehrere Monitore mit gemischter DPI-Skalierung und Touch-Abnahme stehen aus. Die native WinUI-Prüfung des Infobereichs läuft in der vorhandenen Windows-11-Sitzung.
- Die Ereignisansicht zeigt bis zu 128 zusammengeführte Einträge je Abfrage. Alte Reihen sind in Zeitintervallen verdichtet. Statistik und Vergleiche kennzeichnen Zeiträume mit geringer Abdeckung.
- Verschiebbare Feldreihenfolge und Gruppenüberschriften sind im Rich Tooltip verfügbar. Eine frei benennbare Gruppeneinteilung ist offen.
- CPU-/GPU-Leistung und per App gemessene Energie fehlen als verlässlich verfügbare Quellen. Hardware- und Netzwerkgrenzen, ausstehende Plattform- und Performanceprüfungen stehen im [Teil-3-Bericht](reports/PART_03_REPORT.md).
- GitHub Actions sind lokal vorbereitet. Ein gehosteter Lauf benötigt das Repository auf GitHub.
- Das externe Gaming-Overlay hängt von der Windows-Fensterkomposition ab. Exklusives Vollbild und einzelne Spiele können die Anzeige verhindern. FPS benötigen eine kompatible lokale PresentMon-Konsole, eine unterstützte Renderquelle und vorhandene ETW-Rechte. Mehrmonitorbetrieb, gemischte DPI und Auswirkung auf reale Spiele sind getrennt zu prüfen. [Teil-4-Bericht](reports/PART_04_REPORT.md)
- Der Berichtsimport verarbeitet das Windows-Akkuberichtsschema in XML. HTML und SleepStudy bleiben weitergehende Formate.

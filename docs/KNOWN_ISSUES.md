# Bekannte Einschränkungen

- Die Eingangsleistung hängt von der Firmware und den Windows-Treibern ab. Neben einem zugeordneten System-Eingangsmesser erkennt die App die EMI-Kanalnamen `System Input Power`, `AC Adapter Input Power` und `USB-C Input Power`. Die Bezeichnungen sind herstellerspezifisch. Auf dem geprüften XMG EVO (E25) war im Netzbetrieb bei vollem Akku kein bestätigter Eingangswert verfügbar. CPU-Leistung und der allgemeine Kanal `System Power` reichen für die Berechnung nicht aus.

- Die Nettoänderung während der Ausschaltzeit schließt den Systemstart bis zur ersten Erfassung ein. Einzelne Ladephasen bleiben unbekannt. Für ältere Sessions benötigt die nachträgliche Berechnung zwei aufeinanderfolgende Rohmessungen derselben Akkus, höchstens fünf Minuten vor dem Ausschalten und genau zum Aufzeichnungsbeginn nach dem Start. Bereits verdichtete Werte reichen dafür nicht aus.

- Die neue Hintergrund-App startet nach Benutzeranmeldung. Die Abnahme mit echter An- und Abmeldung sowie der vollständige Installationszyklus stehen aus. Ältere Dienstinstallationen müssen vor dem Wechsel deinstalliert werden. [Benutzeranleitung](USER_GUIDE.md)
- Die Bereichslöschung ist eine bestätigte Offline-Wartungsfunktion. Sicherungsdateien und exportierte Diagnoseberichte bleiben bei der Bereichslöschung erhalten. [Datenschutz](PRIVACY.md)

- Das originale `LASTENHEFT.md`, `CODEX_ENTWICKLUNGSAUFTRAG.md` und `schema.sql` liegen weiterhin nicht im Checkout. Die eingefügten Aufträge und das vorhandene Schema 1 bilden die Grundlage.
- Windows 10 22H2 und native ARM64-Ausführung sind offen. Der [Build-Status](BUILD_STATUS.md) dokumentiert die Ergebnisse je Architektur.
- Der portable Build ergänzt anwendungseigene PRI- und XBF-Ressourcen aus dem passenden WinUI-Build, falls sie in `dotnet publish` fehlen. Die Paketskripte prüfen diese Dateien.
- Auf dem Prüfgerät ist ein physischer Akku verfügbar. Mehrakku-, Wechsel- und Null-Akku-Fälle wurden mit Testdaten geprüft. Die Firmware meldete im Live-Test keine Temperatur oder Zykluszahl.
- Ein WMI-Akku übernimmt eine bekannte native Identität bei übereinstimmender PnP-Instanz und Serienkennung. Fehlt diese Korrelationsgrundlage, erhält der Fallback eine eigene Kennung. Der Snapshot verwendet jeweils eine Liste physischer Akkus aus einer Quelle.
- Boottyp, Hibernate und Modern Standby hängen von Windows-Ereignissen und Treiberunterstützung ab. Physische Schlaf-/Startwechsel wurden auf diesem Host nicht ausgelöst.
- Physischer Explorer-Neustart, mehrere Monitore mit gemischter DPI-Skalierung und Touch-Abnahme stehen aus. Die native WinUI-Prüfung des Infobereichs läuft in der vorhandenen Windows-11-Sitzung.
- Die Ereignisansicht zeigt bis zu 128 zusammengeführte Einträge je Abfrage. Alte Reihen sind in Zeitintervallen verdichtet. Statistik und Vergleiche kennzeichnen Zeiträume mit geringer Abdeckung.
- Die Live-Anzeige im Tray benötigt einen Windows-Energiemesskanal für das CPU-Package und eine EC-Temperaturzone. Die automatische Hersteller-TDP ist für Ryzen AI 9 HX 370 und HX 470 hinterlegt. Für andere Modelle steht eine manuelle Angabe bereit. Weitere Hardwaregrenzen stehen im [Teil-3-Bericht](reports/PART_03_REPORT.md).
- GitHub Actions sind lokal vorbereitet. Ein gehosteter Lauf benötigt das Repository auf GitHub.
- Der Berichtsimport verarbeitet das Windows-Akkuberichtsschema in XML. HTML und SleepStudy bleiben weitergehende Formate.

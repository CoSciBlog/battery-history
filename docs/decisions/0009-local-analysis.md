# Lokale Hardware- und Energieanalyse

Die Anwendungsüberwachung in dieser Entscheidung wurde später entfernt. Gerätebezogene Energieanalyse und Hardwaremessung gelten weiterhin. [Aktueller Stand](../PROGRESS.md)

Teil 3 setzt die Etappen 8 bis 10 um.

1. Hardwarequellen einzeln erfassen und abschaltbar machen. Der Collector sammelt Systemzähler, trennt Zustandsänderungen von Messreihen und ergänzt die lokale Pipe und SQLite. Interaktive Gerätewerte kommen aus der angemeldeten Sitzung.
2. Prozessidentität und Vordergrundzeit im User Session Agent erfassen. Aktivierung, Zeitraum, Gruppierung, Anwendungszuordnungen und Löschung laufen über den authentifizierten Endpunkt des Operators.
3. Sessionstatistik, Zeitreihen, Prognoseintervalle und regelbasierte Zusammenhänge auf bestehende Akkuenergie und die neuen Messungen stützen. Kompaktierung muss Daten vollständig in einer Transaktion übertragen und erst dann löschen.

Windows stellt je nach Hardware und Zugriffsrechten unterschiedlich viele Felder bereit. Quelle und Status werden mitgeliefert. Leistungszähler können Aktivitäten erklären. Eine per Prozess verlässliche gemessene Watt- oder Wh-Angabe setzt eine geeignete Energiemessquelle voraus. Das Entwicklungsziel verwendet dokumentierte Windows-Schnittstellen und benötigt keinen zusätzlichen Treiber.

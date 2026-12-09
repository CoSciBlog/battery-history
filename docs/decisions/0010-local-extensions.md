# Lokale Erweiterungen in Teil 4

Desktop-Widget, Overlay, FPS-Erfassung und Benchmarks aus den Etappen 11 und 12 wurden später entfernt. [Aktueller Stand](../PROGRESS.md)

1. Etappe 11 ergänzt Widget und Windows-Benachrichtigungen. Das Widget übernimmt die bereits abgefragten Collector-Messwerte und fragt Diagrammdaten nur bei sichtbarer Ansicht ab. Regeln für Benachrichtigungen laufen im Benutzerprozess.
2. Etappe 12 ergänzt das externe Overlay, die optionale FPS-Quelle und manuelle Benchmarks. Benchmarks verwenden die vorhandenen Akku- und Hardwarezeitreihen. FPS und Akkuleistung werden nur bei hinreichend übereinstimmenden Messintervallen zusammen ausgewertet.
3. Etappe 13 ergänzt den standardmäßig ausgeschalteten Loopback-Server, den validierten Import und die portable Ausführung. Der Import wird nach Vorschau in einem eigenen Datenbestand abgelegt. Jede portable Installation erhält einen eigenen lokalen Pipe-Endpunkt und einen gemeinsamen Datenordner für Desktop und Collector.

Optionale Integrationen verwenden die bestehenden versionierten, lesenden Verträge. Home Assistant, MQTT, Rainmeter, Gerätesteuerung sowie CSV und PDF bleiben Erweiterungspunkte. Die Freigabe und Verteilung der Pakete gehören zur folgenden Etappe.

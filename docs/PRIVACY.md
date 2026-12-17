# Datenschutz

Battery History zeichnet Batteriezustände, Energie-Sessions, optionale Hardwarewerte und lokale Einstellungen auf. Die Anwendung funktioniert im lokalen Windows-Benutzerkonto. Ein Konto bei einem Anbieter, Cloud-Speicher und App-Telemetrie sind für die Nutzung entbehrlich.

Die lokale REST-API ist anfangs aus. Sie lauscht bei Aktivierung ausschließlich auf IPv4-Loopback und prüft das Token. Gehe mit dem Token wie mit einem Passwort um. [API](API.md)

Die Updateprüfung ruft die öffentliche Release-Liste nur auf Knopfdruck bei der GitHub-API ab. Der Vergleich mit der installierten Version findet lokal statt. [Benutzeranleitung](USER_GUIDE.md#nach-updates-suchen)

## Daten löschen

Beende Battery History vor der Offline-Wartung. Frühere Anwendungsdaten und Benchmarkläufe bleiben nach einem Update in der Datenbank. Die Bereiche `applications` und `benchmarks` löschen die jeweiligen früheren Aufzeichnungen.

```powershell
# Aus dem entpackten portablen Anwendungsordner
./Collector/BatteryHistory.Collector.exe --purge-history measurements --confirm
./Collector/BatteryHistory.Collector.exe --purge-history applications --confirm
./Collector/BatteryHistory.Collector.exe --purge-history sessions --confirm
./Collector/BatteryHistory.Collector.exe --purge-history benchmarks --confirm
./Clear-LocalData.ps1 -Mode Portable -PortableRoot . -Scope Logs -WhatIf
./Clear-LocalData.ps1 -Mode Portable -PortableRoot . -Scope All -WhatIf
```

Der Schalter `--confirm` bestätigt den jeweiligen Löschvorgang. Für den installierten Collector gib zusätzlich `--installed` an. Die im Installationsordner liegende PowerShell-Wartung verwendet `-Mode Installed`. `-WhatIf` zeigt die vorgesehenen Verzeichnisse. Ohne `-WhatIf` fordert PowerShell eine Bestätigung an.

Die Löschung von Messwerten entfernt Rohmessungen, Batterieaggregate, Gesundheitsmessungen und Lücken. Session-Summen und Berichtsarchive haben eine eigene Lebensdauer. Die Session-Löschung entfernt Sessions, Notizen und den Recorder-Checkpoint. Sicherungskopien und exportierte Diagnoseberichte bleiben bei einer einzelnen Bereichslöschung erhalten. **All** leert die Daten- und Konfigurationsordner, Logs und Sicherungen für den gewählten Betriebsmodus. Die Anwendung hält währenddessen ihre Ordnersperren. Externe Kopien und Dateisystem-Snapshots müssen getrennt behandelt werden.

Diagnoseausgaben können Gerätedaten und lokale Pfade enthalten. Akku-XML-Dateien aus Windows können Seriennummern und Systemnamen enthalten. Prüfe eine Datei vor der Weitergabe. Der Import archiviert normalisierte Daten und übernimmt keine Seriennummern oder Systemnamen aus der XML. [Speicherorte](ARCHITECTURE.md)

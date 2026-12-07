# Datenschutz

Battery History zeichnet Batteriezustände, Energie-Sessions, optionale Hardwarewerte und lokale Einstellungen auf. Die Anwendung funktioniert im Benutzerkonto oder mit einem lokalen Windows-Dienst. Ein Konto bei einem Anbieter, Cloud-Speicher und App-Telemetrie sind für die Nutzung entbehrlich.

Die Prozessüberwachung ist zunächst aus. Bei Aktivierung erfasst der User Session Agent den Namen der EXE, Zeit- und Ressourcenwerte und den Vordergrundanteil. Die Prozessaufzeichnung liest keine Browser-URLs, Dokumentinhalte, Fenstertitel oder Tastatureingaben. Das optionale PresentMon erfasst Frame-Zeitpunkte für das ausgewählte Ziel. Eingabe-Tracking ist für diese Integration abgeschaltet.

Die lokale REST-API ist anfangs aus. Sie lauscht bei Aktivierung ausschließlich auf IPv4-Loopback und prüft das Token. Prozessdaten haben eine zusätzliche Freigabe. Gehe mit dem Token wie mit einem Passwort um. [API](API.md)

## Daten löschen

Über **Geräteeinstellungen** kann die beobachtete Anwendungshistorie gelöscht und die Aufzeichnung deaktiviert werden. Der Dialog verlangt eine Bestätigung. Für weitere Bereiche beende Battery History, halte eine gegebenenfalls laufende Dienstinstanz an und führe den jeweils passenden Offline-Befehl aus.

```powershell
# Aus dem entpackten portablen Anwendungsordner
./Collector/BatteryHistory.Collector.exe --purge-history measurements --confirm
./Collector/BatteryHistory.Collector.exe --purge-history applications --confirm
./Collector/BatteryHistory.Collector.exe --purge-history sessions --confirm
./Collector/BatteryHistory.Collector.exe --purge-history benchmarks --confirm
./Clear-LocalData.ps1 -Mode Portable -PortableRoot . -Scope Logs -WhatIf
./Clear-LocalData.ps1 -Mode Portable -PortableRoot . -Scope All -WhatIf
```

Der Schalter `--confirm` bestätigt den jeweiligen Löschvorgang. Für den installierten Collector gib zusätzlich `--installed` an. Die im Installationsordner liegende PowerShell-Wartung verwendet `-Mode Installed` und benötigt für die maschinenweiten Pfade passende Rechte. `-WhatIf` zeigt die vorgesehenen Verzeichnisse. Ohne `-WhatIf` fordert PowerShell eine Bestätigung an.

Die Löschung von Messwerten entfernt Rohmessungen, Batterieaggregate, Gesundheitsmessungen und Lücken. Session-Summen und Berichtsarchive haben eine eigene Lebensdauer. Die Session-Löschung entfernt Sessions, Notizen und den Recorder-Checkpoint. Sicherungskopien und exportierte Diagnoseberichte bleiben bei einer einzelnen Bereichslöschung erhalten. **All** leert die Daten- und Konfigurationsordner, Logs und Sicherungen für den gewählten Betriebsmodus. Die Anwendung hält währenddessen ihre Ordnersperren. Externe Kopien und Dateisystem-Snapshots müssen getrennt behandelt werden.

Diagnoseausgaben können Gerätedaten und lokale Pfade enthalten. Akku-XML-Dateien aus Windows können Seriennummern und Systemnamen enthalten. Prüfe eine Datei vor der Weitergabe. Der Import archiviert normalisierte Daten und übernimmt keine Seriennummern oder Systemnamen aus der XML. [Speicherorte](ARCHITECTURE.md)

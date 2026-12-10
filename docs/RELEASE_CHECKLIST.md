# Release-Checkliste

## Lokale Alpha bis 0.1.0-alpha.10

- [x] Release-Status ausdrücklich als Alpha gekennzeichnet.
- [x] Anforderungen und technische Lücken mit Quellen abgeglichen.
- [x] Datenbankmigration und Vorab-Backup mit einer Kopie geprüft.
- [x] Echte Akkuwerte mit einer zweiten Windows-Datenquelle verglichen.
- [x] Bibliotheken und Paketlizenzdaten inventarisiert.
- [x] Drei ZIP-Dateien, drei Setup-Dateien, Prüfsummen und Zielarchitekturen geprüft.
- [x] Portable x64- und x86-Payloads aus den ZIP-Dateien gestartet.

## Künftige Releases

- [ ] Versionierte Setup-Dateien für x64, x86 und ARM64 bauen und prüfen.
- [ ] Die Prüfsummen der drei Installer in einer versionierten SHA-256-Datei zusammenführen.

## Öffentliche Freigabe und stabile Version

- [ ] Benutzerinstallation, Anmeldung, Update und Deinstallation in einer freigegebenen VM durchführen.
- [ ] Getrennte Benutzerprofile, Abmeldung und Pipe-ACLs der installierten App abnehmen.
- [ ] Laufzeit auf den Ziel-Windows-Versionen und auf ARM64-Hardware prüfen.
- [ ] Mehrakku, Stromzustände, gemischte DPI, Touch und Screenreader nach Testplan prüfen.
- [ ] Reproduzierbaren Energieverbrauch mit einem geeigneten Messverfahren bestimmen.
- [ ] Abschließende Prüfung der Lizenzpflichten aller im Installer enthaltenen nativen Komponenten durchführen.
- [ ] Signatur und Zeitstempel mit einem bereitgestellten Zertifikat prüfen, sobald eines verfügbar ist.
- [ ] Repository-Übertragung und öffentliche Veröffentlichung ausdrücklich freigeben.

[Hardwaretestplan](HARDWARE_TEST_PLAN.md) · [Kompatibilität](COMPATIBILITY.md) · [Signierung](SIGNING.md)

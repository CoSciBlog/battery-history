# ADR 0011 – Hintergrundbetrieb im Benutzerkonto

Die installierte App startet bei Windows-Anmeldung über den benutzerspezifischen Run-Eintrag. Sie stellt ihr Tray-Symbol bereit und startet den Collector-Host im Desktop-Prozess. Eine zweite manuelle Aktivierung öffnet das laufende Fenster. Der Collector bleibt als Modul sowie als Konsolenprogramm für Entwicklung, portable Ausführung und Offline-Wartung verfügbar.

Die SQLite-Schreibsperre, die lokale Pipe und die Prüfung von Token und Pipe-Eigentümer bleiben die Schnittstellen zur Aufzeichnung. Installierte Daten, Einstellungen und Logs liegen unter `%LocalAppData%\BatteryHistory`. Das Setup installiert im Benutzerprofil. Beim Wechsel von einer Dienstinstallation wird eine SQLite-Sicherung ins gewünschte Profil übernommen. [Benutzeranleitung](../USER_GUIDE.md)

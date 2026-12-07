# Hardware- und Installationsabnahme

Ausführen in einer VM mit Snapshot oder auf einem freigegebenen Testgerät. Vorab OS-Edition, Build, Prozessorarchitektur, Gerätetyp, Akkus, Displays, DPI, Treiber, Energieprofil und Aufzeichnungsintervall notieren. Befehle und tatsächliche Beobachtungszeiten zum Testlauf speichern.

| Gruppe | Szenarien | Prüfkriterium |
| --- | --- | --- |
| Plattform | Windows 10 22H2 x86, x64, ARM64 und Windows 11 x64, ARM64. WoW64 separat. | Build, Start, echte Quelle, Betriebssystem-Support und native Binärarchitektur separat ausweisen. |
| Strom | Netzteil an/ab, Ladestart/-ende, internes und externes Akkupack, Austausch und Mehrakku | Richtige Akku-ID, Summe, Ladezeichen und zeitnahe Session-Grenze. |
| System | Kaltstart, Neustart, Ausschalten, Fast Startup, Suspend, Modern Standby, Hibernate, Wake | UTC- und monotone Dauer, Energiequalität, Messlücken und keine überlappenden Sessions. |
| Ausfälle | Prozessabbruch, Dienstneustart, Systemabsturz, Stromverlust, volle Platte, Schreibschutz, defekte Datenbank | Konsistente Transaktionen, kontrollierter Wiederanlauf, erklärter Verlustgrenzpunkt, Sicherung vor Migration. |
| Zeit | Manuelle Uhrkorrektur, Zeitzonenwechsel, Sommerzeit vor und zurück | UTC-Daten bleiben auswertbar. Abweichende Anzeige folgt der Zeitzone. |
| Installer | Erstinstallation, Update, Reparatur, Deinstallation, Fehler beim Start, bereits registrierter Dienst | LocalService, verifizierte Pfade, unveränderte historische Daten, erwarteter SCM-Status und lesbarer Fehler. |
| Zwei Konten | Erlaubter Operator, zweites Standardkonto und Fernzugriff | Nur der vorgesehene lokale Operator kann die Pipe nutzen. |
| UI | 100/150/200 % DPI, Monitor abziehen, Explorer-Neustart, Touch, Tastatur, Screenreader | Zugeordnete Fenster sichtbar, verständliche Zustände, lesbare Inhalte und Tray-Wiederregistrierung. |
| Gaming | Fenstermodus, randlos und exklusiv. Zielprozesse mit unterschiedlichen Renderpfaden. | Sichtbarkeit und Framewerte protokollieren. Spielleistung und Kompatibilität separat messen. |
| Vergleichsmessung | Ohne App und mit den in PERFORMANCE genannten Szenarien | Wiederholte stabile Intervalle und eine hinreichend genaue Energiemessung. |

Echte Stromunterbrechung, Ruhezustand, Dienstinstallation, Deinstallation und Kontowechsel auf dem Arbeitsgerät erfordern eine separate Freigabe. Modelltests und Prozessabbrüche in isolierten Testdatenbanken zählen als reproduzierbare Regressionstests.

# Battery History – Teil 4

Stand 07.12.2026. Prüfgerät mit Windows 11 Pro x64, einem physischen Akku und einem Monitor. SDK 10.0.404 und Windows App SDK 2.7.

## Etappe 11 – Widget und Benachrichtigungen

Widget und Overlay verwenden die aktuellen Collector-Daten. Das Widget bietet vier Anzeigeprofile, frei wählbare Felder, Mini-Diagramme, ein dynamisches Akkusymbol und Einstellungen für Schrift, Größe, Transparenz, Monitor, Position, Design und Abtastrate. Die Position wird bei Programmstart auf die verfügbare Arbeitsfläche begrenzt. Die Windows-Laufzeitprüfung öffnet beide Fenster, prüft sichtbare Position und den nativen Klick-durch-Stil, blendet sie aus und beendet ihre Instanzen. Für die Monitore wird die dokumentierte Win32-Aufzählung eingesetzt. [Windows-Monitoraufzählung](https://learn.microsoft.com/windows/win32/gdi/enumeration-and-display-control)

Vierzehn individuell konfigurierbare Regeln liefern Benachrichtigungen über das Windows-Tray-Symbol. Die Regeln berücksichtigen Hysterese, Cooldowns und Messqualität. Beim Start sind die Hinweise für niedrigen und kritischen Ladezustand aktiv. Windows steuert die sichtbare Zustellung einschließlich Fokusmodus und Ruhezeit. Der Laufzeittest prüft die Annahme durch die Shell. Unit-Tests prüfen die Wiederfreigabe nach Erholung, die Sperrzeit sowie verzögerte Offline-Meldungen.

## Etappe 12 – Gaming-Overlay und Benchmarks

Das Overlay ist ein eigenes WinUI-Fenster mit vier Profilen, konfigurierbaren Feldern und optionalem globalem Hotkey. Rahmenloser Fenstermodus ist die vorgesehene Umgebung. Exklusiver Vollbildmodus, andere Windows-Desktops und anwendungsspezifische Einschränkungen können die Anzeige verhindern. Die Integration liest ETW-Frameereignisse außerhalb des Zielprozesses.

**FPS.** Die geprüfte PresentMon-Konsolenversion 2.6.1 steht unter der MIT-Lizenz. Der Projektordner enthält keine ausgelieferte PresentMon-Binärdatei. Unter **Gaming-Overlay → FPS-Erfassung** können Nutzer die offizielle x64-Konsolen-EXE und die Ziel-EXE wählen. Die Binärdatei trägt eine gültige Intel-Signatur und entsprach im Test dem SHA-256-Wert des Releases. Die Integration erlaubt x64-Windows, auf dem auch ein x86-Desktop-Prozess die x64-Konsole starten kann. Ein separates x86- oder ARM64-Konsolenartefakt liegt für diese Version nicht vor. Weder Gruppenmitgliedschaften noch eine erhöhte Ausführung werden von der Anwendung angefordert. Die vorhandene Mitgliedschaft in **Leistungsprotokollbenutzer** ermöglichte einen Live-Lauf ohne UAC. Prozesse anderer Konten und bestimmte kurzlebige Ziele können laut CLI ohne zusätzliche Rechte fehlen. [PresentMon-Release](https://github.com/GameTechDev/PresentMon/releases/tag/v2.6.1) · [Konsolendokumentation](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md) · [MIT-Lizenz von PresentMon](https://github.com/GameTechDev/PresentMon/blob/main/LICENSE.txt)

Der Adapter nutzt QPC-Zeitstempel und `msBetweenPresents` aus dem v1-CSV. Das Overlay zeigt FPS aus einem Zwei-Sekunden-Fenster und die letzte Framezeit. Benchmarks verwenden `1000 / Mittelwert der Framezeiten in ms`. Beim 1%-Low fließt das langsamste auf ganze Frames aufgerundete Prozent in dieselbe Berechnung ein. P95 und P99 verwenden das erste Element der sortierten Framezeiten, das den jeweiligen Prozentrang erreicht. Die Software berechnet Akku-FPS/W bei abgedeckten Entladeabschnitten mit mindestens 100 Frames und zehn Sekunden Überlappung. TDP bleibt ein manuell erfasster Wert. Messwerte und Vergleichsansicht kennzeichnen die Referenz als Akkuverbrauch.

Die FPS-Erfassung arbeitet mit einem gefilterten Ziel und einem eigenen ETW-Sitzungsnamen. Pro Lauf sind 120 Sekunden begrenzt. Ein weiter benötigter Stream wird neu geöffnet. Ein kurzer CLI-Test mit einer 2D-Animation lieferte 716 Ereigniszeilen in 6,50 Sekunden bei 0,48 CPU-Sekunden für PresentMon. Der integrierte Desktop-Test bestätigte 359 gültige Framezeiten. Spieleleistung, CPU-/GPU-Messung mit anderen Treibern und zusätzlicher Akkuverbrauch benötigen getrennte Messreihen.

**Benchmarks.** Start, Pause, Fortsetzen und Ende begrenzen den Messzeitraum. SQLite speichert Status, Intervalle, Metadaten und verfügbare Messwerte. Die Ansicht zeigt Messabdeckung, verfügbare Hardwarewerte und Balken für Energie, Leistung, Laufzeit, FPS, Framezeiten und Temperaturen. Bis zu vier Läufe lassen sich vergleichen. Der Filter schließt unvollständige Läufe aus. Die Vergleichsprüfung berücksichtigt die beim Start beobachtete Akkukonfiguration. Die x64- und x86-Laufzeittests haben Start, Pause, Fortsetzen, Ende und Persistenz geprüft. Das vorhandene Hardware-Backend liefert derzeit keine eindeutig zuordenbaren CPU- oder GPU-Temperaturwerte auf dem Testgerät. Die ACPI-Plattformtemperatur erscheint daher nicht unter diesen Bezeichnungen.

## Etappe 13 – REST-API, Berichtimport und portabler Modus

Der optionale ASP.NET-Core-Prozess verwendet eine feste IPv4-Loopback-Bindung, Tokenprüfung, Versions- und Größenlimits sowie ausschließlich lesende Collector-Operationen. Prozessstatistiken sind gesondert freizugeben. Endpunkte, JSON und Fehler sind in der [API-Referenz](../API.md) dokumentiert.

Der Import akzeptiert `powercfg /batteryreport /xml` mit dem Windows-Batterieberichtsschema. Vorschau und Bestätigung legen Kapazitäten, Nutzungs- und Energieintervalle sowie vorhandene Laufzeitschätzungen im Berichtsarchiv ab. Der Import protokolliert Herkunft, Zeit und Anzahl der Zeilen. Duplikate werden anhand des normalisierten Inhalts erkannt. DTDs, Ressourcenauflösung und übergroße Dokumente werden abgewiesen. Live-Zeitreihen bleiben erhalten. Bei relativen Einheiten fehlen absolute Wh-Angaben. Der echte Akkubericht des Testgeräts wurde im isolierten x64- und x86-Test importiert, erneut erkannt, gelesen und mit einer SQLite-Sicherung samt Wiederherstellungskopie geprüft.

HTML-Akkuberichte bleiben offen. Für ihre Anzeigeform gibt es in diesem Projekt keine verlässlich geprüfte Feldzuordnung über Windows-Versionen hinweg. SleepStudy verwendet ein eigenes XML-Format für Modern-Standby-Sitzungen und kann zusätzlich eine HTML-Darstellung erzeugen. Eine spätere Integration benötigt einen eigenen Parser und eine eindeutige Herkunft. Modern-Standby-Informationen aus dem vorhandenen Akkubericht werden bereits übernommen. [Powercfg-Befehle](https://learn.microsoft.com/windows-hardware/design/device-experiences/powercfg-command-line-options) · [Modern Standby SleepStudy](https://learn.microsoft.com/windows-hardware/design/device-experiences/modern-standby-sleepstudy)

Die [portable Variante](../PORTABLE.md) bringt .NET, WinUI und die optionale ASP.NET-Core-Laufzeit mit. WinUI-PRI- und XBF-Dateien werden bei Bedarf aus dem passenden Build übernommen. Das Paket startet den Collector mit dem Konto und der Lebensdauer des Tray-Prozesses. Ein gleichzeitiger Start aus demselben Root endet kontrolliert. Andere Roots und der installierte Modus verwenden eigene Pipe-Adressen, Datenbanken und Writer-Leases. Das Testpaket zeichnet im ausgeblendeten Zustand weiter auf. Die Aufzeichnung endet bei Beendigung des Desktop-Prozesses. [Eigenständige Windows-App-SDK-Bereitstellung](https://learn.microsoft.com/windows/apps/package-and-deploy/self-contained-deploy/deploy-self-contained-apps)

Eine x86-Wiederholung fand nach erfolgreich geprüften Funktionen einen WinUI-Absturz beim Beenden. Der Desktop bricht jetzt laufende Abfragen ab und schließt die Zusatzfenster vor dem Hauptfenster über die Dispatcher-Warteschlange. Zwei anschließende Tests des portablen x86-Pakets und der separate Windows-x86-Laufzeittest endeten erfolgreich.

## Testnachweise und offene Abnahme

| Prüfung | Ergebnis |
| --- | --- |
| Automatisierte Tests | Je 59 in x64 Debug mit Coverage, x64 Release und im x86-Runtime-Prozess bestanden |
| Windows 11 x64 | Echtes Akku- und Tray-Szenario, Widget, Klick-durch-Overlay, Benchmarks, Benachrichtigung, XML-Import, Datenbank-Sicherung und portable Aufzeichnung geprüft |
| Windows 11 x86 via WoW64 | Dieselben Desktop- und Collector-Prüfungen mit x86-Prozessen, einschließlich portabler Aufzeichnung |
| Standalone-API | Loopback, Tokenprüfung, GET-Begrenzung, Abfragegrenzen, Endpunkte und App-Opt-in in x64 und x86 geprüft |
| Portabler API-Lebenszyklus | x64-Desktop startete seine API mit der zugehörigen Pipe. Die API meldete Schema 9 und endete beim Beenden des Desktop-Prozesses. |
| Release x64, x86, ARM64 | Build und Erstellung selbstenthaltener Pakete ohne Compilerwarnungen und Fehler. Die Zielarchitektur aller neun Paket-EXE-Dateien wurde anhand der PE-Header geprüft. |
| Lokale Prüfungen | 690 übereinstimmende Übersetzungsschlüssel, 17 PowerShell-Skripte syntaktisch gültig, NuGet-Audit aller 15 Projekte ohne Advisories |

Rohprotokolle der Prüfungen verbleiben im ignorierten Verzeichnis `artifacts/`. Die portablen Ausgaben dieses Stands liegen in `artifacts/portable/x64/1e4e7accea/`, `artifacts/portable/x86/dfd935474e/` und `artifacts/portable/ARM64/1a5b65f4c9/`. Auf dem vorhandenen Gerät wurde ein Monitor geprüft. Die geometrische Begrenzung bei negativen Koordinaten und entferntem Monitor ist mit Testfällen abgedeckt. Reale Monitorwechsel mit gemischter DPI, Touch, Abmeldung, Windows 10 22H2, native ARM64-Laufzeit und Spieltests stehen aus. Die vollständige Energieverbrauchsmessung steht ebenfalls aus.

Home Assistant, MQTT Discovery, MQTT über LAN oder WAN mit TLS und Authentifizierung, Rainmeter, Gerätesteuerung sowie CSV und PDF sind [Erweiterungspunkte](../decisions/0010-local-extensions.md). Dieser Stand aktiviert keine externen Netzwerkdienste. Teil 5 und Veröffentlichung bleiben offen.

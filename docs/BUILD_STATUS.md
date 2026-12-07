# Build-Status

Stand 07.12.2026 auf Windows 11 Pro x64 mit SDK 10.0.404.

## Automatische Kontoerkennung im Installer

Am 08.12.2026 wurden die korrigierten Installer für x64, x86 und ARM64 lokal gebaut. Ein Inno-Setup-Test unter Windows 11 hat die automatisch ermittelte SID mit der SID des angemeldeten Kontos abgeglichen. Der Test hat keinen Dienst registriert. Die 62 x64-Release-Tests sind bestanden. Ein Systemtest der Kontoerkennung mit separatem Administratorkonto bei der Windows-Sicherheitsabfrage und die SCM-Abnahme stehen aus.

## Teil 5

| Prüfung | Ergebnis |
| --- | --- |
| Builds | Debug x64 und Release x64, x86 und ARM64 erfolgreich. 0 Compilerwarnungen und Fehler. |
| Automatisierte Tests | Je 62 bestanden in x64 Debug und Release mit Coverage sowie im x86-Runtime-Prozess. |
| SQLite | Schema 10, Sicherung vor Upgrade, verworfene Änderungen bei Fehlern, Wartungssperre, defektes Inputfile und 40 nachgelagerte Benchmarks geprüft. |
| Datenbanklast | Vier synthetische Bestände mit jeweils zwei Akkus und bis zu 210.240 Akkuaufnahmen geprüft. |
| Collector | x64 und x86 am echten Akku. Je drei Sessions, Integrität `ok`, Prozesswiederanlauf und kontrollierter Stopp. |
| Desktop und API | x64 mit echter WinUI, Hardware-, Anwendungs-, Analyse-, Widget-, Overlay-, Benchmark- und Importprüfung. API-Sicherheitsprüfung auf x64 und x86. Portable x64- und x86-Payloads erfolgreich gestartet. |
| Release | Drei ZIPs und drei unsignierte Setup-EXE-Dateien durch Inno Setup 7.1.1. SHA-256, native PE-Ziele der Payloads, Ressourcen, Inventar und Ausschluss lokaler Daten geprüft. SCM-Laufzeit und natives ARM64 offen. |
| Code und Werkzeuge | NuGet meldete in 15 Projekten keine Advisories. 690 gleiche Sprachschlüssel, 26 erfolgreich geparste PowerShell-Skripte, Bereinigungsvorschau und isolierte Offline-Löschung geprüft. |
| Optionaler FPS-Adapter | PresentMon 2.6.1 über den integrierten x64-Release-Adapter, 237 reale Framezeiten aus einer lokalen Animation. |
| Ressourcen | Sechs lokale Profile. Collector allein 0,231 % Gesamt-CPU und 82,6 MiB Working Set. Energiedifferenz offen. |

[Teil-5-Bericht](reports/PART_05_REPORT.md)

## Teil 4

| Prüfung | Ergebnis |
| --- | --- |
| Ausgangsstand Teil 3 | Debug x64 und 50 Tests mit Coverage bestanden. |
| Etappe 11 | Debug x64 und 53 Tests. Native Fenster- und Benachrichtigungsprüfung in x64 und x86 bestanden. |
| Etappe 12 | Debug x64 und 56 Tests. Benchmark-Ablauf in x64 und x86, integrierter PresentMon-Test mit 359 Framezeiten in x64 bestanden. |
| Etappe 13 | Windows-XML-Import, Duplikaterkennung, Sicherung und Wiederherstellungskopie mit Schema 9 geprüft. API-Sicherheit und Abfragegrenzen unter x64 und x86 geprüft. |
| Automatisierte Tests | Je 59 in x64 Debug mit Coverage, x64 Release und im 32-Bit-Runtime-Prozess bestanden. |
| Release-Builds | x64, x86 und ARM64 ohne Warnungen und Fehler. |
| Portable Ausführung | x64 und x86 ohne registrierten Dienst geprüft. Aufzeichnung beim Ausblenden, Verzeichnisse, paralleler Start und Stopp beim Beenden bestätigt. Nach Korrektur der WinUI-Schließreihenfolge liefen zwei x86-Paketprüfungen erfolgreich. |
| Portabler API-Lebenszyklus | x64-Desktop startete die API, die Schema 9 vom Collector derselben Paketwurzel meldete. Die API endete beim Schließen. |
| Native PE-Ziele | Desktop, Collector und LocalApi aller drei Pakete geprüft. Nativer Windows-ARM64-Laufzeittest offen. |
| NuGet und Ressourcen | Audit aller 15 Projekte ohne Advisories. 690 übereinstimmende RESW-Schlüssel und 17 syntaktisch gültige PowerShell-Skripte. |
| Live-Collector x64 | 24 Messungen, drei Sessions, kontrollierter Wiederanlauf und SQLite-Integrität mit Schema 9 geprüft. |

[Teil-4-Bericht](reports/PART_04_REPORT.md)

## Teil 3

| Prüfung | Ergebnis |
| --- | --- |
| Ausgangsstand Teil 2 | Debug x64 und 38 Tests mit Coverage bestanden. |
| Etappe 8 | Debug x64 ohne Warnungen und Fehler, 42 Tests sowie Live-Prüfung mit nativer Hardware und lokaler Pipe bestanden. |
| Etappe 9 | Debug x64 und 44 Tests bestanden. Prozessmessung, Vordergrund-Hook, authentifizierte Übermittlung und Löschen mit Abschalten im isolierten Live-Test geprüft. |
| Etappe 10 | Debug x64 ohne Warnungen und Fehler. 50 Tests mit Coverage, einschließlich SQLite-Rollback bei blockiertem Löschen, bestanden. |
| Release | x64, x86 und ARM64 ohne Warnungen und Fehler gebaut. Je 50 Tests unter x64 und x86 bestanden. Native ARM64-Ausführung offen. |
| Live x64 und x86 | Hardware, Prozessmessung und Löschung, Analyse-Endpunkte, eigenständiger User Session Agent und Tray geprüft. Der Collector lief nach Desktop-Ende weiter. |
| SQLite und Wiederanlauf | Schema 7. Der x64-Collector-Test lieferte 24 Messungen, drei Sessions und `integrity_check = ok`. |
| NuGet und Ressourcen | Audit ohne direkte oder transitive Advisories, 534 übereinstimmende RESW-Schlüssel und PowerShell-Syntaxprüfung bestanden. |

[Teil-3-Bericht](reports/PART_03_REPORT.md)

## Teil 2

| Prüfung | Ergebnis |
| --- | --- |
| Etappe 6 – WinUI und Zeitreihen | Debug-x64-Build und 38 Tests mit Coverage bestanden. Navigation, Deutsch/Englisch, Systemdesign, Hell und Dunkel im nativen Fenster geprüft. |
| Etappe 7 – Infobereich | x64- und x86-Smoketest mit Tray, passivem Popup, kompakter Übersicht und Ausblenden bestanden. Der Collector hat nach Desktop-Ende weiter aufgezeichnet. |
| Schema 4 | Migration, mehrere Akku-IDs, Buckets, Messlücken, Sessionsuche und Anmerkungen getestet. Live-Collector x64 mit 23 Messungen, drei Sessions und `integrity_check = ok`. |
| Release | x64, x86 und ARM64 ohne Warnungen und Fehler gebaut. Je 38 Tests unter x64 und x86 bestanden. ARM64-Laufzeitprüfung offen. |
| NuGet-Sicherheitsaudit | Keine Advisories für direkte und transitive Pakete gemeldet. |

[Teil-2-Bericht](reports/PART_02_REPORT.md)

## Teil 1

| Prüfung | Ergebnis |
| --- | --- |
| Etappe 2 – native Akkuerfassung | Ein echter Akku über die Windows-IOCTLs in x64- und x86-Prozessen erfasst. Der separat gewählte WMI-Fallback lieferte auf x64 dieselbe Kapazität. Mehrakku-, Wechsel- und Null-Akku-Szenarien liefen mit Testdaten. |
| Etappe 3 – SQLite | Migration von Version 1 auf 3, Rollback, Query, Backup und Restore geprüft. Die Live-Datenbanken bestanden die Integritätsprüfung. |
| Etappe 4 – Collector und IPC | Live-Prüfung in x64 und x86 bestanden. Je 24 Messungen, echte Pipe-Abfragen, kontrollierter Stopp nach Wiederanlauf. SCM-Registrierung und Kontenwechsel stehen zur Systemabnahme aus. |
| Etappe 5 – Sessions | Je drei Segmente im Live-Test. Manuelle Grenze, Prozessabbruch und kontrollierter Stopp nachgewiesen. Schlafzustände und Systemstartwechsel wurden per Testdaten ausgeführt. |
| Builds | Debug x64. Release x64, x86 und ARM64. Native PE-Zielarchitektur für Desktop, Collector und Diagnose bestätigt. |
| Automatisierte Tests | Je 36 bestanden in x64 Debug, x64 Release und x86 Release. |
| Desktop und Skripte | WinUI-Starttest in x64 und x86, aktuelle JSON-Diagnose, PowerShell-Parser und Deinstallations-Probelauf erfolgreich. |
| NuGet-Sicherheitsaudit | Für die 14 Projekte einschließlich transitiver Pakete keine Advisories gemeldet. |

Der vor dem Ruhezustand gestartete Live-Test lief in ein Timeout. Nach der Wiederaufnahme bestanden die x86- und x64-Läufe. Der Windows-Systemlog enthielt zu Hibernate passende Suspend-/Resume-Einträge. Das ist ein Abgleich der Ereignisquelle. Eine durchgängige Collector-Aufzeichnung über diesen physischen Zustandswechsel wurde getrennt offen gehalten. [Teil-1-Bericht](reports/PART_01_REPORT.md)

## Setup-Stand

| Prüfung | Ergebnis |
| --- | --- |
| Solution und Restore | 14 Projekte erkannt und wiederhergestellt |
| Debug x64 | Erfolg, 0 Warnungen, 0 Fehler |
| Visual Studio MSBuild 18.12.3 | Debug x64 erfolgreich. WinUI-C#-Vorlagen und Toolchain installiert. |
| Release x64 | Erfolg, 0 Warnungen, 0 Fehler |
| Release x86 | Erfolg, 0 Warnungen, 0 Fehler |
| Release ARM64 | Erfolg, 0 Warnungen, 0 Fehler. Cross-Build auf x64. |
| xUnit Debug und Release x64 | Je 14 bestanden, 0 fehlgeschlagen, 0 übersprungen |
| xUnit Release x86 | 14 bestanden im 32-Bit-Runtime-Prozess |
| WinUI x64 | Prozessstart, Navigation über alle Bereiche, Theme-Wechsel und Schließen erfolgreich |
| WinUI x86 | Starttest aus dem normalen Framework-abhängigen Release-Build auf x64 bestanden. |
| Sprachressourcen | Englischer und deutscher Eintrag im kompilierten PRI verifiziert |
| Collector x64 und x86 | Host gestartet und kontrolliert angehalten |
| Diagnose x64 und x86 | SetupAPI und GetSystemPowerStatus in beiden Prozessen erkannt |
| Native Release-Programmdateien | PE-Zielarchitektur von Desktop, Collector und Diagnose für x86, x64 und ARM64 bestätigt |
| NuGet-Sicherheitsaudit | Für die 14 Projekte einschließlich transitiver Pakete keine Advisories gemeldet |
| Bereinigung | `Clean.ps1 -WhatIf` erfolgreich, mit Build- und Testverzeichnissen als Zielen |
| GitHub Actions | Konfiguration im Repository vorhanden, gehosteter Lauf offen |

TRX und Cobertura liegen lokal in `artifacts/TestResults/`. Die Umgebungsdiagnose liegt in `artifacts/setup-diagnostics.json`. [Bekannte Einschränkungen](KNOWN_ISSUES.md)

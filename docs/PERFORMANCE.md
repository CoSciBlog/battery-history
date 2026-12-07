# Performance

Der Collector verarbeitet Akku-Ereignisse und Messintervalle. Die Aufzeichnungs-, IPC- und Benchmark-Puffer sind begrenzt. Logs rotieren nach Dateigröße und Anzahl. Schema 10 vermeidet einen Tabellenscan für die häufig abgefragte Anzahl von Rohmessungen. Die Benchmark-Auswertung wartet bei fehlender Arbeit auf ein Signal.

## Messaufbau Teil 5

Das Skript `Measure-Performance.ps1` startet isolierte Anwendungen mit getrennten Konfigurations- und Datenordnern. Es misst CPU-Zeit, Working Set, private Bytes, Threadzahl und die Prozess-I/O-Differenz unter Windows. CPU wird je logischem Kern und relativ zur gesamten Maschine angegeben. Prozess-I/O kann Daten von Dateisystem-Cache und anderen Geräten enthalten.

Prüfgerät war ein XMG EVO (E25) mit AMD Ryzen AI 9 HX 470, 24 logischen Prozessoren, 32 GiB RAM und Windows 11 Pro x64 Build 26300. Die Messung lief am Netz mit dem vorhandenen Energieprofil „80%“ und einem aktiven Monitor. Bildschirmhelligkeit und Hintergrundlast waren nicht kalibriert. Eine belastbare Differenz zum 0,3-Watt-Ziel ist aus Prozesszählern und einer einzelnen Kurzserie nicht ableitbar.

## Prozessprofile

Jede Messung dauerte rund zwölf Sekunden. Collector und Desktop hatten acht Sekunden Vorlauf. Die angegebene CPU-Last bezieht sich auf alle 24 logischen Prozessoren. Das Working Set ist eine Stichprobe am Ende des Fensters. Die System-CPU-Stichproben schwankten während der Serie zwischen 3 und 27 %.

| Szenario | Collector CPU | Collector Working Set | Desktop CPU | Desktop Working Set |
| --- | ---: | ---: | ---: | ---: |
| Ohne Battery History | – | – | – | – |
| Nur Collector | 0,231 % | 82,6 MiB | – | – |
| Tray, Hauptfenster ausgeblendet | 0,483 % | 92,1 MiB | 1,008 % | 190,9 MiB |
| Hauptanwendung geöffnet | 0,477 % | 90,5 MiB | 0,318 % | 214,5 MiB |
| Widget | 0,339 % | 89,3 MiB | 0,498 % | 201,7 MiB |
| Overlay ohne FPS | 0,340 % | 92,2 MiB | 0,435 % | 206,1 MiB |

Der Collector allein nutzte 5,532 % eines logischen Kerns, hatte 23 Threads und zeigte im Fenster rund 2,65 MB lesende und 0,53 MB schreibende Prozess-I/O. Im übrigen Lauf hatte er 22 Threads. Commit, Cache und Gerätezugriffe können dieselben Zähler beeinflussen. Der Tray-Wert liegt in dieser Serie höher als der Wert der geöffneten Hauptanwendung. Die wechselnde Hintergrundlast und der kurze Vorlauf erlauben keine kausale Zuordnung. Wiederholte Lastprofile für Hardware-Opt-in, Prozess-Opt-in, FPS bei realen Spielen, GC, GPU-Leerlauf und Suspend stehen aus.

Das synthetische Vier-Jahres-Profil umfasste 210.240 Akkuaufnahmen, 8.760 Sessions und 186.880 Anwendungsressourcen-Zeilen. Die große Zeitreihe, eine kleine Kontrollreihe und der Session-Filter benötigten zusammen 431 ms. Minima, Maxima, Mittelwert, Zählwerte und SQLite-Integrität wurden geprüft. Die Zahlen sind Einzelmessungen. Die Rohprotokolle stehen in `artifacts/performance/c500102b37/profiles.json` und `artifacts/part05-database-load.jsonl`.

Widget und Overlay lesen vorhandene Samples. Mini-Diagramme werden nur beim Anzeigen und frühestens nach zehn Sekunden nachgeladen. FPS laufen bei aktiviertem Adapter und geöffneter Overlay-Ansicht oder aktivem Benchmark. Die lokale API startet nur bei Aktivierung. PresentMon verbrauchte in einer einzelnen sechssekündigen Animationsmessung ungefähr 0,48 CPU-Sekunden. Aussagefähige Grenzwerte für Spieleleistung und Akkuverbrauch benötigen eine eigene Messreihe. [Teil-4-Bericht](reports/PART_04_REPORT.md)

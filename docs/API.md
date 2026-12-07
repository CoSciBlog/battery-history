# Lokale REST-API v1

Aktiviere die API unter **Einstellungen → Lokale REST-API**. Standardmäßig ist sie ausgeschaltet. Der Desktop startet das Zusatzprogramm im Benutzerkonto. Der Standardport ist 48761 und lässt sich zwischen 1024 und 65535 einstellen. Die API bindet an `127.0.0.1`. Der Desktop schließt sie beim Beenden. Ein Portkonflikt wird in den Einstellungen angezeigt.

Die API akzeptiert ausschließlich `GET` mit einem Bearer-Token. Kopiere das Token bei der Erstellung und bewahre es lokal auf. Die Konfigurationsdatei speichert einen SHA-256-Hash des 256-Bit-Tokens. Ein neues Token ersetzt das bisherige. Authentifizierung über die URL ist ausgeschlossen. Die API prüft den HTTP-Host und verweigert Anfragen mit `Origin`-Header. Sie setzt `Cache-Control: no-store`. Ein Fernzugriff oder Proxy ist außerhalb des vorgesehenen Betriebs.

## Anfragen

```powershell
$token = Read-Host 'Battery History API token' -MaskInput
$headers = @{ Authorization = "Bearer $token" }
$api = 'http://127.0.0.1:48761/api/v1'
Invoke-RestMethod "$api/capabilities" -Headers $headers
Invoke-RestMethod "$api/history?metric=PowerW&limit=24" -Headers $headers
Invoke-RestMethod "$api/sessions?from=2026-12-01T00:00:00Z&until=2026-12-07T00:00:00Z&limit=10" -Headers $headers
```

| Endpunkt | Inhalt | Parameter |
| --- | --- | --- |
| `GET /api/v1/status` | Datenbankschema, letzter Collector-Heartbeat und Zustand der Aufzeichnung | |
| `GET /api/v1/batteries` | Akkus der letzten Aufnahme | |
| `GET /api/v1/batteries/{id}` | Akku der letzten Aufnahme | Akku-ID aus `/batteries` |
| `GET /api/v1/sessions` | Session-Seite mit Energie, Dauer und Zustand | `from`, `until`, `limit` |
| `GET /api/v1/sessions/{id}` | Session mit zugehörigen Details | UUID aus `/sessions` |
| `GET /api/v1/history` | Zeitreihe mit Qualitäts- und Auflösungsinformationen | `from`, `until`, `limit`, `metric`, `battery` |
| `GET /api/v1/statistics` | Ausgewertete historische Energie- und Laufzeitstatistik | `from`, `until`, `limit` |
| `GET /api/v1/system` | Zuletzt gemeldete Hardwarewerte und Herkunft | |
| `GET /api/v1/applications` | Anwendungsstatistiken für den gewählten Zeitraum | `from`, `until`, `limit` |
| `GET /api/v1/benchmarks` | Benchmark-Intervalle, Messwerte, Abdeckung und Qualitätsmerkmale | `from`, `until`, `limit` |
| `GET /api/v1/capabilities` | Endpunkte, Einheiten, Protokollversion und Datenschutzfreigabe | |

`from` ist inklusiv und `until` exklusiv. Verwende Zeitstempel im ISO-8601-Format mit Offset oder `Z`. Der Standardzeitraum umfasst die letzten 24 Stunden. Ein Bereich kann bis zu 3660 Tage umfassen. `limit` akzeptiert 1 bis 128 Elemente, standardmäßig 60. Einzelne Collector-Operationen können kleinere Seiten liefern. `metric` erwartet einen Namen wie `Percent`, `PowerW`, `TemperatureC` oder `DischargedWh`. Standard ist `Percent`. `battery` enthält optional die Akku-ID aus `/batteries`.

## Antwortformat

Illustratives Beispiel für eine leere Prozent-Zeitreihe nach der Ersteinrichtung.

```json
{
  "version": 1,
  "timestamp": "2026-12-07T12:30:00+00:00",
  "source": "BatteryHistory.Collector",
  "quality": "derived",
  "unit": "%",
  "data": []
}
```

Der Zeitstempel entspricht bei Akku-Livewerten der Erfassungszeit. Für Abfragen und Zusammenfassungen gibt er die Antwortzeit an. Einzelne Messreihen und Hardware-Frames führen eigene Zeitstempel. `quality` nennt die Qualität des Livewerts oder die Art der Antwort. Akkuwerte und Zeitreihen besitzen feinere Qualitätsangaben in `data`. Bei gemischten Einheiten bleibt `unit` leer. Messfelder verwenden Wh, W, V, A, °C, Prozent, Sekunden und MiB gemäß Feldname und Hardware-Metriktabelle in `/capabilities`. Positive Akkuleistung steht für Laden und negative für Entladen. Fehlende Messwerte erscheinen als `null`. Benchmark-Leistungswerte geben den Verbrauch aus dem Akku positiv an. Schreibzugriffe laufen weiterhin ausschließlich über lokal autorisierte Collector-Funktionen.

**Anwendungsstatistiken freigeben** ist eine separate, standardmäßig deaktivierte Option. Ohne Freigabe gibt `/applications` HTTP 403 zurück und `/benchmarks` lässt Prozessnamen, Beschreibungen, Tags, Notizen und Grafikeinstellungen weg. Benchmark-Namen werden angezeigt. Berichtsimporte und Sicherungen sind über die API nicht abrufbar.

## Fehler und Limits

| HTTP | Fehler |
| --- | --- |
| 400 | Ungültiger Zeitbereich, Wert, Bezeichner oder Parameter |
| 401 | Bearer-Token fehlt oder ist ungültig |
| 403 | Host oder Herkunft unzulässig oder Anwendungsdaten gesperrt |
| 404 | Endpunkt oder Eintrag fehlt |
| 405 | HTTP-Methode unzulässig |
| 413 | Antwort zu groß. Reduziere `limit` oder den Zeitbereich. |
| 429 | Die vier Verarbeitungsslots sind belegt |
| 503 | Collector oder Datenquelle vorübergehend nicht verfügbar |
| 504 | Zeitlimit für Collector-Abfrage erreicht |

```json
{
  "version": 1,
  "timestamp": "2026-12-07T12:30:00+00:00",
  "error": "applications-disabled"
}
```

Kestrel lässt bis zu zwölf gleichzeitige Verbindungen zu. Das Limit für die Anfragezeile beträgt 2 KiB und für Header 8 KiB. Der Collector begrenzt Nachrichten auf 256 KiB. Header und Collector-Abfragen haben jeweils ein Zeitlimit von vier Sekunden. Kestrel kann bereits vor der API-Verarbeitung eine HTTP-Fehlerantwort ausgeben.

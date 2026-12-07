# Mitwirken

Starte mit [AGENTS.md](AGENTS.md), der [Entwicklungsanleitung](docs/DEVELOPMENT.md) und der [Roadmap](docs/ROADMAP.md). Halte Änderungen auf die jeweilige Etappe begrenzt. Führe vor einem Pull Request die verfügbaren Builds und Tests aus und beschreibe, welche Architektur dabei ausgeführt wurde. Lade Diagnoseberichte nur nach Prüfung auf sensible Daten hoch.

## Weitere Sprachen

Kopiere `src/BatteryHistory.Desktop/Strings/en-US/Resources.resw` in einen Ordner mit dem gewünschten BCP-47-Sprachcode. Behalte die Ressourcenschlüssel und Platzhalter wie `{0}` bei und übersetze die Werte. Ergänze die Sprachauswahl und ihre Validierung in den Desktop-Einstellungen. Prüfe Zahlen, Einheiten, Datumsformate, lange Texte und den Sprachwechsel in der WinUI-Sitzung. [Tests](docs/TESTING.md)

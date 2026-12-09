# ADR 0005 – Collector und Desktop

Der Collector und das Startfenster sind unabhängige Prozesse. Der Collector kann während der Entwicklung als Konsolenprozess laufen. Der spätere Dienst besitzt den historischen Datenspeicher und kann bei geschlossenem Desktop weiterlaufen.

Im installierten Modus wurde diese Entscheidung durch [ADR 0011](0011-user-background.md) abgelöst.

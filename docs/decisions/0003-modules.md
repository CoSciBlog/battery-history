# ADR 0003 – Modulare Solution

Die Solution trennt Verträge und Domäne von Windows- und SQLite-Infrastruktur. Collector und Desktop setzen ihre Abhängigkeiten über DI zusammen. Wir verwenden `.sln` für die IDE- und CLI-Toolchain.

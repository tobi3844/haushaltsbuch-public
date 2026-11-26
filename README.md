> **Hinweis:** Bereinigte Kopie des privaten Arbeits-Repos. Namen weiterer Personen und lokale Pfade wurden ersetzt; Historie und Datum aller Commits sind unverändert.

# Haushaltsbuch

Eine eigene Android-App für das Haushaltsbuch, die eine kommerzielle Abo-App ablöst. Die Daten bleiben auf dem Gerät: kein Konto, keine Cloud, keine Bankanbindung. Die gesamte Historie der bisherigen App wird übernommen.

**Stand:** Die erste Version läuft auf meinem Handy. Aktuell wird sie Schritt für Schritt an die bisherige App angeglichen, damit der Umstieg ohne Umgewöhnung gelingt.

## Warum dieses Repo interessant ist

Die App ist von KI-Agenten umgesetzt worden, nach demselben Vorgehen, das ich für professionelle Teams vorschlage:

- **Schriftlicher Auftrag vor dem Code:** Ziele, Nicht-Ziele und Entscheidungen stehen in [`docs/briefing.md`](docs/briefing.md).
- **Getrennte Rollen:** Ein Agent baut den Kern, einer die Oberfläche, ein dritter prüft. Die Aufteilung beschreibt [`docs/herdr-architektur.md`](docs/herdr-architektur.md), ein Review-Bericht liegt in [`docs/review/runde-1.md`](docs/review/runde-1.md).
- **Sorgfalt bei Geld:** Beträge werden in Cent gerechnet, nie mit Kommazahlen. Die Rechenlogik ist testgetrieben entwickelt.
- **Echte Finanzdaten bleiben draußen:** Exporte, Datenbanken und Abgleichsberichte sind vom Repo ausgeschlossen.

## Aufbau

| Teil | Aufgabe |
| --- | --- |
| `src/Haushalt.Core` | Fachlogik: Konten, Buchungen, Geldbeträge |
| `src/Haushalt.Data` | Speicherung in einer lokalen Datenbank (SQLite) |
| `src/Haushalt.Import` | Übernahme der Historie aus dem Export der bisherigen App |
| `src/Haushalt.App` | Android-App (.NET MAUI) |
| `tests` | automatisierte Tests |

## Technik

C# · .NET 10 · .NET MAUI · EF Core · SQLite · xUnit · Claude Code

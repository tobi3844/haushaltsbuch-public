# Haushaltsbuch

Das Haushaltsbuch ist eine eigene Android-App, die eine kommerzielle Abo-App ablöst. Die Daten bleiben auf dem Gerät: kein Konto, keine Cloud, keine Bankanbindung. Die gesamte Historie der bisherigen App wird übernommen.

**Stand:** Die erste Version läuft auf meinem Handy. Derzeit wird sie Schritt für Schritt an die bisherige App angeglichen, damit der Umstieg ohne Umgewöhnung gelingt.

> **Zur Veröffentlichung:** Dies ist eine bereinigte Kopie meines privaten Arbeits-Repos. Namen, lokale Pfade, private Angaben und Testwerte sind ersetzt. Die Datumsangaben der Commits sind unverändert.

## Was dieses Repo zeigt

KI-Agenten haben die App umgesetzt, nach demselben Vorgehen, das ich für professionelle Teams vorschlage:

- **Schriftlicher Auftrag vor dem Code:** Ziele, Nicht-Ziele und Entscheidungen stehen in [`docs/briefing.md`](docs/briefing.md).
- **Getrennte Rollen:** Ein Agent baut den Kern, einer die Oberfläche, ein dritter prüft. Die Aufteilung beschreibt [`docs/herdr-architektur.md`](docs/herdr-architektur.md), ein Planungsdokument aus der Startphase.
- **Review mit Belegen:** Der prüfende Agent belegt seine Befunde, wo es möglich ist, mit fehlschlagenden Tests. Der Bericht liegt in [`docs/review/runde-1.md`](docs/review/runde-1.md).
- **Sorgfalt bei Geld:** Beträge werden in ganzen Cent gerechnet, nie mit Gleitkommazahlen. Jede Rechenregel ist durch mindestens einen automatisierten Test abgesichert.
- **Keine echten Finanzdaten im Repo:** Exporte, Datenbanken und Abgleichsberichte sind von der Versionierung ausgeschlossen.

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

# Haushaltsbuch – CLAUDE.md

**Verbindliche Quelle ist `docs/briefing.md`.** Diese Datei ist nur die
Kurzfassung. Bei Widersprüchen gilt das Briefing. Abweichungen von den
dort fixierten Entscheidungen nur nach Rückfrage.

Weitere Doku: `docs/herdr-architektur.md` (Arbeitsumgebung / Agenten-Setup).

## Toolchain

- .NET SDK **10.0.403** (LTS-Linie .NET 10), installiert per winget
  (`Microsoft.DotNet.SDK.10`)
- Target Framework: `net10.0` bzw. `net10.0-android` für die App
- MAUI-/Android-Workload ist noch **nicht** installiert (kommt in Phase 1)

## Build-Befehle

```
dotnet build
dotnet test
dotnet build src/Haushalt.App -t:Run -f net10.0-android
dotnet publish src/Haushalt.App -f net10.0-android -c Release
```

Import der Altapp-Historie (Phase 0, aus dem Repo-Wurzelverzeichnis):

```
dotnet run --project src/Haushalt.Import
```

Liest `data/export.xlsx` und schreibt `data/haushalt.db`, `data/mapping.json`
(editierbar: Konten/Kategorien umbenennen, zusammenlegen, Anfangssaldo),
`data/import-fehler.csv` und `docs/abgleich.md`. Der Import ist idempotent und legt vorher ein Backup an
(`data/backups/`). Schemaänderungen: `dotnet ef migrations add <Name> --project src/Haushalt.Data`.
Analyse und Rückfragen zum Export: `docs/export-analyse.md`, `docs/offene-fragen.md`.

Keystore einmalig erzeugen und sichern. Ohne denselben Schlüssel lässt sich
später kein Update über die installierte App legen. Keystores werden nie
committet.

## Entscheidungen (Briefing §2, Kurzform)

- E1: .NET MAUI, Target Android, Entwicklung auf Windows 11.
- E2: Lokale SQLite, EF Core + Microsoft.Data.Sqlite, Migrations beim App-Start.
- E3: Beträge als `long` in Cent. Niemals `double`/`float`. Nach außen `decimal`, 2 Nachkommastellen.
- E4: Buchungsdatum `DateOnly`; technische Zeitstempel UTC.
- E5: Offline-first, dauerhaft.
- E6: Beträge immer positiv; Vorzeichen aus `kind` (expense/income/transfer).
- E7: Excel-Import als separates Konsolenprojekt auf dem PC, nicht auf dem Handy.
- E8: UI Deutsch; Code, Kommentare, Commit-Messages Englisch.

## Invarianten (Briefing §3, je mind. ein Test)

1. `amount_cents > 0`.
2. transfer ⇒ `counter_account_id` gesetzt, `category_id` NULL, `counter_account_id != account_id`.
3. expense/income ⇒ `counter_account_id` NULL.
4. Kategorie-`kind` passt zum Transaktions-`kind`.
5. Saldo = opening_balance + Σ income − Σ expense + Σ Transfers ein − Σ Transfers aus, ohne soft-gelöschte Zeilen.

## Guardrails (Briefing §5, Kurzform)

- Reihenfolge: Domänenmodell + Tests → Persistenz → UI. Keine UI, solange die Saldenberechnung nicht getestet ist.
- Keine Abhängigkeit ohne Rückfrage. Erlaubt: EF Core, Microsoft.Data.Sqlite, CommunityToolkit.Mvvm, ClosedXML (nur Importer), xunit.
- Jede Schemaänderung ist eine EF-Migration. Kein `EnsureCreated`, kein Drop/Recreate.
- Keine Netzwerkaufrufe in Phase 1 und 2. Keine Analytics, Crash-Reporter, Werbe-SDKs, dauerhaft.
- Geldlogik ist testpflichtig: Rundung, Salden, Transfers, Zeitraumabgrenzung.
- Destruktive Aktionen (Restore, Import, Alles löschen) legen vorher automatisch ein Backup an.
- Keine Teilstände als fertig melden. Phasenende = Abnahmetext aus §4, abgehakt oder begründet offen.
- Bei Mehrdeutigkeiten im Excel-Export nachfragen statt raten.

## Repo-Hinweise

- `data/` ist für lokale Daten (Excel-Export, `haushalt.db`, Backups) und wird
  bis auf `.gitkeep` nicht versioniert. Keine Finanzdaten committen.

## Datenschutz

- Datenklassen und lokal/Cloud: siehe AI-ROUTING.md im Repo ki-leitstand (Rot nie in Prompts, Gelb nur maskiert, z. B. mit herdr-mask). Kontoauszüge und Finanzdaten sind Rot.

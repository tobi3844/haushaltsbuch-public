# Phase 0 – Bestandsaufnahme

Projekt `haushaltsbuch-angleichung`, Briefing Rev. 3 · Stand 04.11.2026 · Koordinator (Opus),
Phase 0 selbst ausgeführt, kein weiterer Agent, kein Gerätezugriff.

Dieser Bericht enthält keine echten Daten (D7). Beträge, Namen und Kennzahlen aus dem
Export oder der Datenbank fehlen bewusst; `data/` und der lokale Abgleichbericht wurden
nicht gelesen.

## 1. Abnahme Phase 0

| Kriterium | Stand |
|---|---|
| Screen-Inventar | ✅ Abschnitt 5 |
| Umfang von Import und Restore | ✅ Abschnitt 4 |
| Build-/Teststatus | ✅ Abschnitt 3: alles grün |
| Priorisierte Fehlerliste mit Ort im Code | ✅ Abschnitt 6. Tobias hat keine Fehler erfasst, deshalb stammt die Liste aus dem Code-Lesen und aus offenen Punkten der Version 1 |
| Liste offener Fragen | ✅ Abschnitt 8 |
| Keine Änderung außer dem Bericht | ⚠️ Mit Tobias' Auftrag vom 04.11.2026 zusätzlich: Datenbereinigung der Historie (Abschnitt 2). Sonst keine Änderung |

## 2. Befund Datenschutz (abort_if 1) und Bereinigung

Beim Lesen fiel auf: `docs/offene-fragen.md` (F2, F3) und `docs/export-analyse.md` enthielten
echte Beträge, Daten, Kategorie- und Tag-Namen sowie Kennzahlen des Exports. Beide stammen
aus Commit `2c7a3b8` und standen in allen Branches, auch auf `origin`. Die Bereinigung vom
03.11.2026 hatte nur `docs/abgleich.md` und `MoneyTests.cs` erfasst.

Phase 0 wurde angehalten, Tobias entschied am 04.11.2026:

- Beide Dateien sind neu gefasst, mit Platzhaltern statt echter Werte. Die Entscheidungen
  F1–F7 bleiben inhaltlich gleich.
- Die Historie aller vier lokalen Branches (`master`, `core/phase-1`, `feat/app`,
  `review/phase1`) ist umgeschrieben (`git filter-branch`, nur diese zwei Dateien).
  Gegenprobe: keine Treffer der bekannten Werte mehr in der Historie der beiden Dateien.
  Die Worktrees sind angepasst und sauber.
- **Offen:** Force-Push nach `origin`, Löschen der lokalen Sicherungs-Refs
  (`refs/original/`) und des Reflogs danach. Beides nur nach Tobias' Freigabe.

Weitere Fundstellen, nicht bereinigt (Entscheidung offen, Frage O2):

- Tests enthalten einzelne Werte, die aus dem echten Bestand stammen dürften: einzelne
  Beträge, Tag-Namen (Händler, Gericht, Getränk) und ein persönlicher Kategoriename, jeweils
  ohne Datum oder Zusammenhang. Betroffen: `tests/Haushalt.Core.Tests/MoneyParseTests.cs`,
  `tests/Haushalt.Data.Tests/BackupServiceTests.cs`,
  `tests/Haushalt.Data.Tests/TransactionServiceTests.cs`,
  `tests/Haushalt.Import.Tests/ImporterTests.cs`.
- In den Worktrees `Haushaltsbuch-app` und `Haushaltsbuch-review` liegt `docs/abgleich.md`
  als **nicht versionierte und nicht ignorierte** Datei, weil `feat/app` und `review/phase1`
  die `.gitignore`-Änderung von `master` nicht haben. Ein `git add -A` dort würde sie
  committen. Ursache ist der Standardpfad des Importers (Fehler F-01).

## 3. Build und Tests

Ausgeführt am 04.11.2026 im Worktree `Haushaltsbuch-app` (`feat/app`, Code-Stand gleich
`master`). SDK 10.0.403, Workload `maui-android` 10.0.110 installiert.

| Befehl | Ergebnis |
|---|---|
| `dotnet build` (Lösung, ohne App) | 0 Fehler, 0 Warnungen |
| `dotnet test` | 182/182 grün (Core 102, Import 20, Data 60) |
| `dotnet build src/Haushalt.App -f net10.0-android` | 0 Fehler, 0 Warnungen (ein zweiter, gleichzeitig gestarteter Build scheiterte an einer Dateisperre; einzeln wiederholt: grün) |

Die App ist nicht in `Haushaltsbuch.slnx`. Für ViewModels gibt es keine Tests
(siehe F-08).

## 4. Branches, Worktrees, Arbeitsort

| Branch | Worktree | Inhalt |
|---|---|---|
| `master` | – | Version 1 vollständig: Core, Data, Import, App, Tests. Gleich `feat/app` + Commit „Stop tracking docs/abgleich.md“ |
| `feat/app` | `<PROJEKTE>\Haushaltsbuch-app` | App Version 1, 1 Commit hinter `master` (ohne `.gitignore`-Änderung) |
| `core/phase-1` | `<PROJEKTE>\Haushaltsbuch` | Core-Stand bis `e877783` plus Doku: Briefing Angleichung, `docs/phase-0-import.md`, CLAUDE.md mit Verweis auf AI-ROUTING. **Ohne App-Code.** 10 Commits nicht in `master` (nur Doku) |
| `review/phase1` | `<PROJEKTE>\Haushaltsbuch-review` | Review-Bericht `docs/review/runde-1.md`; Code schon in `master` |
| `angleichung/phase-0` | `<PROJEKTE>\Haushaltsbuch` | dieser Bericht, abgezweigt von `core/phase-1` |

Review Runde 1/2 (`docs/review/runde-1.md`): Core und App freigegeben, alle Befunde
(K1, U1–U4, Flaky-Test SQLITE_BUSY) behoben. Offen ist nur die Abnahme auf dem Gerät.

**Vorschlag Arbeitsort (Aufgabe 7):**

1. Vor Phase 1 `core/phase-1` nach `master` mergen (nur Doku; ein möglicher Konflikt in
   `.gitignore` ist trivial). `review/phase1` optional mitnehmen (nur `docs/review/`).
   `angleichung/phase-0` danach ebenfalls nach `master`.
2. `angleichung/phase-1` … `phase-5` zweigen jeweils vom aktuellen `master` ab, nach der
   Freigabe der Vorphase wird gemergt.
3. Neuer Worktree `<PROJEKTE>\Haushaltsbuch-angleichung` für die Phasen-Branches. `feat/app`
   und `Haushaltsbuch-app` bleiben als Stand von Version 1 unangetastet (Rückfallebene,
   bis Phase 5 abgeschlossen ist).
4. Der Merge kommt erst nach der Bereinigung und dem Force-Push (Abschnitt 2), damit kein
   alter Stand zurückkommt.

## 5. Import und Restore (aus dem Code)

**Importer** `src/Haushalt.Import` (PC, Konsole, ClosedXML):

- Liest `data/export.xlsx`, drei Blätter: Ausgaben, Einnahmen, Überweisungen.
- Übernommen werden Datum (ohne Uhrzeit), Kategorie (Art aus dem Blatt), Konto (über
  `data/mapping.json` umbenannt), Betrag (über `decimal` in Cent, mehr als 2 Nachkommastellen
  werden abgelehnt), Währung (muss EUR sein), ein Tag je Zeile und Kommentar (ungekürzt) als
  `note`. Transfers aus dem Blatt Überweisungen werden ebenfalls übernommen; das Blatt war
  bisher leer.
- `external_id` wird aus dem Inhalt per Hash plus laufender Nummer abgeleitet. Der Import
  ist idempotent. Eine in der Alt-App **geänderte** oder **gelöschte** Buchung bleibt in
  einer bestehenden Datenbank als alter Stand erhalten bzw. kommt doppelt hinzu.
- Schreibt `data/haushalt.db` (EF-Migrationen, gleiches Schema wie die App), vorher eine
  Kopie nach `data/backups/`, außerdem `data/mapping.json`, `data/import-fehler.csv` und
  einen Abgleichbericht mit echten Summen nach **`docs/abgleich.md`** (Standardpfad, siehe F-01).
- **Nicht im Export und damit nicht in der neuen App:** Anfangssaldo (aus dem Mapping,
  bisher 0), Farben, Icons und Sortierung der Kategorien, Unterkategorien, Erfassungszeit,
  Empfänger (`payee` bleibt leer). Ebenfalls fehlt ein Kontotyp (immer `other`). Was die Alt-App darüber hinaus speichert (vermutlich Budgets, Erinnerungen, unbenutzte Tag-Vorlagen, Einstellungen), klärt Phase 2.
- Folge für den Vergleich in Phase 3: Kategorien erscheinen in der neuen App mit
  Initialen und einer aus der Id abgeleiteten Farbe statt mit Icon und Farbe der Alt-App,
  ihre Reihenfolge stammt aus Nutzung bzw. Name. Das ist eine erwartbare Abweichung der Klasse B,
  kein Importfehler (F-03).

**Restore in der App** (`BackupViewModel`, `BackupService.RestoreAsync`):

- Mehr → Sicherung und Export → „Backup-Datei einspielen …“ → Dateiauswahl → Kopie in den
  Cache → Bestätigung → modaler Sperrbildschirm → Restore → alle Ansichten laden neu.
- Der Restore prüft: SQLite-Datei, Integrität, Haushalt-Schema, keine Migration einer neueren
  Version. Er legt vorher automatisch die Sicherung `vor-restore` an und migriert ältere Stände.
- Die vom Importer erzeugte `haushalt.db` ist damit direkt einspielbar (gleiche Migrationen).
- Für die Testvariante (D2) reicht eine eigene ApplicationId: `FileSystem.AppDataDirectory`
  ist je Paket getrennt, die Datenbank ist damit automatisch eigenständig. Eine
  Build-Konfiguration `Demo` gibt es noch nicht (Phase 1).

## 6. Screen-Inventar der neuen App (Version 1)

Shell mit vier Tabs, keine Flyout-Navigation. Hochformat, de-DE.

| Screen | Datei | Route | Inhalt |
|---|---|---|---|
| Erfassen (Start) | `Views/EntryPage.xaml`, `EntryViewModel` | `//entry` | Art (Ausgabe/Einnahme/Umbuchung), Betragsfeld mit Fokus, Chips Datum/Konto/„Notiz / Empfänger“, aufklappbar Empfänger mit Vorschlägen, Notiz, Tags (Freitext), Kachelraster 4 Spalten (Kategorien bzw. Zielkonten), Antippen bucht sofort, Snackbar mit „RÜCKGÄNGIG“ |
| Buchungen | `TransactionListPage`, `TransactionListViewModel` | `//transactions` | Suche, Filter-Chips Zeitraum/Konto/Kategorie, Zähler, nach Monat gruppiert, Nachladen in 100er-Seiten, Wischen rechts = Löschen (mit Rückgängig), links = Bearbeiten |
| Übersicht | `OverviewPage`, `OverviewViewModel` | `//overview` | Monat blättern, Einnahmen/Ausgaben/Saldo, Kategorien mit Balken und Prozent, Kontostände zum Monatsende und Gesamt, Export-Hinweis |
| Mehr | `MorePage` | `//more` | Konten, Kategorien, Sicherung und Export, Version |
| Buchung bearbeiten | `EntryPage` (Bearbeiten-Modus) | `edit-transaction?id` | wie Erfassen, Kachel wählt nur aus, „Löschen“/„Speichern“ |
| Konten | `AccountsPage` | `accounts` | Liste, „Archivierte anzeigen“, Sortieren per Drag-and-drop, „Neu“ |
| Konto | `AccountEditPage` | `edit-account?id` | Name, Art, Anfangssaldo (auch negativ), Standardkonto, Speichern, Archivieren, Löschen |
| Kategorien | `CategoriesPage` | `categories` | Umschalter Ausgaben/Einnahmen, „Archivierte anzeigen“, Sortieren, „Neu“ |
| Kategorie | `CategoryEditPage` | `edit-category?id&kind` | Name, Farbe aus 14er-Palette, Archivieren, Löschen (Icon nicht editierbar) |
| Sicherung und Export | `BackupPage`, `BackupViewModel` | `backup` | Export .db, Export CSV (Teilen), Backup einspielen, Liste automatischer Sicherungen |

Dialoge und Overlays: Auswahllisten (Konto bei Erfassen, Filter Konto/Kategorie/Zeitraum, Kontoart als Picker), nativer Datumsdialog, Bestätigungen (Buchung/Konto/Kategorie löschen,
Wiederherstellen), modaler Sperrbildschirm „Wird wiederhergestellt …“ (`BusyPage`),
Meldungen („Nicht möglich“, „Unerwarteter Fehler“, „Automatische Sicherung
fehlgeschlagen“, „Wiederhergestellt“, „Kein Konto“, „Unvollständig“), System-Dateiauswahl
und Teilen-Dialog, Snackbars in Erfassen und Buchungen.

Navigation: Übersicht → Kategorie bzw. Monat → Buchungen mit Filter; Übersicht → Export-Hinweis →
Sicherung; Mehr → Konten/Kategorien/Sicherung → Bearbeiten; Buchungen → Bearbeiten.
Nach mehr als 2 Minuten im Hintergrund springt die App auf Erfassen (nur von einer Tab-Wurzel).

Nicht vorhanden (Phase 2 entscheidet per D12, ob nötig): Diagramme, Berichte nach
Zeitraum außer Monat, Budgets, Erinnerungen/wiederkehrende Buchungen, Einstellungen,
„Alle Daten löschen“, Tag-Verwaltung, Unterkategorien, Kategorie-Icons, Suche nach Datum.

## 7. Fehler und Abweichungen, priorisiert

Tobias hat keine Fehlerliste erfasst (Rückmeldung 04.11.2026). Die Liste stammt aus dem
Code-Lesen, aus der UI-Doku und aus der offenen Abnahme der Version 1. Echte Fehler der
Bedienung findet Phase 2 im Vergleich mit der Alt-App. Tobias kann jederzeit Fehler nachreichen.

Art: **Bug** = Fehlverhalten, **Abw.** = Abweichung von der Alt-App oder offene Vorgabe,
**Risiko** = Daten-/Prozessrisiko.

| Nr. | Prio | Art | Befund | Ort im Code |
|---|---|---|---|---|
| F-01 | hoch | Risiko | Importer schreibt den Abgleichbericht mit echten Summen standardmäßig nach `docs/abgleich.md`, also in einen versionierten Ordner. Nur `master` ignoriert ihn. Vorschlag: Standardpfad nach `data/` oder `local/` | `src/Haushalt.Import/Program.cs:16` |
| F-02 | hoch | Abw. | Tags nur als Freitextfeld (kommagetrennt) hinter dem Chip „Notiz / Empfänger“. Vorgabe F4 aus der Version-1-Phase 0: Tags so schnell auswählbar wie in der Alt-App. `ListTagsAsync` existiert, wird aber nicht genutzt | `ViewModels/EntryViewModel.cs` (`TagsText`, `BuildInput`), `Views/EntryPage.xaml` Zeile 4 |
| F-03 | mittel | Abw. | Kategorien ohne Icon/Farbe/Reihenfolge nach dem Import. Kacheln zeigen Initialen und eine Ersatzfarbe. Icon ist im UI nicht pflegbar | `Importer.cs` (`UpsertCategories`), `ViewModels/EntryTile.cs` (`Palette`, `MakeInitials`), `CategoryEditViewModel.cs` |
| F-04 | mittel | Risiko | Wiederholter Import in eine bestehende `haushalt.db` übernimmt Änderungen und Löschungen aus der Alt-App nicht (alte Zeilen bleiben, geänderte kommen doppelt). Für D3 muss in eine frische Datenbank importiert werden | `Importer.cs` (`external_id`), Doku `docs/export-analyse.md` |
| F-05 | mittel | Abw. | Bewusste Abweichungen der Version 1 von der Alt-App (Sofortbuchung per Kachel, System-Tastatur statt Ziffernblock, 4 Tabs, Wischrichtungen). Laut F6 Bedienung wie die Alt-App, Bewertung in Phase 2 | `docs/ui-entscheidungen.md`, `EntryPage.xaml`, `AppShell.xaml` |
| F-06 | mittel | Abw. | Keine Diagramme, Berichte nur je Monat; Alt-App hat Diagramme und Berichte je Zeitraum | `OverviewViewModel.cs` |
| F-07 | mittel | offen | Abnahme Version 1 auf dem Gerät offen: Bedienbarkeit, 5-s-Messung, Restore auf frischem Gerät, 4 Wochen Parallelbetrieb | `docs/ui-entscheidungen.md` §6, `docs/briefing.md` §4 |
| F-08 | niedrig | Risiko | App nicht in `Haushaltsbuch.slnx`, keine ViewModel-Tests. `dotnet test` deckt die App nicht ab; Geldlogik liegt aber vollständig in Core (getestet) | `Haushaltsbuch.slnx`, `src/Haushalt.App/ViewModels/` |
| F-09 | niedrig | Bug? | Kontostände der laufenden Monatsansicht enthalten bereits im Voraus erfasste Buchungen bis Monatsende, die Überschrift sagt nur „Kontostände“. Ob die Alt-App das genauso zeigt, prüft Phase 2 | `OverviewViewModel.cs` (`BalanceTitle`, `GetBalancesAsync(asOf: month.To)`) |
| F-10 | niedrig | Bug? | Filter aus der Übersicht werden per Shell-Query an den Tab `//transactions` übergeben. Das ist auf dem Gerät noch nicht geprüft; bekanntes Feld für Shell-Eigenheiten | `TransactionListViewModel.ApplyQueryAttributes`, `OverviewViewModel.ShowCategoryAsync` |
| F-11 | niedrig | Abw. | Löschen per Wischen ohne Rückfrage (nur Snackbar 6 s). Ob das zur Alt-App passt, klärt Phase 2 | `TransactionListPage.xaml` (`SwipeItems Mode="Execute"`) |

Für Phase 3 gelten F-01 und F-04 als Voraussetzung für Phase 1 (D3) und gehören vorgezogen,
F-02/F-03/F-05/F-06 laufen über die Funktionsbewertung (D12).

## 8. Offene Fragen an Tobias

- **O1** Force-Push der bereinigten Historie nach `origin` (alle vier Branches) und danach
  lokale Sicherungs-Refs und Reflog löschen. Freigabe?
- **O2** Einzelne echte Werte in Tests (Abschnitt 2): durch erfundene ersetzen und die Historie
  noch einmal umschreiben, oder als unkritisch stehen lassen?
- **O3** Arbeitsort laut Abschnitt 4 (Merge `core/phase-1` → `master`, neuer Worktree
  `Haushaltsbuch-angleichung`, Phasen-Branches von `master`). Einverstanden?
- **O4** F-01 (Berichtspfad des Importers) und F-04 (frische Datenbank) schon in Phase 1
  beheben (Core-Umsetzer, kurzer Einsatz), bevor du den Import für D3 ausführst?
- **O5** Frist von A-1: Die Ausnahme endet laut AI-ROUTING spätestens am 31.03.2027. Bei 2–3
  Wochen für Phase 3 und 4 reicht das. Sollte es länger dauern, endet A-1 vor Phase 4.
- **O6** Prüfbericht C3: Deckt die Stufe `internet: research` den NuGet-Restore ab (Bridge)?
  In Phase 0 wurde nichts geladen, der Build lief mit dem lokalen Cache.

## 9. Budget

Phase 0 im Rahmen (4 %). Der Datenschutzbefund und die Bereinigung haben etwas Zusatzaufwand
verursacht, die Überschreitung liegt aber deutlich unter 50 %.

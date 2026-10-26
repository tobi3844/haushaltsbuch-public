# Herdr-Architektur für die Haushaltsbuch-App

Ergänzung zu `docs/briefing.md`. Dieses Dokument legt fest, wie viele Agents
wann laufen, wem welche Verzeichnisse gehören und mit welchen Prompts die
Panes gestartet werden.

---

## 1. Grundregeln

**R1 — Das Briefing ist die einzige Quelle der Wahrheit.** Jeder Agent liest
`docs/briefing.md` als Erstes. Kein Prompt wiederholt dessen Inhalt; bei
Widerspruch gewinnt das Briefing. Sonst driften die Agents inhaltlich
auseinander, und du merkst es erst beim Merge.

**R2 — Eigentum ist exklusiv.** Jeder Agent besitzt Verzeichnisse. Außerhalb
seines Eigentums darf er lesen, aber nicht schreiben. Fehlt ihm etwas, stellt
er einen Antrag an den Eigentümer, statt es selbst zu ändern.

**R3 — Genau ein Agent besitzt das Schema.** Nur dieser erzeugt EF-Migrations.
Zwei parallel erzeugte Migrations mit konkurrierenden Zeitstempeln sind der
häufigste Totalschaden in solchen Setups.

**R4 — Ein eigener Git-Worktree je schreibendem Agent**, Integration über
Pull Requests in `main`. Nie zwei Agents im selben Arbeitsverzeichnis.

**R5 — Der Reviewer läuft auf einem anderen Modell als der Implementierer.**
Gleiches Modell heißt gleiche blinde Flecken, und das Review wird zur
Zustimmungsmaschine.

**R6 — "done" ist kein Zustand, den ein Agent selbst vergibt.** Fertig ist,
was gebaut, getestet und reviewed ist. Herdr zeigt dir den Lebenszyklus der
Prozesse, nicht die Qualität des Ergebnisses.

---

## 2. Stufenplan

### Stufe 0 — Phase 0 (Import), jetzt

**Ein Agent. Keine Parallelität.** Es gibt noch kein Schema, keine Schnitt-
stellen und keine Seams — alles, was parallel liefe, würde auf dasselbe
Ergebnis warten. Dazu ist die Export-Analyse entscheidungsintensiv und
braucht dich im Loop.

```
Tab "haushalt"
  Pane 1: Agent (Import)
  Pane 2: kein Agent — dotnet watch test
```

### Stufe 1 — Phase 1 (MVP), nach eingefrorenem Datenmodell

**Drei Agents.** Erst jetzt existieren saubere Trennlinien.

```
Tab "core"      Pane: Agent A — Core & Data (Schema-Eigentümer)
Tab "app"       Pane: Agent B — MAUI/UI
Tab "review"    Pane: Agent C — Review & Tests (anderes Modell)
Tab "ops"       Pane: kein Agent — Build, Test, adb, Logs
```

Agent A startet mit Vorlauf. Agent B beginnt erst, wenn `docs/core-api.md`
steht — gegen eine noch wandernde Schnittstelle zu bauen, produziert
Wegwerfarbeit.

**Keinen Lead-Agent.** Bei drei Agents bist du der Orchestrator. Eine
zusätzliche Koordinationsschicht fügt hier nur eine weitere Fehlerquelle ein.

### Stufe 2 — Phase 2 und später, Feature-parallel

Jetzt zahlt sich Parallelität aus, weil Budgets, Belegerkennung und
Bankimport vertikale Schnitte mit wenig Überlappung sind.

```
Tab "core"      Agent A — bleibt Schema-Eigentümer
Tab "feat-1"    Agent — Budget & Ampel
Tab "feat-2"    Agent — Belegscan
Tab "feat-3"    Agent — Bankimport (eigener Server-Teil)
Tab "review"    Agent C — Gate vor jedem Merge
Tab "ops"       kein Agent
```

Mehr als drei bis vier schreibende Agents gleichzeitig würde ich bei einem
Projekt dieser Größe nicht fahren. Der Engpass ist ab da nicht mehr die
Rechenzeit, sondern dein Review.

---

## 3. Initiale Prompts

Jeweils direkt in das Pane einfügen. Die Prompts sind bewusst **präzise bei
Ziel, Eigentum und Abnahme — und offen bei der Umsetzung.** Die offengelassenen
Stellen sind unten jeweils markiert.

### P0 — Import-Agent (Stufe 0)

```
Lies zuerst docs/briefing.md vollständig. Es ist die verbindliche Quelle für
Datenmodell, Invarianten und Guardrails. Bei Widerspruch zwischen Briefing und
diesem Prompt gilt das Briefing.

Auftrag: Phase 0 — den Excel-Export der Altapp (data/export.xlsx) vollständig
und verlustfrei in eine SQLite-Datenbank nach dem Schema aus Abschnitt 3 des
Briefings überführen.

Beginne damit, den Export zu verstehen, bevor du Code schreibst. Halte fest,
was du über Spalten, Datums- und Zahlenformate und die Abbildung von Konten,
Kategorien und Umbuchungen herausfindest, in docs/export-analyse.md. Wo eine
Spalte mehrdeutig ist, rate nicht: formuliere die Frage, schreib sie in
docs/offene-fragen.md und arbeite an etwas anderem weiter.

Fertig ist der Auftrag, wenn alles davon zutrifft:
- dotnet test ist grün, und jede Invariante aus Abschnitt 3 des Briefings hat
  mindestens einen Test
- der Import ist idempotent: zweimal ausgeführt entstehen keine Dubletten
- docs/abgleich.md weist aus: Anzahl Buchungen gesamt und je Jahr, Summe
  Einnahmen und Ausgaben je Jahr, Endsaldo je Konto
- jede nicht importierte Zeile steht mit Begründung im Fehlerprotokoll;
  stilles Überspringen gilt als Fehler

Offen gelassen: Wahl der Excel-Bibliothek, Aufbau des Mappings, Struktur der
Konsolen-App, Teststrategie im Detail.

Code und Kommentare auf Englisch. Kein MAUI-Projekt, keine UI, keine
Netzwerkaufrufe. Melde dich bei mir, bevor du eine Abhängigkeit aufnimmst, die
nicht im Briefing steht.
```

### P1-A — Core & Data (Stufe 1)

```
Lies docs/briefing.md und docs/export-analyse.md. Das Briefing ist die
verbindliche Quelle; bei Widerspruch gewinnt es gegen diesen Prompt.

Du besitzt src/Haushalt.Core, src/Haushalt.Data und tests/. Du bist der
einzige Agent, der EF-Migrations erzeugt. Parallel arbeiten ein UI-Agent und
ein Review-Agent in eigenen Worktrees.

Auftrag: das Domänenmodell und die Datenschicht für Phase 1 — Buchungen
anlegen, ändern, löschen; Umbuchungen; Konten und Kategorien verwalten;
Salden und Monatsauswertungen abfragen; Backup und Restore der Datei.

Deine erste Lieferung ist nicht Code, sondern docs/core-api.md: die
öffentliche Schnittstelle, gegen die der UI-Agent bauen wird. Veröffentliche
sie früh, auch unfertig, und markiere, was sich noch ändern kann — der
UI-Agent ist bis dahin blockiert. Ändert sich danach eine veröffentlichte
Signatur, trag die Änderung dort ein und sag dem UI-Agent über herdr Bescheid.

Anträge des UI-Agents stehen in docs/core-requests.md. Arbeite sie ab oder
lehn sie mit Begründung ab.

Fertig ist jeder Arbeitsschritt, wenn dotnet test grün ist und die geänderte
Logik getestet ist. Geldrechnung, Rundung, Saldenbildung und Zeitraum-
abgrenzung sind testpflichtig.

Offen gelassen: Schnitt der Services und Repositories, Query-Design,
Umsetzung von Backup und Restore.

Code und Kommentare auf Englisch. Kein Code außerhalb deines Eigentums.
```

### P1-B — App/UI (Stufe 1)

```
Lies docs/briefing.md und docs/core-api.md. Das Briefing ist die verbindliche
Quelle; bei Widerspruch gewinnt es gegen diesen Prompt.

Du besitzt ausschließlich src/Haushalt.App. Core und Data gehören einem
anderen Agent. Du darfst sie lesen, aber nicht ändern. Brauchst du dort etwas,
schreib den Antrag nach docs/core-requests.md, informier den Core-Agent über
herdr und arbeite währenddessen an etwas anderem weiter oder leg ein Interface
und eine Attrappe an.

Auftrag: die Android-Oberfläche für Phase 1 — Erfassung, Buchungsliste mit
Suche und Filter, Monatsübersicht mit Salden, Stammdatenpflege, Backup und
Restore.

Das härteste Abnahmekriterium ist die Erfassung: eine typische Ausgabe muss in
unter fünf Sekunden und mit höchstens drei Taps gebucht sein, mit der Tastatur
direkt auf dem Betragsfeld. Wenn dein Entwurf das nicht schafft, ist der
Entwurf falsch, nicht das Kriterium. Beschreib in docs/ui-entscheidungen.md
kurz, wie du auf den Weg gekommen bist.

Fertig ist jeder Bildschirm, wenn er auf einem echten Gerät bedienbar ist, der
Build durchläuft und keine Logik in der View liegt, die in ein ViewModel
gehört.

Offen gelassen: Navigationsstruktur, Layout, Umsetzung der Kategorieauswahl,
MVVM-Detailaufbau.

Code und Kommentare auf Englisch. Keine neuen Pakete ohne Rückfrage bei mir.
```

### P1-C — Review & Tests (Stufe 1, anderes Modell)

```
Lies docs/briefing.md. Es ist der Maßstab, gegen den du prüfst.

Du schreibst keinen Produktivcode. Du prüfst die Diffs der beiden anderen
Agents und schreibst Tests.

Vorgehen je Runde: hol dir den offenen Diff, prüf ihn gegen die Invarianten
und Guardrails des Briefings, und schreib das Ergebnis als Liste von Befunden,
jeder davon mit der Einstufung blockierend oder nicht blockierend.

Wo du einen Fehler behauptest, belege ihn mit einem fehlschlagenden Test
statt mit Prosa. Der Test ist dein Produkt, nicht die Erklärung.

Worauf du besonders achtest: Geldbeträge als double oder float; DateTime statt
DateOnly beim Buchungsdatum; EnsureCreated statt Migration; verschluckte
Exceptions; fehlende Filterung auf soft-gelöschte Zeilen; Rundung ohne Test;
Umbuchungen, die in Auswertungen doppelt zählen.

Nach drei Runden ohne Einigung mit dem jeweiligen Agent eskalierst du an mich,
statt weiter zu iterieren.

Lob ist kein Ergebnis. Wenn ein Diff sauber ist, genügt ein Satz.
```

### P2 — Feature-Agent (Stufe 2, Vorlage)

```
Lies docs/briefing.md und docs/core-api.md.

Du besitzt <VERZEICHNIS>. Schema und Core gehören dem Core-Agent; Änderungen
dort beantragst du in docs/core-requests.md.

Auftrag: <FEATURE in einem Satz, plus Verweis auf den Abschnitt im Briefing>.

Fertig ist das, wenn: <2 bis 4 überprüfbare Kriterien, keines davon eine
Meinung>.

Offen gelassen: <Umsetzungsweg>.

Arbeite in deinem Worktree und liefere als Pull Request. Nichts wird
gemerged, bevor der Review-Agent den Diff freigegeben hat.
```

---

## 4. Merge- und Koordinationsregeln

1. **Core vor App.** Agent A wird zuerst gemerged, Agent B rebased darauf.
2. **Migrations nur aus einem Worktree.** Siehe R3.
3. **Der Reviewer ist das Gate**, nicht die Nachbesprechung. Kein Merge ohne
   Freigabe.
4. **Fragen gehen in `docs/offene-fragen.md`**, nicht in eine Pane, die du
   gerade nicht ansiehst. Ein blockierter Agent, den niemand bemerkt, ist
   teurer als ein langsamer.
5. **Nach jedem gemergeten Feature:** Briefing aktualisieren, wenn sich eine
   Entscheidung geändert hat. Ein veraltetes Briefing vergiftet alle Agents
   gleichzeitig.

---

## 5. Erwartbare Fehlerbilder

| Symptom | Ursache | Gegenmittel |
|---|---|---|
| Kaputte Migrationshistorie | Zwei Agents erzeugen parallel Migrations | R3 durchsetzen |
| UI baut gegen Methoden, die es nicht gibt | `core-api.md` lief der Realität hinterher | Signaturänderung ist meldepflichtig |
| Review winkt alles durch | Reviewer läuft auf demselben Modell | anderes Modell, R5 |
| Agent meldet fertig, Build ist rot | "fertig" als Selbsteinschätzung | Abnahme immer an `dotnet test` binden |
| Zwei Agents lösen dieselbe Aufgabe | Eigentum war nicht exklusiv | Verzeichnisse im Prompt nennen |
| Stiller Stillstand | Agent wartet auf eine Antwort | Fragen in Datei, Status im Herdr-Sidebar prüfen |

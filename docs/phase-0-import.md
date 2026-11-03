# Phase 0 — Import und Datenabgleich: Abnahme

Abgenommen am 26.10.2026 von Tobias.

Abnahmetext laut `docs/briefing.md` Abschnitt 4:

- [x] **Summen und Salden stimmen mit der Altapp auf den Cent.**
  Einnahmen, Ausgaben und Endsaldo des Hauptkontos (Anfangssaldo 0) vom
  Auftraggeber gegen die Altapp bestätigt. Die Zahlen stehen nur im lokalen,
  nicht versionierten `docs/abgleich.md` (Finanzdaten, nicht ins Repo).
- [x] **Jede nicht importierbare Zeile steht mit Grund in einem Fehlerprotokoll,
  kein stilles Überspringen.** `data/import-fehler.csv` wird bei jedem Lauf
  geschrieben. Beim echten Export wurde keine Zeile abgelehnt. Die
  Vollständigkeit ist per Test abgesichert
  (`Every_rejected_row_is_logged_with_a_reason`).

Zusätzliche Kriterien aus dem Auftrag:

- [x] `dotnet test` grün (48 Tests), mindestens ein Test je Invariante aus Abschnitt 3.
- [x] Import idempotent: Ein zweiter Lauf erzeugt keine Dubletten.
- [x] `docs/abgleich.md` (lokal) mit Buchungen gesamt und je Jahr, Einnahmen/Ausgaben je Jahr und Endsaldo je Konto.

Entscheidungen zum Export: `docs/offene-fragen.md` (F1–F7, alle beantwortet).
Analyse des Exportformats: `docs/export-analyse.md`.

Mitzunehmen in Phase 1: Tags in der Schnellerfassung so schnell auswählbar
machen wie in der Altapp (F4).

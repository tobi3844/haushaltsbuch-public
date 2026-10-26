# Review Runde 1 — 26.10.2026

Reviewer: Agent C. Maßstab: `docs/briefing.md`. Tests liegen unter `tests/*/Review/`
auf `review/phase1`. Rote Tests sind der Beleg und werden grün, wenn der Befund behoben ist.

## core/phase-1 (de7a511), Basis master

Invarianten 1–5, Soft-Delete-Filter (Salden, Vorschläge, Tags, Kachelwahl, Zählung),
Transfers in Summary/Monatssummen/Liste und Monatsgrenzen per Test geprüft: sauber.

- **K1 — nicht blockierend.** `Money.TryParse`/`Money.TryToCents` werfen
  `OverflowException` statt `false` zu liefern, sobald `value * 100` den
  `decimal`-Bereich verlässt (ab 27 Ziffern). Erreichbar über das Suchfeld
  (`TransactionQueries.Filter`) und endet dort als „Unerwarteter Fehler“.
  Belege: `MoneyRobustnessTests` (3 rot),
  `ReviewRound1Tests.Search_with_overlong_digit_string_does_not_throw` (rot).

## feat/app (d56534b), Basis core/phase-1

`dotnet build src/Haushalt.App -f net10.0-android`: 0 Fehler, 0 Warnungen.
Bedienbarkeit auf dem Gerät kann ich nicht prüfen.

- **U1 — blockierend.** Geldlogik ohne Test (§5): `AccountEditViewModel.TryParseSigned`
  bestimmt das Vorzeichen des Anfangssaldos und damit jeden Saldo. `""` und `"-"`
  werden still zu 0. Kein Testprojekt kann den Code erreichen (`net10.0-android`),
  deshalb gibt es hier keinen roten Test. Das fehlende Testprojekt ist der Befund.
  Abhilfe: Antrag an Core für `Money.TryParseSigned` mit Tests, die App ruft das auf.
- **U2 — nicht blockierend.** `EntryViewModel.LookupPayeesAsync` läuft per
  `_ = …` ohne `RunAsync` und fängt nur `OperationCanceledException`. Jede andere
  Exception geht als nicht beobachtete Task-Exception verloren, entgegen dem
  Vertrag in `ViewModelBase` („never silently dropped“).
- **U3 — nicht blockierend.** Der Gesamtsaldo in der Übersicht ruft
  `GetBalancesAsync` ohne `includeArchived`. Ein archiviertes Konto mit Restsaldo
  verschwindet still aus der Summe. Entweder mitzählen oder in der UI ausweisen.
- **U4 — nicht blockierend.** Anteil in Prozent (`OverviewViewModel.Fill`) nutzt
  `Math.Round` mit Banker's Rounding, ohne Test. Betrifft nur die Anzeige, nicht die Beträge.

## Nachprüfung feat/app 8becb8d

- U1: offen, wartet auf Core-Antrag R2 (`Money.TryParseSigned`). Die Übergangslösung lehnt "-" jetzt ab, das leere Feld ist ausdrücklich 0.
- U2: behoben (`OnPayeeChanged` läuft über `RunAsync`).
- U3: behoben (archivierte Konten zählen; ein Restsaldo ungleich 0 wird ausgewiesen).
- U4: behoben (`MidpointRounding.AwayFromZero`), ohne Test, weil die App nicht testbar ist (siehe U1).

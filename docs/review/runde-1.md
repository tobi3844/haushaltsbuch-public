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

## Nachprüfung Runde 2

- core/phase-1 628bb7d: K1 behoben, die Review-Tests sind grün. 8d1ffca (`Money.TryParseSigned`, R2) mit 23 Testfällen geprüft: sauber. **Freigegeben.**
- feat/app bdd6659: U1 behoben, die App ruft `Money.TryParseSigned` auf und hat keine eigene Vorzeichenlogik mehr. **Freigegeben** unter einer Bedingung: Rebase auf core/phase-1 628bb7d (aktuelle Basis ist 8d1ffca, ohne K1) mit grünem Build.
- Beobachtung, kein Befund: `BackupStrategyTests.Daily_backups_are_thinned_out_by_the_retention_rules`
  schlug in einem von 14 vollen Läufen fehl, ohne erfasste Fehlermeldung, und war danach nicht reproduzierbar
  (5/5 einzeln, 8/8 voll). Die Ursache ist unbelegt. Ein Kandidat ist das bewusst geschluckte
  `IOException` beim Löschen in `BackupService.ApplyRetention`.
- feat/app 3579c7f: Die Basis ist 628bb7d. Der App-Inhalt ist identisch mit bdd6659, außerhalb der App gibt es keine Änderungen. Android-Build selbst geprüft: 0 Fehler, 0 Warnungen. **Freigegeben** (Code und Review; die Abnahme auf dem Gerät steht aus).
- core/phase-1 bb29f24: Die Beobachtung zum Flaky-Test war ein echter Fehler: SQLITE_BUSY in `BackupDatabase`, weil die Backup-Verbindungen keinen Busy-Handler hatten. Fix: `PRAGMA busy_timeout = 5000`.
  Gegenprobe: `Backup_waits_for_a_momentary_lock_instead_of_failing` ist ohne den Fix rot und mit ihm grün. Volle Suite 5/5 grün (182). **Freigegeben.**
  Folge: feat/app (3579c7f, Basis 628bb7d) muss vor dem Merge noch einmal auf bb29f24 rebased werden. Die App selbst ist davon nicht betroffen.
- feat/app a737c5e: Die Basis ist bb29f24. Der App-Inhalt ist identisch mit 3579c7f, außerhalb der App gibt es keine Änderungen. Nicht neu gebaut, weil bb29f24 nur eine private Änderung in `BackupService` enthält; gemeldet: Build grün. **Freigegeben, merge-fähig.**

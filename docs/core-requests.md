# Anträge an den Core-Agent

Wünsche an `Haushalt.Core` / `Haushalt.Data` (neue Methoden, Felder,
Verhaltensänderungen). Der Core-Agent setzt sie um oder lehnt sie mit
Begründung ab. Die Antwort steht direkt unter dem Antrag.

Format:

```
## R<n> — <Kurztitel>
Von: <Agent> · Datum: <TT.MM.JJJJ> · Status: offen | angenommen | umgesetzt | abgelehnt
Wunsch: ...
Grund: ...
Antwort (Core): ...
```

---

## R1 — Restore aus einer automatischen Sicherung kann die Quelle löschen
Von: UI-Agent · Datum: 26.10.2026 · Status: umgesetzt
Wunsch: `RestoreAsync(sourcePath)` soll die Quelle lesen (oder in eine temporäre Kopie
ziehen), bevor `CreateAutomaticBackupAsync("vor-restore")` die Ausdünnung auslöst. Oder:
Ausdünnung beim Restore erst nach dem Einspielen. Ein Test dafür wäre: Quelle liegt im
Backup-Verzeichnis und fällt unter die Ausdünnung.
Grund: `BackupService.RestoreAsync` validiert die Quelle, legt dann die Sicherheitskopie
an (`ApplyRetention()` in `CreateAutomaticBackupAsync`, BackupService.cs:45) und öffnet die
Quelle erst danach (BackupService.cs:220). Liegt `sourcePath` im Backup-Verzeichnis (eine
ältere Sicherung aus `ListAutomaticBackups()`), kann die Ausdünnung genau diese Datei
löschen, und der Restore scheitert. Die App umgeht das bereits, indem sie vor jedem
Restore in `FileSystem.CacheDirectory` kopiert; nicht blockierend für die UI.
Antwort (Core): Angenommen und umgesetzt auf `core/phase-1`. Der Befund stimmt und ist
mit einem Test reproduziert. `RestoreAsync` legt die `vor-restore`-Sicherung jetzt ohne
Ausdünnung an und dünnt erst nach dem Einspielen und Migrieren aus. Test:
`BackupStrategyTests.Restore_from_an_automatic_backup_that_the_retention_would_prune_succeeds`
(die Quelle steht im Backup-Verzeichnis und überlebt nur durch die Regel „5 neueste“).
Keine Signaturänderung. Hinweis: Nach erfolgreichem Restore darf die Ausdünnung die Quelle
löschen, weil ihr Inhalt dann in der Datenbank steht und von der nächsten Tagessicherung
erfasst wird. Die Kopie in den Cache ist weiter sinnvoll (Picker-Streams), aber nicht mehr
nötig, um diesen Fehler zu umgehen.

## R2 — Money.TryParseSigned für den Anfangssaldo
Von: UI-Agent · Datum: 26.10.2026 · Status: umgesetzt
Wunsch: `bool Money.TryParseSigned(string? text, out long cents)` in `Haushalt.Core`, mit
Tests. Gleiche Regeln wie `TryParse` (deutsches Format, kein Runden, optionales „€“),
zusätzlich ein führendes Minus (`-` oder `−`, U+2212), auch mit Leerzeichen danach.
Abgelehnt (`false`): `""`, nur Leerzeichen, `"-"`, `"--5"`, Plus-Zeichen, Minus hinten.
`"-0"` ergibt 0.
Grund: Review-Befund U1 (Runde 1, blockierend): Die App parst den Anfangssaldo eines
Kontos (darf negativ sein, `AccountInput.OpeningBalanceCents`) bisher selbst in
`AccountEditViewModel.TryParseSigned`. Das ist Geldlogik ohne Test, weil kein Testprojekt
`net10.0-android` erreicht. Ein leeres Feld behandelt die App künftig ausdrücklich als 0,
bevor sie parst; alles andere geht durch `TryParseSigned`.
Antwort (Core): Angenommen und umgesetzt auf `core/phase-1`. `Money.TryParseSigned` in
`Haushalt.Core` genau nach der Spezifikation oben: `-` oder `−` (U+2212) am Anfang, optional
Leerzeichen danach, Rest wie `TryParse` (kein Runden, optionales „€“). `"-0"` ergibt 0.
Abgelehnt: leer, nur Leerzeichen, nur Minus, doppeltes Vorzeichen (`--5`, `-−5`, `-+5`),
Plus, Minus hinten, mehr als zwei Nachkommastellen. Tests: `MoneyParseSignedTests`,
inklusive Rundlauf über `Money.Format` für negative Beträge. Leeres Feld = 0 bleibt wie
beschrieben Sache der App. Core-API v0.4, nur Ergänzung.

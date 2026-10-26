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

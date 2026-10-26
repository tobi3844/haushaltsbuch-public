# Core-API (Phase 1)

Öffentliche Schnittstelle von `Haushalt.Core` und `Haushalt.Data`, gegen die
`Haushalt.App` baut. Eigentümer: Core-Agent. Änderungswünsche als Antrag in
`docs/core-requests.md`.

**Status: v0.4 (26.10.2026), vollständig implementiert und getestet.** Kennzeichnung je Abschnitt:

- **[stabil]**: ändert sich nur mit Eintrag im Änderungsprotokoll unten und
  Nachricht an den UI-Agent.
- **[vorläufig]**: Form steht, Details (zusätzliche Felder, Parameter mit
  Default) können noch hinzukommen. Bestehender Aufrufcode bleibt gültig.
- **[offen]**: kann sich noch grundlegend ändern.

Implementierungsstand steht im Abschnitt „Stand“ am Ende.

---

## 1. Grundregeln [stabil]

- **Beträge** sind überall `long` in Cent und immer **> 0** (E3, E6). Die Richtung
  ergibt sich aus `TransactionKind`. Anzeige und Eingabe über `Money`
  (Abschnitt 3). Kein `double`/`float` in ViewModels.
- **Buchungsdatum** ist `DateOnly`. „Heute“ kommt aus `TimeProvider`
  (lokale Zeitzone des Geräts), nie aus `DateTime.Now` in der App.
- **Zeiträume** sind `Period` mit **inklusiven** Grenzen `From..To`.
- Alle Service-Methoden sind `async` und nehmen ein optionales
  `CancellationToken ct = default` (in den Signaturen unten weggelassen).
- Services sind **zustandslos und threadsicher**, als Singleton registriert.
  Jeder Aufruf öffnet einen eigenen, kurzlebigen `DbContext`. Zurückgegebene
  Objekte sind losgelöste Momentaufnahmen. Sie zu ändern hat keine Wirkung,
  Änderungen gehen nur über den Service.
- Soft-gelöschte Buchungen tauchen in **keiner** Abfrage, Summe oder in keinem
  Saldo auf.
- Die Namespaces sind `Haushalt.Core` (Typen, Interfaces) und `Haushalt.Data`
  (Implementierung, Registrierung). Die App programmiert gegen die
  Interfaces aus `Haushalt.Core`. Für Attrappen genügt Core.

## 2. Fehler [stabil]

| Exception (`Haushalt.Core`) | Wann | Inhalt |
|---|---|---|
| `DomainException` | Basisklasse aller fachlichen Fehler | `Message` (deutsch, anzeigbar) |
| `ValidationFailedException : DomainException` | Eingabe verletzt eine Regel/Invariante | `IReadOnlyList<string> Errors` (deutsch, anzeigbar) |
| `NotFoundException : DomainException` | Id existiert nicht (bzw. Buchung ist gelöscht) | `string Entity`, `long Id` |
| `InvalidBackupException : DomainException` | Restore-Datei unbrauchbar | `Message` mit Grund |

Andere Exceptions sind Programmierfehler bzw. I/O-Fehler und sollen nicht
fachlich behandelt werden.

## 3. Geld und Zeiträume (`Haushalt.Core`) [stabil]

```csharp
public static class Money
{
    decimal FromCents(long cents);                  // 1345 -> 13.45m
    long    ToCents(decimal value);                 // wirft bei > 2 Nachkommastellen, rundet nie
    bool    TryToCents(decimal value, out long cents);
    string  Format(long cents);                     // "1.234,56 €" (de-DE)
    bool    TryParse(string? text, out long cents); // NEU: "12", "12,5", "12,50", "1.234,56", "12.5" -> Cent
    bool    TryParseSigned(string? text, out long cents); // NEU 0.4: wie TryParse, plus optionales führendes "-"/"−"
}
```

`TryParse`: deutsches Format, Komma als Dezimaltrenner. Ein einzelner Punkt mit
1–2 Ziffern danach gilt ebenfalls als Dezimaltrenner. Tausenderpunkte werden
akzeptiert. Mehr als 2 Nachkommastellen, Vorzeichen, Buchstaben → `false`.
**Kein Runden.** Das Ergebnis kann 0 sein; ob 0 gültig ist, entscheidet der
Service (bei Buchungen: nein).

```csharp
public readonly record struct Period(DateOnly From, DateOnly To) // beide inklusiv
{
    static Period Month(int year, int month);
    static Period MonthOf(DateOnly day);
    static Period Year(int year);
    static Period Between(DateOnly from, DateOnly to); // wirft, wenn from > to
    bool   Contains(DateOnly day);
    Period PreviousMonth();  // nur sinnvoll für Monats-Perioden: Monat vor From
    Period NextMonth();      // Monat nach From
}
```

## 4. Eingabe- und Lesemodelle (`Haushalt.Core`)

### Eingaben [stabil]

```csharp
public sealed record AccountInput(
    string Name,
    AccountType Type = AccountType.Other,
    long OpeningBalanceCents = 0);          // darf negativ sein

public sealed record CategoryInput(
    string Name,
    CategoryKind Kind,
    string? Color = null,                   // "#RRGGBB" oder null
    string? Icon = null);                   // freier Bezeichner, Bedeutung legt die App fest

public sealed record TransactionInput(
    TransactionKind Kind,
    DateOnly BookedOn,
    long AmountCents,
    long AccountId,
    long? CounterAccountId = null,          // nur Transfer: Zielkonto
    long? CategoryId = null,                // nur Expense/Income, Pflicht
    string? Payee = null,
    string? Note = null,
    IReadOnlyList<string>? Tags = null)     // Tag-Namen; unbekannte werden angelegt
{
    static TransactionInput Expense(DateOnly bookedOn, long amountCents, long accountId, long categoryId);
    static TransactionInput Income (DateOnly bookedOn, long amountCents, long accountId, long categoryId);
    static TransactionInput Transfer(DateOnly bookedOn, long amountCents, long fromAccountId, long toAccountId);
}
```

Regeln beim Speichern (Verstoß → `ValidationFailedException`):

- Invarianten 1–4 aus dem Briefing.
- Expense/Income brauchen eine Kategorie (`CategoryId` Pflicht).
- Konto, Gegenkonto und Kategorie müssen existieren. **Archivierte** Konten
  oder Kategorien dürfen nicht neu verwendet werden. Beim Ändern einer
  Buchung, die schon ein archiviertes Konto oder eine archivierte Kategorie
  hat, darf die Zuordnung bleiben.
- `Note` und `Payee` werden **unverändert** gespeichert (F7, kein Trimmen).
  Nur `""` wird zu `null`.
- Tags: Namen werden getrimmt, leere verworfen, Dubletten zusammengefasst.
  Vorhandene Tags werden ohne Beachtung der Groß-/Kleinschreibung
  wiederverwendet.
- Konto- und Kategorienamen: getrimmt, nicht leer, eindeutig ohne Beachtung
  der Groß-/Kleinschreibung (Kategorien je `Kind`), archivierte eingeschlossen.

### Lesemodelle [vorläufig]

```csharp
// Stammdaten: die Entities Account / Category aus Haushalt.Core (Momentaufnahmen).

public sealed record TransactionItem(
    long Id, DateOnly BookedOn, TransactionKind Kind, long AmountCents,
    long AccountId, string AccountName,
    long? CounterAccountId, string? CounterAccountName,
    long? CategoryId, string? CategoryName, string? CategoryColor, string? CategoryIcon,
    string? Payee, string? Note, IReadOnlyList<string> Tags)
{
    // Vorzeichenbehafteter Betrag aus Sicht eines Kontos (für Listen mit Kontofilter):
    // Income +, Expense −, Transfer aus −, Transfer ein +, fremdes Konto 0.
    long SignedCentsFor(long accountId);
    // Ohne Kontosicht: Income +, Expense −, Transfer 0.
    long SignedCents { get; }
    TransactionInput ToInput();   // Ausgangspunkt für Bearbeiten
}

public sealed record AccountBalance(
    long AccountId, string Name, AccountType Type, bool IsArchived, int SortOrder, long BalanceCents);

public sealed record CategoryTotal(
    long CategoryId, string Name, string? Color, string? Icon, long AmountCents, int Count);

public sealed record PeriodSummary(
    Period Period, long IncomeCents, long ExpenseCents,
    IReadOnlyList<CategoryTotal> Expenses,  // absteigend nach Betrag
    IReadOnlyList<CategoryTotal> Incomes)   // absteigend nach Betrag
{
    long NetCents { get; }                  // Income − Expense
}

public sealed record MonthTotals(int Year, int Month, long IncomeCents, long ExpenseCents)
{
    long NetCents { get; }
    Period Period { get; }
}

public sealed record CategoryChoice(Category Category, int RecentUseCount, DateOnly? LastUsedOn);

public sealed record TagUsage(string Name, int UseCount);

public sealed record TransactionFilter
{
    Period? Period { get; init; }
    long? AccountId { get; init; }          // trifft Konto ODER Gegenkonto
    long? CategoryId { get; init; }
    TransactionKind? Kind { get; init; }
    string? Search { get; init; }           // siehe TransactionService.QueryAsync
    int Skip { get; init; }                 // Paging
    int? Take { get; init; }
}
```

## 5. Services (Interfaces in `Haushalt.Core`)

### IAccountService [stabil]

```csharp
Task<IReadOnlyList<Account>> ListAsync(bool includeArchived = false); // nach SortOrder, dann Name
Task<Account> GetAsync(long id);
Task<Account> CreateAsync(AccountInput input);       // ans Ende der Sortierung
Task<Account> UpdateAsync(long id, AccountInput input);
Task SetArchivedAsync(long id, bool archived);
Task ReorderAsync(IReadOnlyList<long> orderedIds);   // SortOrder = Position; fehlende Ids bleiben dahinter
Task DeleteAsync(long id);                           // nur ohne jede Buchung (auch gelöschte), sonst Validation → archivieren
Task<long?> GetDefaultAccountIdAsync();              // gesetztes Standardkonto, sonst erstes aktives; null wenn keins
Task SetDefaultAccountAsync(long id);
```

Ein archiviertes Standardkonto gilt als nicht gesetzt (Fallback greift).

### ICategoryService [stabil]

```csharp
Task<IReadOnlyList<Category>> ListAsync(CategoryKind? kind = null, bool includeArchived = false);
Task<Category> GetAsync(long id);
Task<Category> CreateAsync(CategoryInput input);
Task<Category> UpdateAsync(long id, CategoryInput input);  // Kind-Wechsel nur, wenn unbenutzt
Task SetArchivedAsync(long id, bool archived);
Task ReorderAsync(CategoryKind kind, IReadOnlyList<long> orderedIds);
Task DeleteAsync(long id);                                  // nur unbenutzt, sonst Validation
Task<IReadOnlyList<CategoryChoice>> GetChoicesForEntryAsync(CategoryKind kind); // [vorläufig]
```

`GetChoicesForEntryAsync` liefert alle aktiven Kategorien der Art für das
Kachelraster: zuerst die in den letzten 90 Tagen benutzten, sortiert nach
Häufigkeit, dann letzter Nutzung, danach der Rest nach `SortOrder`/Name.
Fenster und Gewichtung können sich noch ändern, die Signatur bleibt.

### ITransactionService [stabil, Suche vorläufig]

```csharp
Task<TransactionItem> GetAsync(long id);
Task<IReadOnlyList<TransactionItem>> QueryAsync(TransactionFilter filter); // BookedOn absteigend, dann Id absteigend
Task<int> CountAsync(TransactionFilter filter);                            // ignoriert Skip/Take
Task<TransactionItem> CreateAsync(TransactionInput input);
Task<TransactionItem> UpdateAsync(long id, TransactionInput input);       // ersetzt alle Felder inkl. Tags
Task DeleteAsync(long id);     // Soft-Delete
Task UndeleteAsync(long id);   // macht DeleteAsync rückgängig ("Rückgängig"-Snackbar)
Task<IReadOnlyList<TagUsage>> ListTagsAsync();                    // nach Nutzung absteigend
Task<IReadOnlyList<string>> SuggestPayeesAsync(string prefix, int max = 10);
```

Suche (`TransactionFilter.Search`): Teilstring in Notiz, Empfänger oder Tag,
Groß-/Kleinschreibung egal (bei Umlauten nur exakt, SQLite-Einschränkung).
Ist der Suchtext zusätzlich als Betrag lesbar (`Money.TryParse`), trifft er
auch Buchungen mit genau diesem Betrag („12,5“ → 12,50 €).

### IReportService [vorläufig]

```csharp
Task<IReadOnlyList<AccountBalance>> GetBalancesAsync(DateOnly? asOf = null, bool includeArchived = false);
Task<PeriodSummary> GetSummaryAsync(Period period, long? accountId = null);
Task<IReadOnlyList<MonthTotals>> GetMonthlyTotalsAsync(Period range, long? accountId = null); // je Monat in range, auch leere, absteigend
```

- Saldo = Invariante 5. `asOf` ist inklusiv. `null` heißt alle Buchungen.
- Summen in `PeriodSummary`/`MonthTotals` enthalten **nur Income/Expense**.
  Transfers zählen nie als Einnahme oder Ausgabe, auch nicht mit Kontofilter.
- Gesamtsaldo = Summe der `BalanceCents`; Transfers heben sich dabei auf.

### IBackupService [stabil]

```csharp
Task<string> CreateBackupAsync(string targetPath);          // konsistente Kopie (SQLite-Backup-API), gibt Pfad zurück
Task<string> CreateAutomaticBackupAsync(string reason);     // ins Backup-Verzeichnis, danach Ausdünnung
IReadOnlyList<BackupFile> ListAutomaticBackups();           // neueste zuerst
Task<BackupFile?> RunScheduledBackupAsync();                // NEU 0.3: tägliche Sicherung, null wenn nicht fällig/unverändert
Task<string> ExportBackupAsync(string targetPath);          // NEU 0.3: Sicherung zum Mitnehmen, merkt sich Zeitpunkt + Inhalt
Task<BackupStatus> GetStatusAsync();                        // NEU 0.3
Task<RestoreResult> RestoreAsync(string sourcePath);        // prüft, sichert vorher automatisch, spielt ein, migriert
Task ExportCsvAsync(Stream target, Period? period = null);  // UTF-8 mit BOM, ';', de-DE-Zahlen

public sealed record BackupFile(string Path, DateTime CreatedAtUtc, long SizeBytes)
{
    string Reason { get; init; }   // NEU 0.3: "taeglich", "vor-restore", ...
}
public sealed record BackupStatus(                           // NEU 0.3
    BackupFile? LatestAutomatic, int AutomaticCount, long AutomaticBytes,
    DateTime? LastExportUtc, bool ExportRecommended, string SuggestedExportFileName);
public sealed record RestoreResult(string SafetyBackupPath, int TransactionCount);
```

Restore lehnt mit `InvalidBackupException` ab: keine SQLite-Datei,
Integritätsprüfung fehlgeschlagen, keine Haushalt-Datenbank, Migrationen einer
**neueren** App-Version. Ältere Stände werden nach dem Einspielen migriert.
Nach einem Restore muss die App alle Ansichten neu laden. Während des Restores
darf die App keine anderen Service-Aufrufe absetzen.

Android: Für Dateiauswahl/Teilen die Datei aus dem Picker-Stream zuerst in
`FileSystem.CacheDirectory` kopieren und den Pfad übergeben. Stream-Overloads
können auf Antrag dazukommen.

#### Backup-Strategie [stabil]

Zwei Ebenen, weil automatische Backups auf dem Gerät liegen und mit ihm
verloren gehen (Deinstallation, Defekt, Verlust):

1. **Automatisch auf dem Gerät** (Schutz vor Bedienfehlern, kaputten Restores):
   - **Täglich:** Die App ruft `RunScheduledBackupAsync()` beim Start (nach
     `MigrateAsync`) und bei Rückkehr in den Vordergrund auf. Es gibt höchstens
     eine Tagessicherung pro lokalem Kalendertag. Ist der Inhalt byte-gleich
     mit der neuesten Sicherung, wird keine angelegt. Der Aufruf ist billig
     und darf im Hintergrund laufen.
   - **Vor destruktiven Aktionen:** Restore sichert selbst (`vor-restore`).
     Für künftige destruktive Aktionen gilt dasselbe mit Grund `vor-…`.
   - **Ausdünnung** (`BackupRetention`, nach jeder automatischen Sicherung):
     die 5 neuesten immer, je Tag die neueste der letzten 14 Tage, je Monat
     die neueste der letzten 12 Monate, je Jahr die neueste für immer und
     `vor-…`-Sicherungen 90 Tage. Bei ~2 MB je Datei bleibt das unter ~60 MB.
2. **Export vom Gerät weg** (Schutz vor Geräteverlust, Voraussetzung für die
   Phase-1-Abnahme „Restore auf frisch installiertem Gerät“):
   - Die App bietet „Backup exportieren“: `ExportBackupAsync(Path.Combine(
     FileSystem.CacheDirectory, status.SuggestedExportFileName))`, dann die
     Datei über den Teilen-Dialog oder die Dateiauswahl an einen Ort außerhalb
     der App geben (PC, USB, Nextcloud-Ordner usw.). Netzwerk macht nur das
     Zielprogramm, nie die App.
   - `GetStatusAsync().ExportRecommended` ist `true`, wenn Daten da sind und
     noch nie exportiert wurde, oder wenn der letzte Export älter als 14 Tage
     ist und sich die Daten seitdem geändert haben. Die Übersicht soll dann
     einen Hinweis zeigen.
   - Der Exportzeitpunkt wird beim Erzeugen der Datei gespeichert. Ob das
     Teilen danach geklappt hat, kann die App nicht sicher wissen.
   - Phase 3 ersetzt den manuellen Export durch ein automatisches Backup auf
     den Heimserver.

Hinweis für die App: Android-Auto-Backup (`android:allowBackup`) würde
`AppDataDirectory` in die Google-Cloud kopieren. Ob das gewollt ist, entscheidet
Tobias (Briefing: keine Cloud). Die Strategie oben setzt es nicht voraus.

## 6. Einrichtung (`Haushalt.Data`) [vorläufig]

```csharp
// MauiProgram.cs
builder.Services.AddHaushaltData(
    databasePath:    Path.Combine(FileSystem.AppDataDirectory, "haushalt.db"),
    backupDirectory: Path.Combine(FileSystem.AppDataDirectory, "backups"));

// beim App-Start, vor dem ersten Service-Aufruf:
await app.Services.GetRequiredService<HaushaltDatabase>().MigrateAsync();
// danach, zusätzlich bei jeder Rückkehr in den Vordergrund. Darf die UI nicht blockieren,
// Fehler aber nicht verschlucken (anzeigen bzw. protokollieren):
await app.Services.GetRequiredService<IBackupService>().RunScheduledBackupAsync();
```

Registriert: `HaushaltDatabase`, `IAccountService`, `ICategoryService`,
`ITransactionService`, `IReportService`, `IBackupService` (Singletons) und
`TimeProvider.System`, falls nicht bereits registriert. Keine neue
NuGet-Abhängigkeit in der App außer dem Projektverweis auf `Haushalt.Data`.

## 7. Bewusst nicht in Phase 1

Budgets, wiederkehrende Buchungen, Splitbuchungen, Unterkategorien (das Feld
`ParentId` existiert, wird aber von keinem Service gesetzt), Zusammenlegen von
Kategorien (läuft über `mapping.json` beim Import), „Alle Daten löschen“.

---

## Stand

| Teil | Status |
|---|---|
| Abschnitte 1–6 | implementiert in `Haushalt.Core` / `Haushalt.Data`, Tests in `tests/Haushalt.Core.Tests` und `tests/Haushalt.Data.Tests` |
| Gegenprobe Echtdaten | Salden und Jahressummen auf einer Kopie von `data/haushalt.db` stimmen auf den Cent mit `docs/abgleich.md` |

Präzisierungen aus der Implementierung (keine Signaturänderung):

- `GetSummaryAsync`: Einnahmen/Ausgaben ohne Kategorie (von den Services nicht
  erzeugbar, nur durch Fremddaten möglich) erscheinen als
  `CategoryTotal` mit `CategoryId == ReportService.UncategorizedId` (0) und
  Name „Ohne Kategorie“, damit die Summen nie still Zeilen verlieren.
- `GetMonthlyTotalsAsync`: Liefert jeden Monat, den `range` berührt. Gezählt
  werden nur Tage innerhalb von `range`.
- `ReorderAsync`: Doppelte Id → `ValidationFailedException`, unbekannte Id →
  `NotFoundException`. Bei Kategorien führt eine Id anderer Art zu einer
  Validation-Exception.
- `CategoryInput.Color` wird als `#RRGGBB` in Großbuchstaben gespeichert.
- Automatische Backups heißen `haushalt-<yyyyMMdd-HHmmss UTC>-<grund>[_n].db`
  und werden nach der Backup-Strategie (Abschnitt 5) ausgedünnt.
- CSV-Spalten: `Datum;Art;Betrag;Konto;Gegenkonto;Kategorie;Tags;Empfänger;Notiz`,
  Datum `TT.MM.JJJJ`, Art `Ausgabe|Einnahme|Umbuchung`, Betrag positiv mit
  Dezimalkomma ohne Tausenderpunkt, Tags mit `, ` getrennt, aufsteigend nach
  Datum, Zeilenende CRLF.
- `HaushaltDatabase` bekommt den `TimeProvider` aus DI. Wer vorher einen eigenen
  `TimeProvider` registriert (Tests), überschreibt `TimeProvider.System`.

## Änderungsprotokoll

| Datum | Version | Änderung |
|---|---|---|
| 26.10.2026 | 0.1 | Erster Entwurf |
| 26.10.2026 | 0.2 | Implementiert. Nur Präzisierungen (siehe „Stand“), keine Signaturänderung gegenüber 0.1 |
| 26.10.2026 | 0.3 | Backup-Strategie: `RunScheduledBackupAsync`, `ExportBackupAsync`, `GetStatusAsync`, `BackupStatus`, `BackupFile.Reason`, Ausdünnung. Nur Ergänzungen, bestehende Aufrufe bleiben gültig |
| 26.10.2026 | 0.4 | `Money.TryParseSigned` (R2): ein führendes `-` oder `−` (U+2212), optional mit Leerzeichen danach, sonst wie `TryParse`. Für den Anfangssaldo. Nur Ergänzung |

# Haushaltsbuch-App — Briefing für Claude Code

Stand: 09.09.2026 · Auftraggeber/Entwickler: Tobias · Ziel: Ablöse der bisher genutzten Abo-App durch eine
eigene, lokal laufende App ohne Abo.

---

## 0. Ziel und Rahmen

**Primärziel Phase 1:** Eine App, die die bestehende App vollständig ersetzt —
inklusive der kompletten Historie aus dem Excel-Export. Danach kann das Abo
gekündigt werden.

**Sekundärziel:** Ein sauberes Datenmodell und ein Repo, das später ohne
Umbau um Budgets, Auswertungen, Sync und eigene Features erweitert werden kann.

**Nicht-Ziele:**
- Keine Veröffentlichung im Play Store (Sideload einer signierten APK genügt).
- Keine Bankanbindung / kein FinTS / kein Kontoabruf.
- Keine Cloud, kein Account, keine Registrierung.
- Kein iOS.

---

## 1. Funktionsumfang der abzulösenden App (Referenz)

Recherchiert aus der Store-Beschreibung. Das ist die Messlatte, nicht die
Wunschliste — vieles davon wird nicht gebraucht.

| Funktion | Beschreibung | Für uns relevant |
|---|---|---|
| Schnellerfassung | Buchung mit wenigen Taps anlegen | **Ja — Kernfunktion** |
| Konten / "doppelte Buchführung" | Buchungen sind Konten/Vermögenswerten zugeordnet | **Ja** |
| Kategorien | Vorlagen + eigene Kategorien, freie Farbwahl | **Ja** |
| Saldo & Diagramme | Automatischer Kontostand, grafische Ausgabenverteilung | **Ja** |
| Berichte | Auswertung je Zeitraum und Kategorie, Sortierung nach Datum/Betrag | **Ja** |
| Budget | Gesamt- bzw. Wochen-/Monats-/Jahresbudget mit Prognose | Ja, Phase 2 |
| Erinnerungen | Erinnerung an wiederkehrende Zahlungen (Miete, Kredit, Karten) | Ja, Phase 2 |
| Backup/Restore | Export per Datei/E-Mail, automatisches Backup | **Ja** |
| Multi-Währung | Fremdwährungen mit Live-Wechselkursen | Nein (EUR reicht) |
| Werbung / In-App-Käufe | Grund für das Abo | Entfällt |

---

## 2. Fixierte Entscheidungen

Diese Punkte sind entschieden. Claude Code soll sie nicht neu aufrollen,
sondern umsetzen. Abweichungen nur nach Rückfrage.

**E1 — Stack: .NET MAUI (.NET 9 oder aktueller), Target Android.**
Begründung: C# ist die Produktivsprache des Entwicklers; Wartbarkeit über
Jahre schlägt kurzfristige UI-Eleganz. Entwicklung auf Windows 11.

**E2 — Persistenz: lokale SQLite-Datei, EF Core + Microsoft.Data.Sqlite,
Migrations werden beim App-Start angewandt.** Kein Server, keine Netzwerk-
zugriffe in Phase 1 und 2.

**E3 — Beträge sind `long` in Cent.** Niemals `double`, niemals `float`.
Nach außen (UI, Export) als `decimal` mit zwei Nachkommastellen. EF-Value-
Converter oder explizite Mapping-Schicht.

**E4 — Datum ist `DateOnly` (Buchungsdatum), keine Uhrzeit, keine Zeitzone.**
Technische Zeitstempel (`created_at`, `updated_at`) sind UTC.

**E5 — Offline-first.** Die App muss ohne Netz und ohne Server voll
funktionsfähig sein. Das gilt dauerhaft, auch nach einem späteren Sync-Feature.

**E6 — Beträge werden immer positiv gespeichert.** Das Vorzeichen ergibt sich
aus `kind` (`expense`, `income`, `transfer`). Diese Invariante wird durch
Tests abgesichert.

**E7 — Der Excel-Import läuft NICHT auf dem Handy.** Separates Konsolen-
Projekt auf dem PC liest den Export und erzeugt die fertige SQLite-Datei.
Die App bekommt lediglich eine Restore-Funktion für eine `.db`-Datei.

**E8 — Sprache der App: Deutsch.** Code, Kommentare und Commit-Messages:
Englisch. Fachbegriffe im Code englisch (`Transaction`, nicht `Buchung`).

---

## 3. Datenmodell

Zielbild als SQLite-DDL. EF Core Code-First, aber das Schema soll dem hier
entsprechen.

```sql
CREATE TABLE accounts (
  id                    INTEGER PRIMARY KEY,
  name                  TEXT    NOT NULL,
  type                  TEXT    NOT NULL,  -- cash | bank | card | savings | other
  currency              TEXT    NOT NULL DEFAULT 'EUR',
  opening_balance_cents INTEGER NOT NULL DEFAULT 0,
  sort_order            INTEGER NOT NULL DEFAULT 0,
  is_archived           INTEGER NOT NULL DEFAULT 0,
  created_at            TEXT    NOT NULL,
  updated_at            TEXT    NOT NULL
);

CREATE TABLE categories (
  id          INTEGER PRIMARY KEY,
  parent_id   INTEGER NULL REFERENCES categories(id),
  name        TEXT    NOT NULL,
  kind        TEXT    NOT NULL,          -- expense | income
  color       TEXT    NULL,              -- #RRGGBB
  icon        TEXT    NULL,
  sort_order  INTEGER NOT NULL DEFAULT 0,
  is_archived INTEGER NOT NULL DEFAULT 0,
  created_at  TEXT    NOT NULL,
  updated_at  TEXT    NOT NULL
);

CREATE TABLE transactions (
  id                 INTEGER PRIMARY KEY,
  booked_on          TEXT    NOT NULL,   -- YYYY-MM-DD
  kind               TEXT    NOT NULL,   -- expense | income | transfer
  amount_cents       INTEGER NOT NULL CHECK (amount_cents > 0),
  account_id         INTEGER NOT NULL REFERENCES accounts(id),
  counter_account_id INTEGER NULL REFERENCES accounts(id),  -- nur bei transfer
  category_id        INTEGER NULL REFERENCES categories(id), -- NULL bei transfer
  payee              TEXT    NULL,       -- Händler/Empfänger, für Autocomplete
  note               TEXT    NULL,
  external_id        TEXT    NULL,       -- Idempotenz beim Import
  created_at         TEXT    NOT NULL,
  updated_at         TEXT    NOT NULL,
  deleted_at         TEXT    NULL        -- Soft-Delete, Vorbereitung für Sync
);

CREATE INDEX ix_tx_booked_on   ON transactions(booked_on);
CREATE INDEX ix_tx_account     ON transactions(account_id, booked_on);
CREATE INDEX ix_tx_category    ON transactions(category_id, booked_on);
CREATE UNIQUE INDEX ux_tx_ext  ON transactions(external_id) WHERE external_id IS NOT NULL;

CREATE TABLE tags (
  id   INTEGER PRIMARY KEY,
  name TEXT NOT NULL UNIQUE
);

CREATE TABLE transaction_tags (
  transaction_id INTEGER NOT NULL REFERENCES transactions(id) ON DELETE CASCADE,
  tag_id         INTEGER NOT NULL REFERENCES tags(id) ON DELETE CASCADE,
  PRIMARY KEY (transaction_id, tag_id)
);

CREATE TABLE budgets (            -- Phase 2
  id           INTEGER PRIMARY KEY,
  category_id  INTEGER NULL REFERENCES categories(id),  -- NULL = Gesamtbudget
  period       TEXT    NOT NULL,  -- weekly | monthly | yearly
  amount_cents INTEGER NOT NULL,
  valid_from   TEXT    NOT NULL,
  valid_to     TEXT    NULL,
  rollover     INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE recurring_rules (    -- Phase 2
  id             INTEGER PRIMARY KEY,
  template_json  TEXT    NOT NULL, -- Buchungsvorlage
  interval_unit  TEXT    NOT NULL, -- day | week | month | year
  interval_count INTEGER NOT NULL DEFAULT 1,
  next_due_on    TEXT    NOT NULL,
  end_on         TEXT    NULL,
  mode           TEXT    NOT NULL  -- reminder | autopost
);

CREATE TABLE settings (
  key   TEXT PRIMARY KEY,
  value TEXT NOT NULL
);
```

**Invarianten (als Unit-Tests umsetzen):**
1. `amount_cents > 0` immer.
2. `kind = 'transfer'` ⇒ `counter_account_id` gesetzt, `category_id` NULL,
   `counter_account_id != account_id`.
3. `kind IN ('expense','income')` ⇒ `counter_account_id` NULL.
4. Kategorie-`kind` passt zum Transaktions-`kind`.
5. Saldo eines Kontos = `opening_balance` + Σ income − Σ expense
   + Σ eingehende Transfers − Σ ausgehende Transfers, jeweils ohne
   soft-gelöschte Zeilen.

**Bewusst verschoben:** Splitbuchungen (eine Buchung auf mehrere Kategorien).
Falls sie später kommen, über eine Tabelle `transaction_splits`, während
`transactions` die Summe behält. Schema jetzt nicht dafür verbiegen.

---

## 4. Phasenplan

### Phase 0 — Import und Datenabgleich

Vor jeder UI-Zeile. Ohne saubere Historie ist die App keine Ablöse.

1. Excel-Export der Altapp analysieren: Spalten, Datumsformat, Dezimal-
   trennzeichen, wie Konten/Transfers/Kategorien abgebildet sind.
2. Konsolenprojekt `Haushalt.Import`: liest `.xlsx` (ClosedXML), mappt auf das
   Schema, schreibt `haushalt.db`.
3. Konten und Kategorien werden aus den Daten abgeleitet, Mapping-Tabelle als
   editierbares JSON daneben (Umbenennungen, Zusammenlegungen).
4. Abgleichbericht: Anzahl Buchungen, Summe Einnahmen/Ausgaben je Jahr und je
   Kategorie, Endsaldo je Konto.

**Abnahme:** Summen und Salden stimmen mit der Altapp auf den Cent. Jede nicht
importierbare Zeile steht mit Grund in einem Fehlerprotokoll — kein stilles
Überspringen.

### Phase 1 — MVP, die Ablöse

- Erfassungsmaske: Ziffernblock zuerst, dann Kategorie aus Kachelraster
  (zuletzt/häufig verwendet oben), Datum = heute, Konto = Standardkonto.
  **Zielwert: Buchung in unter 5 Sekunden und maximal 3 Taps.**
- Buchungsliste: nach Monat gruppiert, Suche über Betrag/Notiz/Empfänger,
  Filter nach Konto und Kategorie, Bearbeiten und Löschen per Wischgeste.
- Übersicht: Saldo je Konto, Summe Einnahmen/Ausgaben des laufenden Monats,
  Top-Kategorien als Liste mit Balken (noch kein Chart-Framework).
- Stammdaten: Konten und Kategorien anlegen, umbenennen, archivieren, sortieren.
- Backup/Restore: `.db`-Datei exportieren und einlesen, plus CSV-Export.
- Transfers zwischen Konten.

**Abnahme:** Historie importiert, vier Wochen Parallelbetrieb mit der Altapp
ohne Abweichung, Restore einer Backup-Datei auf einem frisch installierten
Gerät funktioniert. Erst dann Abo kündigen.

### Phase 2 — Komfort

Budgets je Kategorie mit Fortschrittsanzeige · wiederkehrende Buchungen
(Erinnerung oder automatische Buchung) · lokale Benachrichtigungen ·
Auswertungen mit Charts (LiveCharts2) · Jahresvergleich · Belegfoto ·
Splitbuchungen · Tags.

### Phase 3 — Umgebung

Automatisches Backup auf den heimischen Server (Proxmox, per Tailscale) ·
optionaler Sync über eine eigene kleine API, sofern Multi-Device je gebraucht
wird · CSV-Import von Bankauszügen · Homescreen-Widget für die Schnellerfassung.

### Phase 4 — Eigene Features (Ideenspeicher, nicht eingeplant)

Trennung betrieblich/privat inklusive Vorsteuer-Kennzeichen und Export für den
Steuerberater · Verknüpfung mit Energie-/PV-Daten aus Home Assistant ·
Prognose der Fixkosten · Preisvergleich wiederkehrender Einkäufe.

---

## 5. Guardrails für Claude Code

- **Reihenfolge:** Domänenmodell und Tests zuerst, dann Persistenz, dann UI.
  Keine UI-Arbeit, solange die Saldenberechnung nicht getestet ist.
- **Keine Abhängigkeit ohne Rückfrage.** Erlaubt sind: EF Core,
  `Microsoft.Data.Sqlite`, `CommunityToolkit.Mvvm`, `ClosedXML` (nur im
  Importer), `xunit`. Alles Weitere vorher begründen.
- **Jede Schemaänderung ist eine EF-Migration.** Kein `EnsureCreated`, kein
  Löschen und Neuanlegen der Datenbank.
- **Keine Netzwerkaufrufe** in Phase 1 und 2. Keine Analytics, keine Crash-
  Reporter, keine Werbe-SDKs — dauerhaft.
- **Geldlogik ist testpflichtig.** Rundung, Salden, Transfers, Zeitraum-
  abgrenzung. Mindestens ein Test pro Invariante aus Abschnitt 3.
- **Destruktive Aktionen** (Restore, Import, Löschen aller Daten) legen vorher
  automatisch ein Backup an.
- **Keine Teilstände als fertig melden.** Am Ende jeder Phase steht der
  Abnahmetext aus Abschnitt 4, abgehakt oder mit Begründung offen.
- **Auf Rückfragen bestehen**, wenn im Excel-Export etwas mehrdeutig ist —
  raten ist hier teurer als nachfragen.

---

## 6. Repo-Setup

```
haushaltsbuch/
  docs/
    briefing.md              # dieses Dokument
    phase-0-import.md
    phase-1-mvp.md
    datenmodell.md
  src/
    Haushalt.Core/           # Domäne, Berechnungen, keine Abhängigkeiten
    Haushalt.Data/           # EF Core, Migrations, Repositories
    Haushalt.Import/         # Konsolenprojekt, Excel -> SQLite
    Haushalt.App/            # MAUI, Android
  tests/
    Haushalt.Core.Tests/
    Haushalt.Import.Tests/
  CLAUDE.md
```

**Inhalt von `CLAUDE.md`:** Abschnitte 2 (Entscheidungen), 3 (Invarianten) und
5 (Guardrails) dieses Dokuments in Kurzform, plus die Build-Befehle:

```
dotnet build
dotnet test
dotnet build src/Haushalt.App -t:Run -f net10.0-android
dotnet publish src/Haushalt.App -f net10.0-android -c Release
```

Keystore einmalig erzeugen und sichern — ohne denselben Schlüssel lässt sich
später kein Update über die installierte App legen.

---

## 7. Offene Punkte vor dem Start

1. Excel-Export der Altapp liegt vor und ist analysiert (blockiert Phase 0).
2. Enthält der Export Transfers zwischen Konten, oder tauchen die als Paar aus
   Ausgabe und Einnahme auf?
3. Wie viele Konten und Kategorien sind tatsächlich in Verwendung?
4. Gibt es Buchungen vor dem ersten App-Datum, die nachgepflegt werden müssen?

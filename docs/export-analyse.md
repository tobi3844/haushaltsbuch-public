# Analyse des Excel-Exports der Altapp

Quelle: `data/export.xlsx` (Stand 26.10.2026), Export der bisher genutzten Abo-App.

Untersucht direkt auf XML-Ebene (Zelltypen, Stile, Rohwerte), nicht über eine
Excel-Ansicht, damit Formatierung keine Werte verschleiert.

Echte Beträge, Daten, Zeilenzahlen und Kategorie-Namen stehen nicht in dieser
Datei (nur lokal im Abgleichbericht, nicht versioniert).

## Aufbau

Drei Blätter, jeweils gleich aufgebaut:

| Zeile | Inhalt |
|---|---|
| 1 | Titel (`Ausgaben Liste`, `Einkommen Liste`, `Überweisung Liste`) |
| 2 | Spaltenüberschriften |
| ab 3 | Datenzeilen, absteigend nach Datum sortiert |

| Blatt | Datenzeilen | Zeitraum |
|---|---|---|
| Ausgaben | `<Anzahl>` | 2022 – 2026 |
| Einnahmen | `<Anzahl>` | 2022 – 2026 |
| Überweisungen | 0 | – |

## Spalten: Ausgaben und Einnahmen

| # | Überschrift | Zelltyp | Befund | Ziel im Schema |
|---|---|---|---|---|
| A | Datum und Uhrzeit | Zahl, Format 14 (Datum) | Excel-Seriennummer (1900-System). In **keiner** Zeile ein Uhrzeitanteil. | `transactions.booked_on` |
| B | Kategorie | Text | Ausgaben und Einnahmen haben getrennte Kategorien, keine Überschneidung zwischen den Blättern. Keine Hierarchie erkennbar (ein Name mit `/` ist ein einzelner Name). Keine Leerzeichen am Rand. | `categories` (kind aus dem Blatt) |
| C | Konto | Text | In allen Zeilen `Startseite` → siehe offene Fragen F1. | `accounts.name` |
| D | Betrag in Kontowährung | Zahl, Format 2 (`0.00`) | Immer > 0. Rohwerte haben nie mehr als 2 Nachkommastellen, keine Exponentialschreibweise. | `amount_cents` |
| E | Kontowährung | Text | Immer `EUR`. | `accounts.currency` |
| F | Transaktionsbetrag in Transaktionswährung | Text | Immer leer. | – (Prüfung: muss leer sein) |
| G | Transaktionswährung | Text | Immer leer. | – (Prüfung: muss leer sein) |
| H | Tags | Text | Nur Ausgaben: wenige Zeilen mit Tag, wenige verschiedene Werte, nie mehrere Tags pro Zelle (kein `,`/`;`). | `tags` + `transaction_tags` |
| I | Kommentar | Text | Teils leer. Einige Zeilen mit Leerzeichen am Rand, einzelne mit Zeilenumbruch. | `transactions.note` (unverändert) |

Das Vorzeichen steckt im Blatt, nicht im Betrag: Ausgaben → `expense`,
Einnahmen → `income`. Das passt direkt zu E6.

## Spalten: Überweisungen

`Datum und Uhrzeit | Ausgehend | Eingehend | Betrag in ausgehender Währung |
Ausgehende Währung | Betrag in eingehender Währung | Eingehende Währung |
Kommentar`. Das Blatt enthält keine Datenzeilen. Der Importer bildet es
trotzdem ab (`kind = transfer`, Ausgehend → `account_id`, Eingehend →
`counter_account_id`). Unterschiedliche Beträge oder Währungen auf beiden
Seiten landen im Fehlerprotokoll.

## Formate

- **Datum:** Excel-Seriennummer, umgerechnet per `DateTime.FromOADate`, nur der
  Datumsteil wird verwendet. Sollte ein künftiger Export einen Uhrzeitanteil
  enthalten, wird die Zeile importiert und die Uhrzeit im Fehlerprotokoll als
  Warnung vermerkt.
- **Beträge:** intern als Gleitkommazahl gespeichert, Rohtext aber immer mit
  höchstens zwei Nachkommastellen. Umrechnung über `decimal` auf den Rohtext,
  niemals über `double`. Werte mit mehr als zwei Nachkommastellen werden nicht
  gerundet, sondern abgelehnt.
- **Dezimaltrennzeichen:** im XML immer `.` (Excel-intern, unabhängig vom
  Gebietsschema).

## Was der Export nicht enthält

- Kein Anfangssaldo der Konten (→ F2).
- Keine Farben, Icons oder Sortierung der Kategorien, keine Unterkategorien.
- Keine Erfassungszeitpunkte (`created_at` wird beim Import gesetzt).
- Keine eindeutige Zeilen-ID → `external_id` wird aus dem Inhalt abgeleitet
  (siehe unten).
- Keine Empfänger-Spalte; Händlernamen stehen teils im Kommentar oder als Tag
  (→ F4). `payee` bleibt leer.

## Dubletten

Einige Gruppen inhaltlich identischer Ausgaben-Zeilen (gleiches Datum, gleiche
Kategorie, gleicher Betrag, gleicher Kommentar), 2 bis 3 Zeilen pro Gruppe,
alle im Blatt Ausgaben. Sie werden alle importiert, damit die Summen der
Altapp erhalten bleiben (→ F3).

## Ableitung der `external_id` (Idempotenz)

`xlsx:<kind>:<sha256(Datum|Kategorie|Konto|Betrag|Währung|Tags|Kommentar)[0..16]>:<n>`

`n` ist die laufende Nummer innerhalb inhaltlich identischer Zeilen (1, 2, 3).
Damit sind auch echte Doppelbuchungen eindeutig. Ein erneuter Import desselben
oder eines späteren, erweiterten Exports erzeugt keine Dubletten. Eine in der
Altapp **geänderte** Buchung hätte eine neue ID und würde zusätzlich importiert.
Das ist für die einmalige Ablöse akzeptabel. Der Abgleichbericht würde es über
die Summen sofort zeigen.

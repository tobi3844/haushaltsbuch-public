# Fragen zum Export (Phase 0) — beantwortet

Alle Fragen sind am 26.10.2026 von Tobias beantwortet. Die Entscheidungen
gelten für den Import und als Vorgabe für die folgenden Phasen.

Echte Beträge, Daten, Kategorie- und Tag-Namen stehen nicht in dieser Datei
(nur lokal im Abgleichbericht, nicht versioniert).

## F1 — Konto "Startseite"

Die Altapp unterstützt mehrere Konten, genutzt wurde aber immer nur eines. Die
Altapp hat es "Startseite" genannt.

**Entscheidung:** Ein Konto mit dem Namen **Hauptkonto**. Umgesetzt in
`data/mapping.json` (`source: Startseite → name: Hauptkonto`). Der Typ bleibt
`other`, weil er nicht festgelegt wurde.

## F2 — Anfangssaldo

**Entscheidung:** Der Anfangssaldo ist **0**. Der Endsaldo (`<Betrag>`) ist damit korrekt.

## F3 — Gruppen identischer Ausgaben

**Entscheidung:** Das sind echte Mehrfachkäufe. Alle Zeilen der Gruppen werden
importiert, jede bekommt eine eigene `external_id`.

Die Gruppen umfassen je 2 bis 3 Zeilen mit gleichem Datum, gleicher Kategorie,
gleichem Betrag und gleichem Kommentar (teils leer). Die Liste der Gruppen steht
nur im lokalen Abgleichbericht.

## F4 — Tags

**Entscheidung:** Tags bleiben Tags (`tags` / `transaction_tags`), `payee`
bleibt leer. In der Altapp waren Tags vordefinierte Schnell-Zusatzinfos, die
statt eines Kommentars ausgewählt wurden (z. B. ein Händler, ein Gericht, ein
Getränk), und keine Händlerangabe.

Hinweis für Phase 1: Die Schnellerfassung sollte Tags genauso schnell
auswählbar machen wie die Altapp.

## F5 — Sparen, Investments, Darlehen

**Entscheidung:** Ausgaben-Kategorien für Sparen, Investments und Darlehen
bleiben Ausgaben, nicht Umbuchungen.

## F6 — Buchungen vor 2022

**Entscheidung:** Es gibt keine älteren Daten. Der Export ist vollständig.

## F7 — Kommentare mit Leerzeichen am Rand

**Entscheidung:** Kommentare werden **nicht** getrimmt und unverändert
übernommen. Es darf keinerlei Datenverlust geben. So ist es umgesetzt und durch
einen Test abgesichert (`Notes_are_kept_verbatim`).

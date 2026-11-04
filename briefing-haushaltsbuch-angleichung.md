---
briefing: 1
id: haushaltsbuch-angleichung
title: "Haushaltsbuch: Bedienung an die bisherige App angleichen"
created: 2026-11-03
repo: haushaltsbuch
workspace: haushaltsbuch-angleichung
data:
  class: rot
  route: cloud
  ausnahme: A-1
budget:
  total_pct: 69
  models: {koordinator: opus, umsetzung: sonnet, review: opus}
capabilities:
  ha: none
  internet: research
  ports: []   # keine neuen eingehenden Ports am PC; adb-Port am Handy siehe hardware und §5
  secrets: []
  admin_steps:
    - "WLAN-Debugging am Handy einschalten und mit dem PC koppeln (Pairing-Code)"
    - "Nur falls der Emulator nötig wird (D1): Windows-Hypervisor-Plattform aktivieren (Neustart)"
  hardware:
    - "Tobias' Android-Handy mit Alt-App und neuer App (adb über WLAN). Dienst/Port: Das Handy öffnet bei eingeschaltetem WLAN-Debugging einen adb-Port im WLAN (dynamisch, vom System vergeben, nur Kopplung mit diesem PC). Kein Port am PC, keine Firewall-Regel nötig; Restrisiko in §5"
    - "Optional: Android-Emulator für schreibende Abläufe in der Alt-App (D1)"
  external_services: []
tobias_tasks:
  - {phase: 0, where: handy, what: "Fehlerliste der neuen App als Stichpunkte"}
  - {phase: 1, where: handy, what: "Automatische Updates der Alt-App im Play Store abschalten"}
  - {phase: 1, where: handy, what: "Backup der Alt-App ziehen (App-Funktion, vor Phase 2), selbst aufbewahren"}
  - {phase: 1, where: handy, what: "WLAN-Debugging koppeln; Geräte-Kennung in die lokale Gerätedatei eintragen lassen"}
  - {phase: 1, where: pc, what: "Frischen Excel-Export der Alt-App nach data/ legen, Haushalt.Import ausführen"}
  - {phase: 1, where: handy, what: "Erzeugte haushalt.db aufs Handy kopieren und per Restore in die Testvariante einspielen"}
  - {phase: 1, where: handy, what: "Sichtprüfung: echte neue App läuft unverändert neben der Testvariante"}
  - {phase: 1, where: pc, what: "Falls nötig: Emulator einrichten, Alt-App mit Testkonto installieren (D1)"}
  - {phase: 2, where: handy, what: "Erfassungsfenster: Handy entsperrt, WLAN-Debugging an, dabei sein"}
  - {phase: 2, where: handy, what: "Schreibende Abläufe der Alt-App einmal selbst vorführen, Agent nimmt auf"}
  - {phase: 2, where: handy, what: "Feature-Vorschläge entscheiden: behalten, vereinfachen, weglassen"}
  - {phase: 3, where: handy, what: "Testfenster für Vergleiche, Bestätigung je Kern-Screen"}
  - {phase: 4, where: pc, what: "Ende der Ausnahme A-1: local/capture, local/logs und Ablage-Liste gelöscht, Sitzungsprotokolle der Erfassungssitzungen gelöscht (D10), bestätigen"}
  - {phase: 5, where: pc, what: "Release-APK mit dem bestehenden Keystore signieren (Keystore nie im Repo)"}
  - {phase: 5, where: handy, what: "Backup der echten App ziehen, Release-Update selbst installieren, Parallelbetrieb"}
approvals: [annahme, phase-0, phase-1, phase-2, phase-3, phase-4, phase-5, push]
abort_if:
  - "Echte Daten (Bild, Dump, Beträge, Namen) in einer versionierten Datei oder im Commit-Diff"
  - "Echte Daten würden in Push-Text, HA, Leitstand-Bericht oder Logs außerhalb des Projekts landen"
  - "Ein Log oder Sitzungsprotokoll mit Bild-/Dump-Inhalten würde außerhalb des lokalen Sitzungsordners und von local/ abgelegt, kopiert oder weitergegeben (D7)"
  - "Mehr als drei Agenten gleichzeitig, oder ein Agent schreibt außerhalb seiner Zuständigkeit (§7)"
  - "Weitergabe von Bildern oder Dumps an einen anderen Dienst als die Claude-Sitzungen dieses Projekts"
  - "Eine Backup-Datei, ein Secret oder ein Kontozugang würde gelesen oder in einen Prompt kommen"
  - "Ein Ablauf würde Daten der Alt-App oder der echten neuen App auf dem Handy verändern"
  - "Vordergrund-App nicht in der Positivliste (z. B. Nachrichten, Bank-App)"
  - "Eine Installation würde die echte App überschreiben oder App-Daten löschen"
  - "Gerät gesperrt oder Verbindung weg (nicht selbst entsperren oder neu koppeln)"
  - "Neue Abhängigkeit, die nicht kostenlos und frei lizenziert ist, oder Migration, die Bestandsdaten umschreibt"
  - "Phasenbudget um mehr als 50 % überschritten"
---

# Haushaltsbuch: Bedienung an die bisherige App angleichen

Revision 3 · 04.11.2026 · Änderungen gegenüber Revision 2 (nach Prüfbericht): Kopf-Feld
`ausnahme: A-1`, Logs und Sitzungsprotokolle (D7, D10), Ablage der Betragsliste (D7), höchstens
drei Agenten gleichzeitig und eindeutige Schreibrechte (§7), adb-Port am Handy, ergänzte
Aufgaben für Tobias. Revision 2 (03.11.2026): Ausnahme A-1 statt Demo-Daten, Antworten F1–F10
eingearbeitet, Datenbereinigung im Repo erledigt. Das Feld `briefing` im Kopf ist die Formatversion der Vorlage (1).

## 1. Ziel und Nutzen

Die neue Haushaltsbuch-App (MAUI, Android, Version 1 per WLAN-Debugging auf Tobias' Handy)
soll Aussehen und Bedienung der bisher genutzten Abo-App (Alt-App,
drei Jahre im Einsatz) übernehmen und die bekannten Fehler der Version 1 beheben.

Danach: Tobias bedient die neue App ohne Umgewöhnung, kann das Abo der Alt-App kündigen und
hat eine Basis für Zusatzfunktionen.

Weg dorthin ist ein wiederholbarer Workflow: Agenten erfassen die Alt-App selbst per adb
(Bildschirmfoto, uiautomator-Dump, Tippen/Wischen), schreiben daraus eine Soll-Beschreibung
je Screen, gleichen die neue App Screen für Screen an und prüfen mit derselben Technik
(Vergleich Alt/Neu). Beide Apps zeigen dabei denselben echten Datenbestand: Der Excel-Export
der Alt-App wird mit dem vorhandenen Importer in eine Datenbank für die neue App übersetzt.

Übernommen wird, was sinnvoll ist: Nach der Erfassung bewerten die Agenten jede Funktion der
Alt-App und legen Tobias Vorschläge vor, was ohne Nachteil wegfallen kann (z. B.
Fremdwährungen). Hauptfunktionen haben Vorrang.

**Datenklasse und Annahme:** Das Projekt läuft unter **Ausnahme A-1 (AI-ROUTING Abschnitt 5)**,
entschieden von Tobias am 03.11.2026. Erlaubt sind Bildschirmfotos und UI-Dumps der Alt-App
und der neuen App mit echten Finanzdaten, nur an die Claude-Sitzungen dieses Projekts,
befristet bis zum Abschluss der Angleichungs-Phasen (Phase 4). Der Kopf deklariert deshalb ehrlich
`data.class: rot` und `data.route: cloud` und nennt die Ausnahme im Kopf (`data.ausnahme: A-1`).
Die Vorprüfung erkennt sie darüber (`C_ausnahme`, Hinweis statt Blocker). Die Annahme erfolgt
weiterhin von Hand durch Tobias; die Verbote der Ausnahme (Ablage, Logs, Weitergabe, Frist)
sind in D7, D9, D10, §5 und `abort_if` als Regeln umgesetzt.

## 2. Nicht-Ziele

- Kein Dekompilieren der Alt-App, kein Übernehmen ihrer Grafiken, Icons oder Schriften aus der
  APK. Nachgebildet wird das Erscheinungsbild mit eigenen bzw. freien Mitteln (D6).
- Kein direkter Zugriff auf die Dateien der Alt-App (kein `run-as`, kein `pull`, keine
  Backup-Datei im Prompt).
- Keine Migrations-Phase: Der Import des Excel-Exports ist in Version 1 fertig.
- Keine Übernahme von Funktionen, die Tobias in Phase 2 streicht; Multi-Währung, Live-Kurse und
  Konto-Sync bleiben ausgeschlossen (wie im alten Briefing).
- Keine Zusatzfunktionen (automatisches Erfassen u. a.) in diesem Briefing; nur Ausblick (§6).
- Keine Netzwerkfunktionen in der App, kein Play Store, kein iOS.
- Agenten entsperren keine Geräte, koppeln nicht neu und verändern keine echten Daten.

## 3. Ausgangslage

- Repo `<PROJEKTE>\Haushaltsbuch` (privat auf GitHub, bestehendes Repo, Weiterverwendung gewollt;
  der Workspace `haushaltsbuch-angleichung` ist neu, Freiheit prüft die Annahme). Code und App der Version 1 liegen im
  Worktree `<PROJEKTE>\Haushaltsbuch-app` (Branch `feat/app`, auch in `master`). Weitere
  Branches: `core/phase-1`, `review/phase1` (Worktree `Haushaltsbuch-review`).
- Projekte: `Haushalt.Core` (Domäne, Salden), `Haushalt.Data` (EF Core, SQLite, Migrations),
  `Haushalt.Import` (Excel → SQLite, PC), `Haushalt.App` (MAUI, Android, Paket
  `de.tobias.haushaltsbuch`). Tests mit xunit.
- Verbindliche Projektregeln: `docs/briefing.md` (E1–E8, Invarianten, Guardrails) und
  `CLAUDE.md`. Sie gelten weiter. Dieses Briefing ändert sie nicht.
- UI Version 1: Erfassen, Buchungsliste, Übersicht, Konten, Kategorien, Backup, Mehr
  (`docs/ui-entscheidungen.md` im App-Worktree). Bewusste Abweichungen von der Alt-App
  (z. B. Sofortbuchung per Kachel, ≤ 3 Taps) stehen dort. Tobias' Entscheidung (F6): wie
  die Alt-App, wo die Funktion nach der Bewertung in Phase 2 sinnvoll ist.
- **Import:** fertig in Version 1. `Haushalt.Import` (PC) liest den Excel-Export der Alt-App
  (`data/export.xlsx`) und schreibt `data/haushalt.db`; die App spielt die Datei über ihre
  Restore-Funktion ein. Wird für Vergleiche mit gleichem Datenbestand genutzt (D3).
- Bekannte Fehler: laut Tobias „vieles“, Liste fehlt noch (Phase 0).
- adb-Deploy über WLAN funktioniert bereits (USB am Handy unzuverlässig).
- Erledigt am 03.11.2026: `docs/abgleich.md` (echte Summen) aus Repo und Git-Historie
  entfernt, `local/` und `docs/abgleich.md` stehen in `.gitignore`. Ein echter Saldo als
  Testwert in `MoneyTests.cs` ist in der ganzen Historie durch einen erfundenen ersetzt;
  `docs/phase-0-import.md` ist ohne echte Summen versioniert. Prüfung: kein Betrag aus dem
  lokalen Abgleichbericht kommt in irgendeinem Commit vor.
- Abo der Alt-App läuft noch knapp ein Jahr; Tobias kündigt selbst. Kein Zeitdruck für die
  Erfassung.

## 4. Architektur und Entscheidungen

**D1 – Erfassung auf Tobias' Handy, lesend.** Alt-App und neue App laufen dort mit echten
Daten (A-1). In der Alt-App navigieren Agenten nur: Screens öffnen, Dialoge öffnen und mit
„Abbrechen“/Zurück schließen. Nie speichern, löschen, bearbeiten oder Einstellungen ändern.
Schreibende Abläufe der Alt-App: Tobias führt sie einmal vor, der Agent nimmt Bilder
zwischen den Schritten auf; oder auf einem Emulator mit Testdaten, wenn das sinnvoll oder
nötig ist (z. B. viele Varianten eines Dialogs). Den Emulator schlägt der Koordinator vor,
Tobias richtet ihn ein.
Verworfen: Erfassung nur mit Demo-Daten oder nur auf dem Emulator (aufwändiger, bildet Tobias' reale Datenfülle nicht ab, durch A-1 nicht mehr nötig).

**D2 – Testvariante der neuen App.** Build-Konfiguration `Demo` mit ApplicationId
`de.tobias.haushaltsbuch.demo` und eigener Datenbank, neben der echten App installiert, die
sie nie überschreibt. Alle schreibenden Tests und Vergleiche der neuen App laufen nur dort.

**D3 – Gleicher Datenbestand für Alt/Neu.** Tobias legt einen frischen Excel-Export der Alt-App
nach `data/`, führt `Haushalt.Import` aus und spielt die erzeugte `haushalt.db` per Restore in
die Testvariante ein. Agenten lesen weder Export noch Datenbank, noch die Ausgabe des Importers
(dort stehen Summen). Danach zeigen Alt-App und Testvariante dieselben
Buchungen; Listen, Salden und Berichte sind direkt vergleichbar. Abweichungen im Bestand
selbst (Import-Fehler) sind Befunde der Klasse A.

**D4 – Geräte-Werkzeug statt direktem adb.** Agenten rufen adb nur über
`tools/geraet/geraet.ps1` auf. Erlaubte Befehle: `geraete`, `foto`, `dump`, `tippen`,
`wischen`, `text`, `taste` (zurück, home), `starte <alias>`, `installiere-test`. Ziel ist immer
eine Rolle (`handy`, optional `emulator`), nie eine freie Geräte-Kennung; die Zuordnung steht in
`local/geraete.json`. Fest gesperrt: `pm clear`, `uninstall`, `run-as`, `pull`, `push`,
`backup`, `shell` mit freiem Befehl, Installation eines Pakets ohne `.demo`-Suffix. Vor
`foto`/`dump` prüft das Werkzeug das Vordergrund-Paket (`dumpsys window`): erlaubt sind nur
Alt-App, Testvariante, echte neue App (nur lesen) und Launcher. Sonst keine Aufnahme, Abbruch.
SystemUI-Demomodus (feste Uhrzeit, keine Benachrichtigungssymbole) ist während der Aufnahme an;
Wischgesten aus der Statusleiste lehnt das Werkzeug ab. Grund: A-1 deckt nur die beiden
Haushaltsbuch-Apps, nicht Nachrichten oder andere Apps. Direkter `adb`-Aufruf ist in den
Berechtigungsregeln der Agenten verboten (Bereitstellung durch die Bridge).

**D5 – Schreibschutz für die Alt-App.** Bei Vordergrund Alt-App lehnt `tippen` Ziele ab,
deren Element im Dump „Speichern“, „Löschen“, „OK“ in einem Löschdialog o. ä. trägt (Liste in
`tools/geraet/sperrwoerter.txt`). Bei dünnem Dump gilt: kein Tippen auf
unbeschriftete Elemente in Dialogen. Das ist Best-Effort; die Regel aus D1 und abort_if
gelten unabhängig davon.

**D6 – Optik angleichen, nichts übernehmen.** Farben, Abstände, Schriftgrößen, Anordnung werden
aus den Screenshots gemessen. Icons: Material-Symbole bzw. MAUI-Standardschrift, nach
Ähnlichkeit gewählt. Keine Assets aus der Alt-App.

**D7 – Ablage: echte Daten nur in `local/`.** Bilder und Dumps landen in `local/capture/`
(nicht versioniert; `local/` steht seit 03.11.2026 in `.gitignore`, Phase 1 testet das). Versionierte Dateien
(Soll-Beschreibungen, Vergleichsberichte, Szenarien) enthalten keine echten Beträge, Namen,
Notizen oder Kontonamen: Beispielwerte werden durch Platzhalter ersetzt (`<Betrag>`,
`<Empfänger>`, `<Kategorie>`); Standard-Kategorien der Alt-App dürfen genannt werden. Ein
lokaler Prüfschritt `tools/geraet/ablage-pruefen.ps1` läuft vor jedem Commit: keine Dateien
aus `local/`, keine PNG/XML-Dumps außerhalb, keine Treffer gegen eine aus `local/capture`
gewonnene Liste der echten Beträge und Texte. Reviewer prüft Diffs zusätzlich.

*Betragsliste:* Der Erfasser leitet die Liste aus `local/capture/` ab und legt sie ausschließlich
unter `local/ablage-liste.txt` ab (nur dort, nie in versionierten Dateien, Berichten oder
`docs/`). `ablage-pruefen.ps1` liest sie lokal und meldet bei Treffern nur Datei und Zeile,
nie den Wert. Die Liste wird mit `local/capture/` gelöscht (D10).

*Logs und Sitzungsprotokolle:* Sitzungsprotokolle der Claude-Sitzungen des Projekts bleiben im
lokalen Sitzungsordner des Clients auf dem PC; sie werden nicht kopiert, versioniert oder
weitergegeben. Werkzeug-Logs (`tools/geraet/`) liegen nur in `local/logs/` und enthalten keine
Bildinhalte, nur Befehl, Rolle, Zeit und Ergebnis. Bridge- und Workflow-Logs bekommen nur
Status und Zähler (D9). Arbeit, bei der Bilder/Dumps gelesen werden, läuft in eigenen Sitzungen
von Erfasser und Umsetzern, damit diese bei D10 gezielt gelöscht werden können.

**D8 – Vergleich in drei Ebenen.** Je Screen:
1. *Struktur* aus dem uiautomator-XML: Elementtypen, Texte, Reihenfolge, Bounds normiert auf
   den Bildschirm (Toleranz ±8 dp). Werkzeug `tools/vergleich` (Konsolenprojekt, nur BCL).
2. *Optik*: Screenshot-Paar desselben Geräts mit gleichem Datenbestand (D3), Bewertung durch den
   Agenten anhand einer Checkliste je Screen. Pixel-Diff mit einer kostenlosen, frei
   lizenzierten Bibliothek, falls nötig (D11).
3. *Verhalten*: Szenarien `tools/szenarien/*.json`. Lesende Szenarien laufen auf Alt-App und
   Testvariante; schreibende nur auf der Testvariante, verglichen mit Tobias' Vorführung
   bzw. dem Emulator.
Ergebnis je Screen: `docs/vergleich/<screen>.md` (ohne echte Daten, D7) mit Abweichungen
Klasse A (Funktion, Navigation, Datenbestand, fehlende Elemente) und Klasse B (Optik).

**D9 – Berichte nach außen ohne Inhalte.** Push-Texte, Phasenberichte an den Koordinator-
Workflow, HA und Leitstand bekommen nur Status, Zähler und Screen-Namen, keine Beträge, Namen
oder Bilder. Der Leitstand ist derzeit nicht aktiv; wird er aktiviert, gilt dasselbe.

**D10 – Ende der Ausnahme.** Mit der Abnahme von Phase 4 endet A-1. Dann werden `local/capture/`, `local/logs/`
und `local/ablage-liste.txt` gelöscht und die lokalen Sitzungsprotokolle der Erfassungs- und
Umsetzungssitzungen von Tobias entfernt. Was die Claude-Dienste selbst zu Sitzungen
speichern, liegt außerhalb dieses Projekts und ist das Restrisiko der Ausnahme (§5). Phase 5 arbeitet ohne Aufnahmen echter Daten (nur Tests, Testvariante mit
synthetischen Daten, Tobias' Bestätigung).

**D11 – Abhängigkeiten.** Neue Bibliotheken sind erlaubt, wenn sie kostenlos nutzbar und frei
lizenziert sind (z. B. MIT, Apache 2.0, BSD; etwa LiveCharts2 für Diagramme). Jede neue
Bibliothek wird mit Name, Version, Lizenz und Zweck in `docs/angleichung/abhaengigkeiten.md`
eingetragen und vom Reviewer geprüft. Eintragen darf nur der Koordinator (Umsetzer melden
Name, Version, Lizenz und Zweck in ihrem Bericht). Kein Telemetrie-, Werbe- oder Netzwerk-Paket (Guardrails
des alten Briefings gelten weiter).

**D12 – Funktionsbewertung vor der Angleichung.** Nach der Erfassung bewertet der Koordinator
jede Funktion der Alt-App: Nutzung (Hauptfunktion, gelegentlich, selten), Mehrwert für
Tobias, Aufwand, Risiko. Ergebnis `docs/soll/funktionen.md` (nur der Koordinator schreibt diese Datei; der Erfasser
liefert die Funktionsliste als Rohmaterial in `docs/soll/<screen>.md`) mit Vorschlag je Funktion
(behalten, vereinfachen, weglassen) und Begründung. Tobias entscheidet. Nur Funktionen
mit „behalten“ oder „vereinfachen“ gehen in Phase 3 und 4.

## 5. Sicherheit und Datenschutz

Grundlage: Ausnahme A-1 (AI-ROUTING Abschnitt 5), befristet bis Abnahme Phase 4.
`data.class: rot` + `route: cloud` ergibt in der Vorprüfung `C_rot_cloud` (rot); Annahme von
Hand durch Tobias (siehe §1).

| Datenfluss | Klasse | Route |
|---|---|---|
| Bilder/Dumps der Alt-App und der neuen App (echte Daten) | Rot (A-1) | Cloud, nur Claude-Sitzungen dieses Projekts; Ablage nur `local/capture/` |
| Code, Soll-Beschreibungen, Vergleichsberichte, Szenarien | Grün (ohne echte Daten, D7) | Cloud, Repo |
| `data/` am PC (Excel-Export, `haushalt.db`, Import-Ausgabe, Backups) | Rot | nie gelesen; Import und Restore macht Tobias |
| Push-Texte, HA, Leitstand, Logs | Grün (nur Status) | wie üblich |
| Geräte-Kennung | Gelb | nur `local/geraete.json`, nie im Prompt |
| Sitzungsprotokolle der Claude-Sitzungen, Werkzeug-Logs | Rot (enthalten Bild-/Dump-Inhalte) | nur lokaler Sitzungsordner bzw. `local/logs/`; gelöscht bei D10 |
| Andere Apps auf dem Handy | Rot, nicht von A-1 gedeckt | nie aufgenommen (Vordergrund-Prüfung) |

| Bedrohung | Gegenmaßnahme | Restrisiko |
|---|---|---|
| Echte Daten im GitHub-Repo | `local/` in `.gitignore` (getestet), Ablage-Prüfung vor Commit (D7), Review jedes Diffs, Secret-Scan vor Push | Platzhalterpflicht übersehen in Freitext; Review fängt es meist |
| Echte Daten in Push/HA/Leitstand/Logs | D9; Leitstand derzeit nicht aktiv | bei späterer Aktivierung Pane-Inhalte; dann vorher Rückfrage |
| Agent verändert Alt-App-Daten | D1 nur lesen, Sperrwörter (D5), abort_if | Fehltipp auf unbeschriftetem Element; Alt-App-Backup vor Phase 2 als Rückfallebene (Tobias) |
| Agent löscht oder überschreibt die echte neue App | Werkzeug sperrt `pm clear`, `uninstall`, Installation ohne `.demo` | keins bekannt, solange direkter adb-Aufruf verboten ist |
| Fremde App oder Benachrichtigung im Bild | Vordergrund-Positivliste, Demomodus, Wischsperre | Heads-up-Benachrichtigung trotz Demomodus (selten) |
| Export, Datenbank oder Secret im Prompt | Agent bekommt keinen Dateipfad, `push`/`pull` gesperrt, Leserechte auf `data/` verweigert, Importer läuft nur bei Tobias | keins bekannt |
| Neue Bibliothek mit Telemetrie oder unfreier Lizenz | D11: Liste mit Lizenz, Review, Guardrails | gering |
| Ausnahme läuft weiter als vereinbart | D10, Tobias-Aufgabe Phase 4 | gering |
| Logs/Sitzungsprotokolle mit echten Daten bleiben liegen | Ablage nur lokal, `local/logs/`, Löschung bei D10, abort_if | Speicherung durch den Dienstanbieter liegt außerhalb des Projekts |
| Betragsliste für die Ablage-Prüfung wird selbst zum Leck | nur `local/ablage-liste.txt`, Prüfskript meldet keine Werte, Löschung bei D10 | gering |
| adb-Port am Handy offen im WLAN | WLAN-Debugging nur während Testfenstern an, Kopplung nur mit diesem PC; am PC keine neuen eingehenden Ports, keine Firewall-Regel | Gerät erreichbar, solange WLAN-Debugging an ist |

Rechte: `ha: none`; `internet: research` nur für NuGet-Restore neuer Bibliotheken und das
Nachlesen ihrer Lizenz (D11), nie mit echten Daten in Anfragen; keine Ports, keine Secrets. Hardware und Admin-Schritte nur für adb und
optional den Emulator. Riskante Kombinationen (Prüfpunkt C4): Finanzdaten unter A-1 und zwei
Admin-Schritte; beide sind bewusst, in `tobias_tasks` gebündelt und mit den Gegenmaßnahmen oben
abgesichert.

## 6. Phasen

### Phase 0 – Bestandsaufnahme (nur lesen)

Ziel: Stand der neuen App und Fehlerbild kennen, ohne etwas zu ändern.

Aufgaben:
1. Code lesen: `Haushalt.App` (Views, ViewModels, Navigation), Core-API, Tests; Stand der
   Branches und Worktrees, was gemergt ist.
2. Importer `Haushalt.Import` und Restore der App beschreiben (aus dem Code): welche Felder der
   Excel-Export liefert, was nicht übernommen wird (z. B. Farben, Icons, Tags), wie die
   Datenbank in die App kommt. Keine echten Dateien öffnen.
3. `docs/ui-entscheidungen.md`, Review-Ergebnisse Phase 1 und Abnahmestand aus
   `docs/briefing.md` §4 zusammenfassen.
4. `dotnet build` und `dotnet test` lesend ausführen, Ergebnis notieren.
5. Tobias' Fehlerliste einsortieren: Fehler (Bug) vs. Abweichung von der Alt-App.
6. Screen-Inventar der neuen App aus dem Code (Seiten, Dialoge, Navigation).
7. Arbeitsort klären: Version 1 liegt in `<PROJEKTE>\Haushaltsbuch-app` (`feat/app`); Vorschlag,
   von welchem Stand die Branches `angleichung/phase-N` abzweigen.
8. Bericht `docs/angleichung/phase-0-bestand.md` (ohne echte Daten).

Kein Gerätezugriff in dieser Phase.

Abnahme: Bericht vorhanden mit Screen-Inventar, Umfang von Import und Restore,
Build-/Teststatus, priorisierter Fehlerliste (je Eintrag Ort im Code oder „unbekannt“),
Liste offener Fragen; keine Änderung außer dem Bericht.

**Budget:** 4 %

Meine Aufgaben: Fehlerliste schicken.

Bei Fehlschlag: Build/Test rot → als Befund aufnehmen, nicht reparieren.

### Phase 1 – Werkzeug, Ablageschutz, Testvariante

Ziel: Agenten können das Handy sicher bedienen; echte Daten können das Repo nicht erreichen;
Alt-App und Testvariante zeigen denselben Bestand.

Aufgaben:
1. `tools/geraet/geraet.ps1` mit Rollen, Befehls-Positivliste, Sperren, Vordergrund-Prüfung,
   Demomodus (D4) und Sperrwörtern (D5). Tests für die Argumentprüfung (Skript-Selbsttest,
   keine neue Abhängigkeit).
2. `tools/geraet/ablage-pruefen.ps1` (D7) mit Tests:
   versuchte Commits mit Datei aus `local/`, PNG im Repo, echtem Betrag in Markdown müssen
   scheitern (Fixtures synthetisch).
3. Testvariante (D2): Build-Konfiguration, Paket-ID, eigene Datenbank, Installation über
   `installiere-test`.
4. Nach Tobias' Import und Restore (D3): Stichprobe Alt-App vs. Testvariante (Saldo je Konto, Anzahl
   Buchungen des laufenden Monats) per Bild/Dump; nur das Ergebnis „gleich/ungleich“ geht in
   den Bericht.
5. Bei Bedarf (D1): Emulator mit Alt-App und Testdaten als Rolle `emulator`.

Abnahme:
- Werkzeug lehnt jeden gesperrten Befehl ab (Test je Befehl), fremdes Vordergrund-Paket
  verhindert die Aufnahme (Test), Wischen aus der Statusleiste wird abgelehnt (Test).
- Ablage-Prüfung: alle Tests grün; `git check-ignore local/capture/x.png` greift.
- Testvariante läuft neben der echten App; echte App unverändert (Tobias bestätigt per Blick).
- Stichprobe Alt-App vs. Testvariante gleich, oder Abweichungen als Klasse-A-Befund erfasst.

**Budget:** 7 %

Meine Aufgaben: Alt-App-Updates abschalten, WLAN-Debugging koppeln, Export, Import und
Restore, bei Bedarf Emulator.

Bei Fehlschlag: Vordergrund-Prüfung unzuverlässig → keine Aufnahmen, Rückfrage. Import liefert
anderen Bestand → Befund für Phase 3, Vergleich Struktur/Optik trotzdem möglich.

### Phase 2 – Alt-App erfassen, Soll-Beschreibung

Ziel: Vollständiger Screen-Katalog der Alt-App, je Screen eine Soll-Beschreibung und eine
von Tobias entschiedene Liste, welche Funktionen übernommen werden.

Aufgaben:
1. Explorer-Lauf auf dem Handy (nur lesen, D1): ausgehend vom Startbildschirm alle erreichbaren
   Screens, Menüs, Dialoge, Tabs systematisch öffnen (Breitensuche, Zurück-Taste), je Screen
   Dump + Foto nach `local/capture/alt/`.
2. Navigationsgraph `docs/soll/navigation.md` (Screen → Aktion → Screen).
3. Je Screen `docs/soll/<screen>.md`: Zweck, Elemente mit Typ/Text/Position, Farben (Hex,
   gemessen), Schriftgrößen, Gesten, leere Zustände, Fehlermeldungen, Eingabeprüfung. Echte
   Werte als Platzhalter (D7).
4. Schreibende Abläufe (Erfassen, Bearbeiten, Löschen, Transfer): Tobias führt vor, Agent nimmt
   zwischen den Schritten auf; oder Emulator (D1).
5. Verhaltens-Szenarien für die Kernabläufe als `tools/szenarien/*.json`.
6. Funktionsbewertung (D12): `docs/soll/funktionen.md` mit jeder Funktion der Alt-App,
   Einstufung Hauptfunktion/gelegentlich/selten und Vorschlag behalten/vereinfachen/weglassen
   mit Begründung. Multi-Währung, Live-Kurse, Konto-Sync sind gesetzt „weglassen“.
7. Reihenfolge für Phase 3 und 4 aus der Bewertung: Hauptfunktionen zuerst.

Abnahme: Navigationsgraph ohne unbesuchte Kanten; Soll-Datei für jeden Screen im Graph;
mindestens 8 Szenarien (lesend) laufen auf der Alt-App zweimal hintereinander mit gleichem
Ergebnis; Ablage-Prüfung grün für alle Commits; Alt-App-Bestand unverändert (Stichprobe wie
Phase 1); Tobias bestätigt den Screen-Katalog als vollständig (oder nennt Lücken);
`docs/soll/funktionen.md` hat für jede Funktion einen Vorschlag und Tobias' Entscheidung.

**Budget:** 14 %

Meine Aufgaben: Erfassungsfenster, Vorführung schreibender Abläufe, Katalog durchsehen,
Funktionsvorschläge entscheiden.

Bei Fehlschlag: Explorer findet Screens nicht (Gesten, versteckte Menüs) → Tobias beschreibt
den Weg. Alt-App-Daten versehentlich verändert → Stopp, Tobias stellt aus seinem Backup wieder
her.

### Phase 3 – Kern-Screens angleichen und Fehler beheben

Ziel: Die Screens der Hauptfunktionen (voraussichtlich Erfassen, Buchungsliste, Übersicht;
Reihenfolge aus `docs/soll/funktionen.md`) entsprechen der Alt-App; Fehler der Kategorie A aus Phase 0 sind behoben.

Aufgaben:
1. Je Screen: Soll lesen → Umsetzung in `Haushalt.App` → Testvariante installieren →
   Vergleich D8 auf dem Handy → Bericht → nachbessern, bis Abnahme je Screen erfüllt.
2. Fehlerbehebung aus Phase 0 mit Regressionstest, wo Geldlogik betroffen (Pflicht laut
   Guardrails). Import-Abweichungen aus Phase 1 gehören dazu.
3. Änderungen an Core/Data nur über den Core-Umsetzer, mit Tests (synthetische Fixtures);
   Schemaänderung nur als EF-Migration.

Abnahme je Screen: 0 offene Abweichungen Klasse A; Klasse B nur mit Begründung im Bericht
(z. B. D6 Icon-Ersatz); alle Szenarien des Screens laufen auf der Testvariante mit gleichem
Ergebnis wie auf der Alt-App; Zahlen (Salden, Summen) im Screen identisch; `dotnet test` grün.
Gesamt: Tobias bestätigt auf dem Handy „fühlt sich an wie die Alt-App“ je Kern-Screen.

**Budget:** 21 %

Meine Aufgaben: Testfenster am Handy, Bestätigung je Screen.

Bei Fehlschlag: Abweichung technisch nicht machbar in MAUI (z. B. spezielle Animation) →
Begründung, Alternative, Tobias entscheidet. Budget überschritten → Stopp nach Screen.

### Phase 4 – Restliche Screens angleichen, Ende der Ausnahme

Ziel: Alle übrigen Screens mit Funktionen „behalten“ oder „vereinfachen“ (Konten, Kategorien,
Berichte/Diagramme, Einstellungen, Backup, Dialoge) entsprechen der Alt-App. Danach endet A-1.

Aufgaben:
1. Wie Phase 3, Reihenfolge aus `docs/soll/funktionen.md`. Diagramme mit einer kostenlosen,
   frei lizenzierten Bibliothek (z. B. LiveCharts2) oder `Microsoft.Maui.Graphics` (D11).
2. Gesamtbericht `docs/angleichung/abschluss.md` mit Restabweichungen (ohne echte Daten).
3. `local/capture/`, `local/logs/` und `local/ablage-liste.txt` löschen (D10); Repo-Historie der Projekt-Branches mit der Ablage-Prüfung
   einmal vollständig prüfen.

Abnahme: wie Phase 3 für jeden verbleibenden Screen; Gesamtbericht vorhanden;
`local/capture/`, `local/logs/` leer und `local/ablage-liste.txt` gelöscht; Historienprüfung ohne Treffer; Tobias bestätigt das Ende von A-1.

**Budget:** 17 %

Meine Aufgaben: Testfenster, Bestätigung, Ende der Ausnahme bestätigen.

Bei Fehlschlag: wie Phase 3. Treffer in der Historie → Stopp, Tobias entscheidet über
Bereinigung vor jedem Push.

### Phase 5 – Abnahme und Übergabe an die echte App

Ziel: Release-Build der angeglichenen App ersetzt die echte App ohne Datenverlust. Ab hier gilt
wieder AI-ROUTING §1: keine Aufnahmen echter Daten.

Aufgaben:
1. Alle Szenarien auf der Testvariante mit synthetischen Daten als Gesamtlauf.
2. Release-APK mit dem bestehenden Keystore (signiert von Tobias, Keystore nie im Repo).
3. Migrationstest mit synthetischer Datenbank im Schema von Version 1 → neue Version,
   Salden identisch (Test im Repo).
4. Anleitung für Tobias: Backup ziehen, Update installieren, Saldo-Stichprobe.

Abnahme: Gesamtlauf ohne Abweichung Klasse A; Migrationstest grün; Tobias hat das Update
selbst installiert und bestätigt: Salden unverändert, App startet, Backup vorhanden.
Parallelbetrieb laut altem Briefing (vier Wochen) läuft danach ohne Agenten.

**Budget:** 6 %

Meine Aufgaben: Backup, Update installieren, Bestätigung, Parallelbetrieb.

Bei Fehlschlag: Update schlägt fehl → Restore aus dem Backup (App-Funktion), Fehleranalyse
nur mit Fehlermeldung ohne Daten.

**Ausblick (nicht beauftragt, eigenes Briefing):** Zusatzfunktionen nach der Angleichung, z. B.
automatisches Erfassen von Ausgaben (Benachrichtigungen der Bank-/Bezahl-App lokal auf dem
Handy auswerten oder geteilte Kassenbons), wiederkehrende Buchungen, Budgets. A-1 gilt dafür
nicht: Auswertung nur auf dem Gerät, keine Inhalte in Prompts, Tests mit synthetischen
Benachrichtigungen. Benachrichtigungszugriff wäre eine neue Android-Berechtigung und braucht
eine eigene Sicherheitsbetrachtung.

## 7. Rollen und Agenten

| Rolle | Modell | Darf schreiben | Aufgabe |
|---|---|---|---|
| Koordinator | opus | `docs/angleichung/` außer `review/` (inkl. `abhaengigkeiten.md`), `docs/soll/funktionen.md`, Briefing-Status | plant, verteilt Screens, stoppt bei abort_if |
| Erfasser | sonnet | `tools/geraet/`, `tools/vergleich/`, `tools/szenarien/`, `docs/soll/` außer `funktionen.md`, `docs/vergleich/` außer `auftraege/`, `local/capture/`, `local/logs/`, `local/ablage-liste.txt` | einziger Agent mit Gerätezugriff; erfasst Alt-App, führt Vergleiche für die Umsetzer aus |
| UI-Umsetzer | sonnet | `src/Haushalt.App/`, `docs/vergleich/auftraege/ui.md` | Screens angleichen, Testvariante |
| Core-Umsetzer | sonnet | `src/Haushalt.Core/`, `src/Haushalt.Data/`, `src/Haushalt.Import/`, `tests/`, `docs/vergleich/auftraege/core.md` | Logik, Import-Korrekturen, Migrationen, Tests (nur bei Bedarf aktiv) |
| Reviewer | opus | `docs/angleichung/review/phase-N.md` (nur dort) | frisch je Phasenende, bei jeder Änderung an `tools/geraet/` und mit Blick auf echte Daten in jedem Diff |

- Höchstens **drei Agenten gleichzeitig insgesamt**, Koordinator und Reviewer eingerechnet.
  Regelfall: Koordinator + Erfasser + UI-Umsetzer. Core-Umsetzer und Reviewer laufen nur, wenn
  dafür ein anderer Agent pausiert (Reviewer am Phasenende, Core-Umsetzer bei Bedarf).
- Jede Datei hat genau einen Schreiber (Tabelle). Wer eine fremde Datei ändern will, fordert es
  über den Koordinator an. Das gilt auch für Schutzwerkzeuge in `tools/geraet/` (Review jeder
  Änderung).
- Nur der Erfasser bedient Geräte (eine Sperre, kein paralleles Tippen). Umsetzer fordern
  Vergleiche in ihrer eigenen Auftragsdatei an (`docs/vergleich/auftraege/ui.md`,
  `docs/vergleich/auftraege/core.md`; je Datei ein Schreiber, der Erfasser liest nur) und lesen Bilder aus `local/capture/`.
- `local/geraete.json` schreibt nur Tobias (Kopplung, Wechsel von Handy oder WLAN); Agenten
  lesen sie nicht direkt, nur `geraet.ps1` verwendet sie.
- Alle Agenten dieses Projekts dürfen `local/capture/` lesen (A-1); keiner liest `data/`
  oder Backup-Dateien.
- Überwachung: Der Leitstand ist derzeit nicht aktiv. Wird er aktiviert, vorher Rückfrage
  (er liest Pane-Inhalte, D9).
- Git: je Phase ein Branch `angleichung/phase-N`; Ablage-Prüfung vor jedem Commit; Push erst
  nach Tobias' Phasenfreigabe.

## 8. Risiken und offene Fragen

Risiken:
- Technik der Alt-App unbekannt → uiautomator-Dump liefert wenig Text und schwache
  Sperrwörter-Prüfung (D5). Folge: mehr Gewicht auf Screenshots; Strukturvergleich (D8.1)
  nur für die neue App voll nutzbar. In Phase 1 prüfen.
- Fehltipp verändert echte Daten der Alt-App. Gegenmittel: D1, D5, frischer Excel-Export vor
  Phase 2 als Sicherung.
- Der Excel-Export enthält evtl. nicht alles, was die Alt-App zeigt (Farben, Icons,
  Sortierung). Dann weicht die Testvariante im Aussehen ab; Befund in Phase 0/1, Lösung in
  Phase 3 (Importer-Erweiterung oder Pflege in der App).
- Wochenrest: Ob 69 % ins Wochenkontingent passen, hat die Vorprüfung nicht geprüft; das
  Budget liegt über einer Woche (der Koordinator meldet Engpässe vor der nächsten Phase); Phasen 3 und 4 verteilen sich voraussichtlich über
  zwei bis drei Wochen. A-1 bleibt so lange offen.

Antworten von Tobias (03.11.2026):
- **F1** Alt-App ist die bisher genutzte Abo-App; automatische Updates werden abgeschaltet.
- **F2** Abo läuft noch knapp ein Jahr; Tobias kündigt selbst.
- **F3** Vorführung und Emulator, je nachdem, was sinnvoll oder nötig ist (D1).
- **F4** Importer liest `data/export.xlsx`; Code und App in `<PROJEKTE>\Haushaltsbuch-app`.
- **F5** Alle Screens erfassen, Hauptfunktionen zuerst umsetzen. Funktionen ohne Mehrwert
  (z. B. Fremdwährung) können wegfallen; nach der Erfassung kommt eine Vorschlagsliste (D12).
- **F6** Bedienung wie die Alt-App, wenn die Funktion sinnvoll ist (D12).
- **F7** Multi-Währung, Live-Kurse, Konto-Sync bleiben ausgeschlossen.
- **F8** Neue Bibliotheken erlaubt, wenn kostenlos nutzbar (D11).
- **F9** Leitstand ist nicht aktiv.
- **F10** `docs/abgleich.md` aus Repo und Historie entfernt (erledigt 03.11.2026).

Offen: keine Fragen. Neue Fragen sammelt Phase 0 im Bericht.

## 9. Wartung nach Abschluss

- Szenarien (`tools/szenarien`) und Testvariante bleiben: Bei jedem Update der neuen App laufen
  sie mit synthetischen Daten als Regressionstest.
- Soll-Beschreibungen in `docs/soll/` bleiben die Referenz, auch wenn die Alt-App weg ist.
- A-1 ist mit Phase 4 beendet. Weitere Aufnahmen echter Daten nur mit neuer Ausnahme.
- Geräte neu koppeln nach Wechsel von Handy oder WLAN: Tobias, dann `local/geraete.json`.
- Keystore sichern (unverändert aus dem alten Briefing).
- Zusatzfunktionen über ein neues Briefing (Ausblick in §6).

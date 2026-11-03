---
briefing: 1
id: haushaltsbuch-altapp-angleichung
title: "Haushaltsbuch: Bedienung an die bisherige App angleichen"
created: 2026-11-03
repo: haushaltsbuch
workspace: haushaltsbuch-angleichung
data:
  class: rot
  route: cloud
budget:
  total_pct: 67
  models: {koordinator: opus, umsetzung: sonnet, review: opus}
capabilities:
  ha: none
  internet: none
  ports: []
  secrets: []
  admin_steps:
    - "WLAN-Debugging am Handy einschalten und mit dem PC koppeln (Pairing-Code)"
    - "Nur falls Emulator gewählt (F3): Windows-Hypervisor-Plattform aktivieren (Neustart)"
  hardware:
    - "Tobias' Android-Handy mit Alt-App und neuer App (adb über WLAN)"
    - "Optional: Android-Emulator für schreibende Abläufe in der Alt-App (F3)"
  external_services: []
tobias_tasks:
  - {phase: 0, where: handy, what: "Fehlerliste der neuen App als Stichpunkte"}
  - {phase: 0, where: pc, what: "Offene Fragen F1–F10 (Abschnitt 8) beantworten"}
  - {phase: 0, where: pc, what: "Leitstand für diesen Workspace auf Status ohne Pane-Inhalte stellen (F9)"}
  - {phase: 1, where: handy, what: "WLAN-Debugging koppeln; Geräte-Kennung in die lokale Gerätedatei eintragen lassen"}
  - {phase: 1, where: handy, what: "Backup aus der Alt-App exportieren und selbst in die Testvariante der neuen App importieren"}
  - {phase: 1, where: pc, what: "Optional: Emulator einrichten, Alt-App mit Testkonto installieren (F3)"}
  - {phase: 2, where: handy, what: "Erfassungsfenster: Handy entsperrt, WLAN-Debugging an, dabei sein"}
  - {phase: 2, where: handy, what: "Schreibende Abläufe der Alt-App einmal selbst vorführen, Agent nimmt auf"}
  - {phase: 3, where: handy, what: "Testfenster für Vergleiche, Bestätigung je Kern-Screen"}
  - {phase: 4, where: pc, what: "Ende der Ausnahme A-1 bestätigen: local/capture gelöscht"}
  - {phase: 5, where: handy, what: "Backup der echten App ziehen, Release-Update selbst installieren, Parallelbetrieb"}
approvals: [annahme, phase-0, phase-1, phase-2, phase-3, phase-4, phase-5, push]
abort_if:
  - "Echte Daten (Bild, Dump, Beträge, Namen) in einer versionierten Datei oder im Commit-Diff"
  - "Echte Daten würden in Push-Text, HA, Leitstand-Bericht oder Logs außerhalb des Projekts landen"
  - "Weitergabe von Bildern oder Dumps an einen anderen Dienst als die Claude-Sitzungen dieses Projekts"
  - "Eine Backup-Datei, ein Secret oder ein Kontozugang würde gelesen oder in einen Prompt kommen"
  - "Ein Ablauf würde Daten der Alt-App oder der echten neuen App auf dem Handy verändern"
  - "Vordergrund-App nicht in der Positivliste (z. B. Nachrichten, Bank-App)"
  - "Eine Installation würde die echte App überschreiben oder App-Daten löschen"
  - "Gerät gesperrt oder Verbindung weg (nicht selbst entsperren oder neu koppeln)"
  - "Neue Abhängigkeit nötig (z. B. Chart-Bibliothek) oder Migration, die Bestandsdaten umschreibt"
  - "Phasenbudget um mehr als 50 % überschritten"
---

# Haushaltsbuch: Bedienung an die bisherige App angleichen

## 1. Ziel und Nutzen

Die neue Haushaltsbuch-App (MAUI, Android, Version 1 per WLAN-Debugging auf Tobias' Handy)
soll Aussehen und Bedienung der bisher genutzten Abo-App (Alt-App,
drei Jahre im Einsatz) übernehmen und die bekannten Fehler der Version 1 beheben.

Danach: Tobias bedient die neue App ohne Umgewöhnung, kann das Abo der Alt-App kündigen und
hat eine Basis für Zusatzfunktionen.

Weg dorthin ist ein wiederholbarer Workflow: Agenten erfassen die Alt-App selbst per adb
(Bildschirmfoto, uiautomator-Dump, Tippen/Wischen), schreiben daraus eine Soll-Beschreibung
je Screen, gleichen die neue App Screen für Screen an und prüfen mit derselben Technik
(Vergleich Alt/Neu). Beide Apps zeigen dabei denselben echten Datenbestand: Die neue App
importiert ein Backup der Alt-App.

**Datenklasse und Annahme:** Das Projekt läuft unter **Ausnahme A-1 (AI-ROUTING Abschnitt 5)**,
entschieden von Tobias am 03.11.2026. Erlaubt sind Bildschirmfotos und UI-Dumps der Alt-App
und der neuen App mit echten Finanzdaten, nur an die Claude-Sitzungen dieses Projekts,
befristet bis zum Abschluss der Angleichungs-Phasen (Phase 4). Der Kopf deklariert deshalb ehrlich
`data.class: rot` und `data.route: cloud`. Die Vorprüfung meldet dafür `C_rot_cloud` (rot).
Das ist gewollt: Tobias nimmt dieses Briefing von Hand an.

## 2. Nicht-Ziele

- Kein Dekompilieren der Alt-App, kein Übernehmen ihrer Grafiken, Icons oder Schriften aus der
  APK. Nachgebildet wird das Erscheinungsbild mit eigenen bzw. freien Mitteln (D6).
- Kein direkter Zugriff auf die Dateien der Alt-App (kein `run-as`, kein `pull`, keine
  Backup-Datei im Prompt).
- Keine Migrations-Phase: Der Import von Alt-App-Backups ist in Version 1 fertig (laut Tobias).
- Keine Zusatzfunktionen (automatisches Erfassen u. a.) in diesem Briefing; nur Ausblick (§6).
- Keine Netzwerkfunktionen in der App, kein Play Store, kein iOS.
- Agenten entsperren keine Geräte, koppeln nicht neu und verändern keine echten Daten.

## 3. Ausgangslage

- Repo `<PROJEKTE>\Haushaltsbuch` (privat auf GitHub). Branches: `master`, `core/phase-1`,
  `feat/app` (Worktree `Haushaltsbuch-app`), `review/phase1` (Worktree `Haushaltsbuch-review`).
- Projekte: `Haushalt.Core` (Domäne, Salden), `Haushalt.Data` (EF Core, SQLite, Migrations),
  `Haushalt.Import` (Excel → SQLite, PC), `Haushalt.App` (MAUI, Android, Paket
  `de.tobias.haushaltsbuch`). Tests mit xunit.
- Verbindliche Projektregeln: `docs/briefing.md` (E1–E8, Invarianten, Guardrails) und
  `CLAUDE.md`. Sie gelten weiter. Dieses Briefing ändert sie nicht.
- UI Version 1: Erfassen, Buchungsliste, Übersicht, Konten, Kategorien, Backup, Mehr
  (`docs/ui-entscheidungen.md` im App-Worktree). Bewusste Abweichungen von der Alt-App
  (z. B. Sofortbuchung per Kachel, ≤ 3 Taps) stehen dort. Ob sie bleiben: F6.
- **Import von Alt-App-Backups in der App:** laut Tobias in Version 1 fertig. In den lokalen
  Branches (`feat/app`, Stand `a737c5e`) ist er nicht zu finden. Phase 0 klärt, wo der Code
  liegt (anderer Branch, nicht gepusht, anderer Rechner). Wird für Vergleiche mit gleichem
  Datenbestand genutzt (D3).
- Bekannte Fehler: laut Tobias „vieles“, Liste fehlt noch (Phase 0).
- adb-Deploy über WLAN funktioniert bereits (USB am Handy unzuverlässig).
- Befund: `docs/abgleich.md` ist versioniert und enthält echte Summen und Salden. Das
  verstößt auch unter A-1 gegen die Regel „keine echten Daten im GitHub-Repo“. Bereinigung
  ist Tobias' Entscheidung (F10).

## 4. Architektur und Entscheidungen

**D1 – Erfassung auf Tobias' Handy, lesend.** Alt-App und neue App laufen dort mit echten
Daten (A-1). In der Alt-App navigieren Agenten nur: Screens öffnen, Dialoge öffnen und mit
„Abbrechen“/Zurück schließen. Nie speichern, löschen, bearbeiten oder Einstellungen ändern.
Schreibende Abläufe der Alt-App: Tobias führt sie einmal vor, der Agent nimmt Bilder
zwischen den Schritten auf; oder, falls gewählt, auf einem Emulator mit Testdaten (F3).
Verworfen: Erfassung nur mit Demo-Daten (aufwändiger, durch A-1 nicht mehr nötig).

**D2 – Testvariante der neuen App.** Build-Konfiguration `Demo` mit ApplicationId
`de.tobias.haushaltsbuch.demo` und eigener Datenbank, neben der echten App installiert, die
sie nie überschreibt. Alle schreibenden Tests und Vergleiche der neuen App laufen nur dort.

**D3 – Gleicher Datenbestand für Alt/Neu.** Tobias exportiert ein Backup aus der Alt-App und
importiert es selbst in die Testvariante (Import-Funktion aus Version 1). Agenten sehen die
Backup-Datei nicht und lesen sie nie. Danach zeigen Alt-App und Testvariante dieselben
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
(nicht versioniert, `.gitignore` wird in Phase 1 geprüft und getestet). Versionierte Dateien
(Soll-Beschreibungen, Vergleichsberichte, Szenarien) enthalten keine echten Beträge, Namen,
Notizen oder Kontonamen: Beispielwerte werden durch Platzhalter ersetzt (`<Betrag>`,
`<Empfänger>`, `<Kategorie>`); Standard-Kategorien der Alt-App dürfen genannt werden. Ein
lokaler Prüfschritt `tools/geraet/ablage-pruefen.ps1` läuft vor jedem Commit: keine Dateien
aus `local/`, keine PNG/XML-Dumps außerhalb, keine Treffer gegen eine aus `local/capture`
gewonnene Liste der echten Beträge und Texte. Reviewer prüft Diffs zusätzlich.

**D8 – Vergleich in drei Ebenen.** Je Screen:
1. *Struktur* aus dem uiautomator-XML: Elementtypen, Texte, Reihenfolge, Bounds normiert auf
   den Bildschirm (Toleranz ±8 dp). Werkzeug `tools/vergleich` (Konsolenprojekt, nur BCL).
2. *Optik*: Screenshot-Paar desselben Geräts mit gleichem Datenbestand (D3), Bewertung durch den
   Agenten anhand einer Checkliste je Screen. Pixel-Diff nur, falls ohne neue Abhängigkeit
   machbar (sonst F8).
3. *Verhalten*: Szenarien `tools/szenarien/*.json`. Lesende Szenarien laufen auf Alt-App und
   Testvariante; schreibende nur auf der Testvariante, verglichen mit Tobias' Vorführung
   bzw. dem Emulator.
Ergebnis je Screen: `docs/vergleich/<screen>.md` (ohne echte Daten, D7) mit Abweichungen
Klasse A (Funktion, Navigation, Datenbestand, fehlende Elemente) und Klasse B (Optik).

**D9 – Berichte nach außen ohne Inhalte.** Push-Texte, Phasenberichte an den Koordinator-
Workflow, HA und Leitstand bekommen nur Status, Zähler und Screen-Namen, keine Beträge, Namen
oder Bilder. Agenten geben echte Werte nicht unnötig im Terminal aus (Leitstand liest Panes,
F9).

**D10 – Ende der Ausnahme.** Mit der Abnahme von Phase 4 endet A-1. Dann wird `local/capture/`
gelöscht, und Phase 5 arbeitet ohne Aufnahmen echter Daten (nur Tests, Testvariante mit
synthetischen Daten, Tobias' Bestätigung).

## 5. Sicherheit und Datenschutz

Grundlage: Ausnahme A-1 (AI-ROUTING Abschnitt 5), befristet bis Abnahme Phase 4.
`data.class: rot` + `route: cloud` ergibt in der Vorprüfung `C_rot_cloud` (rot); Annahme von
Hand durch Tobias (siehe §1).

| Datenfluss | Klasse | Route |
|---|---|---|
| Bilder/Dumps der Alt-App und der neuen App (echte Daten) | Rot (A-1) | Cloud, nur Claude-Sitzungen dieses Projekts; Ablage nur `local/capture/` |
| Code, Soll-Beschreibungen, Vergleichsberichte, Szenarien | Grün (ohne echte Daten, D7) | Cloud, Repo |
| Backup-Datei der Alt-App | Rot | nie gelesen, nur Tobias importiert |
| `data/` am PC (Excel-Export, Import-DB) | Rot | nicht gebraucht, nicht gelesen |
| Push-Texte, HA, Leitstand, Logs | Grün (nur Status) | wie üblich |
| Geräte-Kennung | Gelb | nur `local/geraete.json`, nie im Prompt |
| Andere Apps auf dem Handy | Rot, nicht von A-1 gedeckt | nie aufgenommen (Vordergrund-Prüfung) |

| Bedrohung | Gegenmaßnahme | Restrisiko |
|---|---|---|
| Echte Daten im GitHub-Repo | `local/` in `.gitignore` (getestet), Ablage-Prüfung vor Commit (D7), Review jedes Diffs, Secret-Scan vor Push | Platzhalterpflicht übersehen in Freitext; Review fängt es meist |
| Echte Daten in Push/HA/Leitstand/Logs | D9; Leitstand für diesen Workspace ohne Pane-Inhalte (F9) | Pane-Ausgaben, falls F9 nicht umsetzbar |
| Agent verändert Alt-App-Daten | D1 nur lesen, Sperrwörter (D5), abort_if | Fehltipp auf unbeschriftetem Element; Alt-App-Backup vor Phase 2 als Rückfallebene (Tobias) |
| Agent löscht oder überschreibt die echte neue App | Werkzeug sperrt `pm clear`, `uninstall`, Installation ohne `.demo` | keins bekannt, solange direkter adb-Aufruf verboten ist |
| Fremde App oder Benachrichtigung im Bild | Vordergrund-Positivliste, Demomodus, Wischsperre | Heads-up-Benachrichtigung trotz Demomodus (selten) |
| Backup-Datei oder Secret im Prompt | Agent bekommt keinen Dateipfad, `push`/`pull` gesperrt, Leserechte auf `data/` verweigert | keins bekannt |
| Ausnahme läuft weiter als vereinbart | D10, Tobias-Aufgabe Phase 4 | gering |
| adb-Sitzung offen im WLAN | WLAN-Debugging nur während Testfenstern an, Kopplung nur mit diesem PC, keine neuen eingehenden Ports | Gerät erreichbar, solange WLAN-Debugging an ist |

Rechte: `ha: none`, `internet: none` (NuGet-Cache vorhanden; neue Pakete sind ohnehin
rückfragepflichtig), keine Ports, keine Secrets. Hardware und Admin-Schritte nur für adb und
optional den Emulator.

## 6. Phasen

### Phase 0 – Bestandsaufnahme (nur lesen)

Ziel: Stand der neuen App und Fehlerbild kennen, ohne etwas zu ändern.

Aufgaben:
1. Code lesen: `Haushalt.App` (Views, ViewModels, Navigation), Core-API, Tests; Stand der
   Branches und Worktrees, was gemergt ist.
2. Import der Alt-App-Backups finden (Branch, Commit) und beschreiben: welches Format, welche
   Felder, was nicht übernommen wird. Fehlt er im Repo: Befund, Tobias fragen.
3. `docs/ui-entscheidungen.md`, Review-Ergebnisse Phase 1 und Abnahmestand aus
   `docs/briefing.md` §4 zusammenfassen.
4. `dotnet build` und `dotnet test` lesend ausführen, Ergebnis notieren.
5. Tobias' Fehlerliste einsortieren: Fehler (Bug) vs. Abweichung von der Alt-App.
6. Screen-Inventar der neuen App aus dem Code (Seiten, Dialoge, Navigation).
7. `.gitignore` lesen: ist `local/` ausgeschlossen? (Änderung erst in Phase 1.)
8. Bericht `docs/angleichung/phase-0-bestand.md` (ohne echte Daten).

Kein Gerätezugriff in dieser Phase.

Abnahme: Bericht vorhanden mit Screen-Inventar, Fundort und Umfang des Backup-Imports,
Build-/Teststatus, priorisierter Fehlerliste (je Eintrag Ort im Code oder „unbekannt“),
Liste offener Fragen; keine Änderung außer dem Bericht.

**Budget:** 4 %

Meine Aufgaben: Fehlerliste schicken, Fragen F1–F10 beantworten, Leitstand-Einstellung (F9).

Bei Fehlschlag: Build/Test rot → als Befund aufnehmen, nicht reparieren. Import nicht
auffindbar → Stopp, Rückfrage (ohne Import kein gleicher Datenbestand, D3).

### Phase 1 – Werkzeug, Ablageschutz, Testvariante

Ziel: Agenten können das Handy sicher bedienen; echte Daten können das Repo nicht erreichen;
Alt-App und Testvariante zeigen denselben Bestand.

Aufgaben:
1. `tools/geraet/geraet.ps1` mit Rollen, Befehls-Positivliste, Sperren, Vordergrund-Prüfung,
   Demomodus (D4) und Sperrwörtern (D5). Tests für die Argumentprüfung (Skript-Selbsttest,
   keine neue Abhängigkeit).
2. `.gitignore` um `local/` ergänzen; `tools/geraet/ablage-pruefen.ps1` (D7) mit Tests:
   versuchte Commits mit Datei aus `local/`, PNG im Repo, echtem Betrag in Markdown müssen
   scheitern (Fixtures synthetisch).
3. Testvariante (D2): Build-Konfiguration, Paket-ID, eigene Datenbank, Installation über
   `installiere-test`.
4. Nach Tobias' Import (D3): Stichprobe Alt-App vs. Testvariante (Saldo je Konto, Anzahl
   Buchungen des laufenden Monats) per Bild/Dump; nur das Ergebnis „gleich/ungleich“ geht in
   den Bericht.
5. Optional (F3): Emulator mit Alt-App und Testdaten als Rolle `emulator`.

Abnahme:
- Werkzeug lehnt jeden gesperrten Befehl ab (Test je Befehl), fremdes Vordergrund-Paket
  verhindert die Aufnahme (Test), Wischen aus der Statusleiste wird abgelehnt (Test).
- Ablage-Prüfung: alle Tests grün; `git check-ignore local/capture/x.png` greift.
- Testvariante läuft neben der echten App; echte App unverändert (Tobias bestätigt per Blick).
- Stichprobe Alt-App vs. Testvariante gleich, oder Abweichungen als Klasse-A-Befund erfasst.

**Budget:** 7 %

Meine Aufgaben: WLAN-Debugging koppeln, Backup exportieren und importieren, optional Emulator.

Bei Fehlschlag: Vordergrund-Prüfung unzuverlässig → keine Aufnahmen, Rückfrage. Import liefert
anderen Bestand → Befund für Phase 3, Vergleich Struktur/Optik trotzdem möglich.

### Phase 2 – Alt-App erfassen, Soll-Beschreibung

Ziel: Vollständiger Screen-Katalog der Alt-App und je Screen eine Soll-Beschreibung.

Aufgaben:
1. Explorer-Lauf auf dem Handy (nur lesen, D1): ausgehend vom Startbildschirm alle erreichbaren
   Screens, Menüs, Dialoge, Tabs systematisch öffnen (Breitensuche, Zurück-Taste), je Screen
   Dump + Foto nach `local/capture/alt/`.
2. Navigationsgraph `docs/soll/navigation.md` (Screen → Aktion → Screen).
3. Je Screen `docs/soll/<screen>.md`: Zweck, Elemente mit Typ/Text/Position, Farben (Hex,
   gemessen), Schriftgrößen, Gesten, leere Zustände, Fehlermeldungen, Eingabeprüfung. Echte
   Werte als Platzhalter (D7).
4. Schreibende Abläufe (Erfassen, Bearbeiten, Löschen, Transfer): Tobias führt vor, Agent nimmt
   zwischen den Schritten auf; oder Emulator (F3).
5. Verhaltens-Szenarien für die Kernabläufe als `tools/szenarien/*.json`.
6. Abgleich mit `docs/briefing.md`: Funktionen der Alt-App, die das alte Briefing
   ausgeschlossen hat (z. B. Multi-Währung), markieren; Tobias entscheidet (F7).

Abnahme: Navigationsgraph ohne unbesuchte Kanten; Soll-Datei für jeden Screen im Graph;
mindestens 8 Szenarien (lesend) laufen auf der Alt-App zweimal hintereinander mit gleichem
Ergebnis; Ablage-Prüfung grün für alle Commits; Alt-App-Bestand unverändert (Stichprobe wie
Phase 1); Tobias bestätigt den Screen-Katalog als vollständig (oder nennt Lücken).

**Budget:** 12 %

Meine Aufgaben: Erfassungsfenster, Vorführung schreibender Abläufe, Katalog durchsehen,
Prioritäten setzen.

Bei Fehlschlag: Explorer findet Screens nicht (Gesten, versteckte Menüs) → Tobias beschreibt
den Weg. Alt-App-Daten versehentlich verändert → Stopp, Tobias stellt aus seinem Backup wieder
her.

### Phase 3 – Kern-Screens angleichen und Fehler beheben

Ziel: Die meistgenutzten Screens (voraussichtlich Erfassen, Buchungsliste, Übersicht; finale
Reihenfolge nach F5) entsprechen der Alt-App; Fehler der Kategorie A aus Phase 0 sind behoben.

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

Ziel: Alle übrigen Screens aus dem Katalog (Konten, Kategorien, Berichte/Diagramme,
Einstellungen, Backup, Dialoge) entsprechen der Alt-App. Danach endet A-1.

Aufgaben:
1. Wie Phase 3, Reihenfolge nach Katalog und F5. Diagramme nur, wenn F8 eine Bibliothek
   freigibt oder sie mit `Microsoft.Maui.Graphics` machbar sind.
2. Gesamtbericht `docs/angleichung/abschluss.md` mit Restabweichungen (ohne echte Daten).
3. `local/capture/` löschen (D10); Repo-Historie der Projekt-Branches mit der Ablage-Prüfung
   einmal vollständig prüfen.

Abnahme: wie Phase 3 für jeden verbleibenden Screen; Gesamtbericht vorhanden;
`local/capture/` leer; Historienprüfung ohne Treffer; Tobias bestätigt das Ende von A-1.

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
| Koordinator | opus | `docs/angleichung/`, Briefing-Status | plant, verteilt Screens, stoppt bei abort_if |
| Erfasser | sonnet | `tools/geraet/`, `tools/vergleich/`, `tools/szenarien/`, `docs/soll/`, `docs/vergleich/`, `local/capture/` | einziger Agent mit Gerätezugriff; erfasst Alt-App, führt Vergleiche für die Umsetzer aus |
| UI-Umsetzer | sonnet | `src/Haushalt.App/` | Screens angleichen, Testvariante |
| Core-Umsetzer | sonnet | `src/Haushalt.Core/`, `src/Haushalt.Data/`, `src/Haushalt.Import/`, `tests/` | Logik, Import-Korrekturen, Migrationen, Tests (nur bei Bedarf aktiv) |
| Reviewer | opus | nur Review-Bericht | frisch je Phasenende, bei jeder Änderung an `tools/geraet/` und mit Blick auf echte Daten in jedem Diff |

- Höchstens drei Umsetzungsagenten gleichzeitig; meist zwei (Erfasser + UI-Umsetzer).
- Nur der Erfasser bedient Geräte (eine Sperre, kein paralleles Tippen). Umsetzer fordern
  Vergleiche über `docs/vergleich/auftraege.md` an und lesen Bilder aus `local/capture/`.
- Alle Agenten dieses Projekts dürfen `local/capture/` lesen (A-1); keiner liest `data/`
  oder Backup-Dateien.
- Überwachung: lokaler Leitstand, für diesen Workspace nur Status (F9).
- Git: je Phase ein Branch `angleichung/phase-N`; Ablage-Prüfung vor jedem Commit; Push erst
  nach Tobias' Phasenfreigabe.

## 8. Risiken und offene Fragen

Risiken:
- Technik der Alt-App unbekannt → uiautomator-Dump liefert wenig Text und schwache
  Sperrwörter-Prüfung (D5). Folge: mehr Gewicht auf Screenshots; Strukturvergleich (D8.1)
  nur für die neue App voll nutzbar. In Phase 1 prüfen.
- Fehltipp verändert echte Daten der Alt-App. Gegenmittel: D1, D5, aktuelles Alt-App-Backup
  vor Phase 2.
- Premium-Screens nach Kündigung des Abos nicht mehr erfassbar (F2).
- Die vollständige Angleichung widerspricht teils bewussten Entscheidungen von Version 1 (Sofortbuchung,
  ≤ 3 Taps) (F6).
- Diagramme ohne Bibliothek aufwändig (F8).
- Budget 67 % liegt über einer Woche; Phasen 3 und 4 verteilen sich voraussichtlich über
  zwei bis drei Wochen. A-1 bleibt so lange offen.

Offene Fragen an Tobias:
- **F1** Ist die Alt-App genau die bisher genutzte Abo-App?
  Updates der Alt-App während des Projekts abschalten?
- **F2** Läuft das Abo noch, und bis wann? Erst nach Phase 2 kündigen?
- **F3** Schreibende Abläufe der Alt-App: vorführen (Standard) oder zusätzlich Emulator mit
  Testkonto und Testdaten?
- **F4** Welches Backup-Format nutzt der Import der Version 1 (Excel-Export oder Backup-Datei
  der Alt-App), und wo liegt der Code (in den lokalen Branches nicht gefunden)?
- **F5** Prioritäten: Welche Screens nutzt du täglich, welche selten, welche nie?
- **F6** Gleiche Bedienung auch dort, wo Version 1 bewusst schneller ist (Sofortbuchung per Kachel), oder
  diese Abweichungen behalten?
- **F7** Funktionen der Alt-App, die das alte Briefing ausschließt (Multi-Währung,
  Live-Kurse, Konto-Sync): weiter ausgeschlossen?
- **F8** Darf für Diagramme bzw. Pixel-Vergleich eine Abhängigkeit dazukommen (z. B.
  LiveCharts2), oder nur Bordmittel?
- **F9** Der Leitstand liest Pane-Inhalte. Lässt er sich für diesen Workspace auf Status
  ohne Inhalte beschränken? Sonst landen echte Werte aus Agentenausgaben dort (A-1 verbietet
  das).
- **F10** `docs/abgleich.md` mit echten Summen ist im GitHub-Repo. Entfernen und Historie
  bereinigen (deine Entscheidung, eigener Schritt)?

## 9. Wartung nach Abschluss

- Szenarien (`tools/szenarien`) und Testvariante bleiben: Bei jedem Update der neuen App laufen
  sie mit synthetischen Daten als Regressionstest.
- Soll-Beschreibungen in `docs/soll/` bleiben die Referenz, auch wenn die Alt-App weg ist.
- A-1 ist mit Phase 4 beendet. Weitere Aufnahmen echter Daten nur mit neuer Ausnahme.
- Geräte neu koppeln nach Wechsel von Handy oder WLAN: Tobias, dann `local/geraete.json`.
- Keystore sichern (unverändert aus dem alten Briefing).
- Zusatzfunktionen über ein neues Briefing (Ausblick in §6).

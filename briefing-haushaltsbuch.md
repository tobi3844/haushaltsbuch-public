---
briefing: 1
id: haushaltsbuch-altapp-angleichung
title: "Haushaltsbuch: Bedienung an die bisherige App angleichen"
created: 2026-11-03
repo: haushaltsbuch
workspace: haushaltsbuch-angleichung
data:
  class: rot
  route: gemischt
budget:
  total_pct: 70
  models: {koordinator: opus, umsetzung: sonnet, review: opus}
capabilities:
  ha: none
  internet: none
  ports: []
  secrets: []
  admin_steps:
    - "Android-Emulator einrichten: Windows-Hypervisor-Plattform aktivieren (Neustart), falls noch aus"
    - "WLAN-Debugging am Handy und am Demo-Gerät einschalten und mit dem PC koppeln (Pairing-Code)"
  hardware:
    - "Tobias' Android-Handy (adb über WLAN; nur Demo-Variante der neuen App wird erfasst)"
    - "Demo-Gerät für die Alt-App: Android-Emulator (Empfehlung) oder Zweitgerät, frisch, ohne echte Daten (offen, F3)"
  external_services: []
tobias_tasks:
  - {phase: 0, where: handy, what: "Fehlerliste der neuen App als Stichpunkte, ohne Beträge, Namen oder Buchungstexte"}
  - {phase: 0, where: pc, what: "Offene Fragen F1–F10 (Abschnitt 8) beantworten"}
  - {phase: 1, where: pc, what: "Emulator-Image mit Play Store herunterladen, Hypervisor aktivieren (admin)"}
  - {phase: 1, where: pc, what: "Demo-Gerät mit separatem Google-Testkonto einrichten, Alt-App installieren, ohne Anmeldung/Wiederherstellung"}
  - {phase: 1, where: pc, what: "Sichtprüfung: Alt-App auf dem Demo-Gerät ist leer, bevor ein Agent sie sieht"}
  - {phase: 1, where: pc, what: "Rot-Liste lokal als Hashes anlegen (eigene Kontonamen, häufige Empfänger, Arbeitgeber)"}
  - {phase: 1, where: handy, what: "WLAN-Debugging koppeln; Geräte-Kennungen in die lokale Gerätedatei eintragen lassen"}
  - {phase: 3, where: handy, what: "Für Gerätetests: Handy entsperrt, WLAN-Debugging an, dabei sein"}
  - {phase: 5, where: handy, what: "Backup der echten App ziehen, Release-Update der echten App selbst installieren, Parallelbetrieb"}
approvals: [annahme, phase-0, phase-1, phase-2, phase-3, phase-4, phase-5, push]
abort_if:
  - "Datenschleuse meldet einen Treffer oder kann einen Bildschirm nicht prüfen"
  - "Vordergrund-App oder Gerät steht nicht in der Positivliste"
  - "Alt-App zeigt auf dem Demo-Gerät Buchungen, die nicht im Demo-Katalog stehen"
  - "Alt-App verlangt Anmeldung, Abo-Wiederherstellung oder Datenwiederherstellung"
  - "Ein Agent bräuchte Zugriff auf data/, die echte Datenbank, den Excel-Export oder Daten der Alt-App"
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
(Vergleich Alt/Neu). Die Erfassung läuft ausschließlich mit erfundenen Demo-Daten.

## 2. Nicht-Ziele

- Keine echten Buchungen in Screenshots, Dumps, Prompts, Berichten oder im Repo.
- Kein Dekompilieren der Alt-App, kein Übernehmen ihrer Grafiken, Icons oder Schriften aus der
  APK. Nachgebildet wird das Erscheinungsbild mit eigenen bzw. freien Mitteln (D6).
- Kein Zugriff auf die Daten der Alt-App (kein Backup-Abzug, kein `run-as`, keine Dateien).
- Keine neue Datenmigration der Historie: Die drei Jahre sind schon lokal importiert
  (Phase 0 des ersten Briefings, `docs/phase-0-import.md`). Nur falls nötig: Ergänzung im
  Importer, lokal (D8).
- Keine Zusatzfunktionen (automatisches Erfassen u. a.) in diesem Briefing; nur Ausblick (§6).
- Keine Netzwerkfunktionen in der App, kein Play Store, kein iOS.
- Agenten entsperren keine Geräte und koppeln nicht neu.

## 3. Ausgangslage

- Repo `<PROJEKTE>\Haushaltsbuch` (privat auf GitHub). Branches: `master`, `core/phase-1`,
  `feat/app` (Worktree `Haushaltsbuch-app`), `review/phase1` (Worktree `Haushaltsbuch-review`).
- Projekte: `Haushalt.Core` (Domäne, Salden), `Haushalt.Data` (EF Core, SQLite, Migrations),
  `Haushalt.Import` (Excel → SQLite, nur PC), `Haushalt.App` (MAUI, Android, Paket
  `de.tobias.haushaltsbuch`). Tests mit xunit.
- Verbindliche Projektregeln: `docs/briefing.md` (E1–E8, Invarianten, Guardrails) und
  `CLAUDE.md`. Sie gelten weiter. Dieses Briefing ändert sie nicht.
- UI Version 1: Erfassen, Buchungsliste, Übersicht, Konten, Kategorien, Backup, Mehr
  (`docs/ui-entscheidungen.md` im App-Worktree). Bewusste Abweichungen von der Alt-App
  (z. B. Sofortbuchung per Kachel, ≤ 3 Taps) stehen dort. Ob sie bleiben: F6.
- Bekannte Fehler: laut Tobias „vieles“, Liste fehlt noch (Phase 0, Tobias-Aufgabe).
- adb-Deploy über WLAN funktioniert bereits (USB am Handy unzuverlässig).
- Wiederverwendet: Core/Data/Import unverändert, sofern die Angleichung nichts anderes verlangt;
  Backup/Restore der App; vorhandene Tests.
- Befund aus der Vorbereitung: `docs/abgleich.md` ist versioniert und enthält echte
  Summen und Salden (Rot). Nach AI-ROUTING §3.5 gehört das nicht ins GitHub-Repo. Bereinigung
  ist Tobias' Entscheidung (F10), nicht Teil der Umsetzung.

## 4. Architektur und Entscheidungen

**D1 – Erfassung der Alt-App nur auf einem Demo-Gerät.** Empfehlung: Android-Emulator (AVD
mit Play Store), gleiche Auflösung und Dichte wie Tobias' Handy, mit separatem
Google-Testkonto. Gründe: reproduzierbar, Snapshots als Ausgangszustand, kein Risiko für
echte Daten, kein zweites Gerät nötig. Alternativen: Zweitgerät (realistischer, aber
Kauf/Pflege) oder Zweitprofil auf Tobias' Handy (verworfen als Standard: Bildschirm und
Benachrichtigungen des Hauptprofils sind nah dran, Verwechslungsgefahr). Entscheidung: F3.

**D2 – Kein Konto, keine Wiederherstellung.** Die Alt-App wird auf dem Demo-Gerät nie mit
Tobias' Google- oder App-Konto verbunden. Grund: Android-Auto-Backup oder ein Sync der Alt-App
würde echte Buchungen zurückspielen. Folge: Premium-Funktionen sind dort evtl. gesperrt (F2).

**D3 – Demo-Katalog.** `testdata/demo-katalog.json` (versioniert, Grün): erfundene Konten,
Kategorien (Standardvorlagen der Alt-App), Buchungen über drei Monate inkl. Transfers.
Alle Empfänger und Notizen beginnen mit „Demo“. Derselbe Katalog wird in die Alt-App (per
adb-Eingabe auf dem Demo-Gerät) und in die Demo-Variante der neuen App (Seed beim ersten
Start) eingespielt. Damit zeigen Alt und Neu denselben Zustand und sind vergleichbar.

**D4 – Geräte-Werkzeug statt direktem adb.** Agenten rufen adb nur über
`tools/geraet/geraet.ps1` auf. Erlaubte Befehle: `geraete`, `foto`, `dump`, `tippen`,
`wischen`, `text`, `taste` (zurück, home), `starte <alias>`, `installiere-demo`. Ziel ist
immer eine Rolle (`demo` oder `handy`), nie eine freie Geräte-Kennung. Zuordnung Rolle →
Kennung steht in `local/geraete.json` (nicht versioniert). Fest gesperrt: `pm clear`,
`uninstall`, `run-as`, `pull`, `backup`, `shell` mit freiem Befehl, Installation eines
Pakets ohne `.demo`-Suffix auf der Rolle `handy`. Direkter `adb`-Aufruf ist in den
Berechtigungsregeln der Agenten verboten (Bereitstellung durch die Bridge).

**D5 – Datenschleuse vor jedem Bild.** Jeder `foto`/`dump`-Aufruf läuft lokal durch
`tools/geraet/schleuse.ps1`, bevor der Agent die Datei lesen darf:
1. Gerät und Rolle bekannt, sonst Abbruch.
2. Vordergrund-Paket (`dumpsys window`) in der Positivliste der Rolle: `demo` → Alt-App,
   `de.tobias.haushaltsbuch.demo`, Launcher; `handy` → nur `de.tobias.haushaltsbuch.demo`.
3. SystemUI-Demomodus aktiv (feste Uhrzeit, keine Benachrichtigungssymbole); Statusleiste
   wird zusätzlich abgeschnitten. Wischgesten aus der Statusleiste lehnt das Werkzeug ab.
4. Text des Bildschirms (Dump-Texte, bei dünnem Dump zusätzlich Windows-Texterkennung
   `Windows.Media.Ocr`, keine neue Abhängigkeit) wird geprüft: kein Treffer auf der
   Rot-Liste; auf Listen-Screens trägt jede Buchungszeile den Marker „Demo“.
5. Rot-Liste liegt nur als gesalzene Hashes in `local/rotliste.hash` (Tobias legt sie mit
   `tools/geraet/rotliste-anlegen.ps1` in seinem eigenen Terminal an). Kein Agent sieht
   Klartext. Die Schleuse gibt nur `ok` oder `gesperrt <Grund-Code>` aus, nie den Treffer.
6. Bei `gesperrt`: Bild und Dump sofort löschen, Gerät auf Home, Koordinator stoppt
   (abort_if), Push an Tobias.

Reihenfolge: Dump und Prüfung vor dem Foto. Freigegebene Dateien landen in `capture/`
(nicht versioniert).

**D6 – Optik angleichen, nichts übernehmen.** Farben, Abstände, Schriftgrößen, Anordnung werden
aus den Demo-Screenshots gemessen. Icons: Material-Symbole bzw. MAUI-Standardschrift, nach
Ähnlichkeit gewählt. Keine Assets aus der Alt-App.

**D7 – Vergleich in drei Ebenen.** Je Screen:
1. *Struktur* aus dem uiautomator-XML: Elementtypen, Texte, Reihenfolge, Bounds normiert auf
   den Bildschirm (Toleranz ±8 dp). Werkzeug `tools/vergleich` (Konsolenprojekt, nur BCL).
2. *Optik*: Screenshot-Paar gleicher Auflösung im selben Demo-Zustand, Bewertung durch den
   Agenten anhand einer Checkliste je Screen. Pixel-Diff nur, falls ohne neue Abhängigkeit
   machbar (sonst F8).
3. *Verhalten*: Szenarien `tools/szenarien/*.json` (Tippen/Wischen-Folgen) laufen auf Alt und
   Neu; verglichen werden erreichter Screen, Dialoge, Ergebnis im Listen-Screen.
Ergebnis je Screen: `docs/vergleich/<screen>.md` mit Abweichungen Klasse A (Funktion,
Navigation, fehlende Elemente) und Klasse B (Optik).

**D8 – Echte Daten bleiben lokal.** Die echte Datenbank der neuen App auf dem Handy und
`data/` am PC sieht kein Agent. Falls die Angleichung Felder braucht, die die Historie noch nicht
hat (z. B. Kategorie-Farben/-Icons wie in der Alt-App): Importer-Erweiterung, Tests nur mit
synthetischen Fixtures; Tobias führt den Import lokal aus; Agenten sehen nur Anzahl und
Fehler-Codes, keine Inhalte.

**D9 – Demo-Variante der neuen App.** Build-Konfiguration `Demo` mit ApplicationId
`de.tobias.haushaltsbuch.demo`, eigener Datenbank und Katalog-Seed. Sie wird neben der echten
App installiert und überschreibt sie nie. Alle Agenten-Tests auf Tobias' Handy laufen nur mit
ihr. Die echte App bekommt Updates nur in Phase 5, installiert von Tobias.

## 5. Sicherheit und Datenschutz

| Datenfluss | Klasse | Route |
|---|---|---|
| Code, Soll-Beschreibungen, Vergleichsberichte, Demo-Katalog | Grün | Cloud |
| Screenshots/Dumps vom Demo-Gerät nach Schleuse | Grün | Cloud |
| Screenshots/Dumps vor der Schleuse | Rot bis geprüft | lokal |
| Echte DB der neuen App, `data/`, Excel-Export, Alt-App mit echten Daten | Rot | nie gelesen |
| Rot-Liste | Rot | nur Hashes, lokal |
| Geräte-Kennungen | Gelb | nur `local/geraete.json`, nie im Prompt |
| Fehlerliste von Tobias | Grün, wenn ohne Beträge/Namen | Cloud |

| Bedrohung | Gegenmaßnahme | Restrisiko |
|---|---|---|
| Alt-App spielt echte Daten per Auto-Backup/Sync auf das Demo-Gerät | separates Google-Testkonto, keine Anmeldung (D2), Tobias' Sichtprüfung vor erstem Agentenzugriff, Schleuse Punkt 4 | Schleuse übersieht Text in Grafiken (Diagramme) |
| Agent fotografiert Tobias' Handy mit fremder App im Vordergrund | Vordergrund-Positivliste, Rolle `handy` nur Demo-Variante (D4, D5) | App-Wechsel zwischen Prüfung und Foto (Fenster < 1 s; Prüfung nach dem Foto wiederholen) |
| Benachrichtigungen mit privaten Inhalten im Bild | SystemUI-Demomodus, Statusleiste abgeschnitten, Wischen aus der Statusleiste gesperrt | Heads-up-Benachrichtigung trotz Demomodus; Schleuse prüft Text |
| Agent löscht oder überschreibt die echte App | Werkzeug sperrt `pm clear`, `uninstall`, Installation ohne `.demo` auf `handy` | keins bekannt, solange direkter adb-Aufruf verboten ist |
| Agent liest echte Daten am PC | Leserechte auf `data/` und `local/` verweigert; Rot-Liste nur gehasht | Agent mit Shell könnte Regeln umgehen; deshalb Review jeder Werkzeug-Änderung |
| Rot im GitHub-Repo | `capture/`, `local/`, `data/` in `.gitignore`; Secret-Scan vor Push; Review prüft Diffs auf Beträge außerhalb `testdata/` | bestehender Altbefund `docs/abgleich.md` (F10) |
| adb-Sitzung offen im WLAN | WLAN-Debugging nur während Testfenstern an (Tobias), Kopplung nur mit diesem PC, keine neuen eingehenden Ports am PC | Gerät erreichbar, solange WLAN-Debugging an ist |

Rechte: `ha: none`, `internet: none` (NuGet-Cache vorhanden; neue Pakete sind ohnehin
rückfragepflichtig), keine Ports, keine Secrets. Hardware und Admin-Schritte nur für adb und
Emulator, siehe Kopf.

## 6. Phasen

### Phase 0 – Bestandsaufnahme (nur lesen)

Ziel: Stand der neuen App und Fehlerbild kennen, ohne etwas zu ändern.

Aufgaben:
1. Code lesen: `Haushalt.App` (Views, ViewModels, Navigation), Core-API, Tests; Stand der
   Branches und Worktrees, was gemergt ist.
2. `docs/ui-entscheidungen.md`, Review-Ergebnisse Phase 1 und Abnahmestand aus
   `docs/briefing.md` §4 zusammenfassen.
3. `dotnet build` und `dotnet test` lesend ausführen, Ergebnis notieren.
4. Tobias' Fehlerliste einsortieren: Fehler (Bug) vs. Abweichung von der Alt-App.
5. Screen-Inventar der neuen App aus dem Code (Seiten, Dialoge, Navigation).
6. Bericht `docs/angleichung/phase-0-bestand.md`.

Kein Gerätezugriff in dieser Phase.

Abnahme: Bericht vorhanden mit Screen-Inventar, Build-/Teststatus, priorisierter
Fehlerliste (je Eintrag Ort im Code oder „unbekannt“), Liste offener Fragen; keine Änderung
außer dem Bericht.

**Budget:** 4 %

Meine Aufgaben: Fehlerliste schicken, Fragen F1–F10 beantworten.

Bei Fehlschlag: Build/Test rot → als Befund aufnehmen, nicht reparieren.

### Phase 1 – Sichere Erfassungsumgebung

Ziel: Geräte-Werkzeug, Datenschleuse, Demo-Gerät und Demo-Daten stehen und sind geprüft.

Aufgaben:
1. `tools/geraet/geraet.ps1` mit Rollen, Befehls-Positivliste und Sperren (D4), Unit-Tests
   für die Argumentprüfung (Pester oder Skript-Selbsttest, keine neue Abhängigkeit).
2. `tools/geraet/schleuse.ps1` (D5) und `rotliste-anlegen.ps1`.
3. Schleusen-Tests mit synthetischen Fixtures: Dumps/Bilder mit „echt wirkenden“ erfundenen
   Daten und eingetragenen Test-Hashes müssen `gesperrt` ergeben; Demo-Dumps `ok`.
4. `testdata/demo-katalog.json` (D3).
5. Demo-Variante der neuen App (D9) inkl. Seed aus dem Katalog.
6. Nach Tobias' Sichtprüfung: Alt-App auf dem Demo-Gerät per adb mit dem Katalog befüllen;
   danach Snapshot des Emulators als Ausgangszustand.
7. `.gitignore` um `capture/`, `local/` ergänzen.

Abnahme:
- Alle Schleusen-Tests grün; mindestens je ein Test für: fremdes Vordergrund-Paket,
  unbekanntes Gerät, Rot-Liste-Treffer, Buchungszeile ohne Marker, fehlender Demomodus.
- Werkzeug lehnt jeden gesperrten Befehl ab (Test je Befehl).
- Demo-Variante läuft auf dem Handy neben der echten App; echte App unverändert (Tobias
  bestätigt per Blick: Version, Buchungsanzahl).
- Alt-App auf dem Demo-Gerät zeigt genau die Katalog-Buchungen (Anzahl, Schleuse `ok`).

**Budget:** 9 %

Meine Aufgaben: Emulator/Hypervisor, Testkonto, Alt-App installieren, Sichtprüfung, Rot-Liste,
WLAN-Debugging koppeln (siehe Kopf).

Bei Fehlschlag: Alt-App lässt sich ohne Konto nicht sinnvoll nutzen oder zeigt nicht-leere
Daten → Stopp, Rückfrage (Alternative Zweitgerät, F3). Schleuse unzuverlässig bei der
Alt-App (z. B. dünner Dump) → OCR-Pfad; reicht das nicht, Stopp.

### Phase 2 – Alt-App erfassen, Soll-Beschreibung

Ziel: Vollständiger Screen-Katalog der Alt-App und je Screen eine Soll-Beschreibung.

Aufgaben:
1. Explorer-Lauf auf dem Demo-Gerät: ausgehend vom Startbildschirm alle erreichbaren Screens,
   Menüs, Dialoge, Tabs systematisch öffnen (Breitensuche, Zurück-Taste), je Screen Dump +
   Foto über die Schleuse.
2. Navigationsgraph `docs/soll/navigation.md` (Screen → Aktion → Screen).
3. Je Screen `docs/soll/<screen>.md`: Zweck, Elemente mit Typ/Text/Position, Farben (Hex,
   gemessen), Schriftgrößen, Gesten, leere Zustände, Fehlermeldungen, Eingabeprüfung.
4. Verhaltens-Szenarien für die Kernabläufe als `tools/szenarien/*.json` (Ausgabe erfassen,
   Einnahme, Transfer, bearbeiten, löschen, filtern, Zeitraum wechseln, Bericht öffnen).
5. Abgleich mit `docs/briefing.md`: Funktionen der Alt-App, die das alte Briefing
   ausgeschlossen hat (z. B. Multi-Währung), markieren; Tobias entscheidet (F7).
6. Premium-gesperrte Screens als „nicht erfassbar“ listen (F2).

Abnahme: Navigationsgraph ohne unbesuchte Kanten; Soll-Datei für jeden Screen im Graph;
mindestens 8 Szenarien laufen auf der Alt-App zweimal hintereinander mit gleichem Ergebnis;
Schleusen-Log ohne `gesperrt`; Tobias bestätigt den Screen-Katalog als vollständig
(oder nennt Lücken).

**Budget:** 13 %

Meine Aufgaben: Katalog durchsehen (Handy, Markdown in der Claude-App), Prioritäten setzen.

Bei Fehlschlag: Explorer findet Screens nicht (Gesten, versteckte Menüs) → Tobias beschreibt
den Weg, Agent erfasst danach.

### Phase 3 – Kern-Screens angleichen und Fehler beheben

Ziel: Die meistgenutzten Screens (voraussichtlich Erfassen, Buchungsliste, Übersicht; finale
Reihenfolge nach F5) entsprechen der Alt-App; Fehler der Kategorie A aus Phase 0 sind behoben.

Aufgaben:
1. Je Screen: Soll lesen → Umsetzung in `Haushalt.App` → Demo-Variante auf dem Demo-Gerät
   (Emulator) → Vergleich D7 → Bericht → nachbessern, bis Abnahme je Screen erfüllt.
2. Fehlerbehebung aus Phase 0 mit Regressionstest, wo Geldlogik betroffen (Pflicht laut
   Guardrails).
3. Änderungen an Core/Data nur über den Core-Umsetzer, mit Tests; Schemaänderung nur als
   EF-Migration.
4. Abschluss je Screen auch auf Tobias' Handy (Demo-Variante, Rolle `handy`).

Abnahme je Screen: 0 offene Abweichungen Klasse A; Klasse B nur mit Begründung im Bericht
(z. B. D6 Icon-Ersatz); alle Szenarien des Screens laufen auf Neu mit gleichem Ergebnis wie
auf Alt; `dotnet test` grün. Gesamt: Tobias bestätigt auf dem Handy „fühlt sich an wie die
Alt-App“ für jeden Kern-Screen.

**Budget:** 21 %

Meine Aufgaben: Testfenster am Handy (entsperrt, WLAN-Debugging an), Bestätigung je Screen.

Bei Fehlschlag: Abweichung technisch nicht machbar in MAUI (z. B. spezielle Animation) →
Begründung, Alternative, Tobias entscheidet. Budget überschritten → Stopp nach Screen.

### Phase 4 – Restliche Screens angleichen

Ziel: Alle übrigen Screens aus dem Katalog (Konten, Kategorien, Berichte/Diagramme,
Einstellungen, Backup, Dialoge) entsprechen der Alt-App.

Aufgaben: wie Phase 3, Reihenfolge nach Katalog und F5. Diagramme nur, wenn F8 eine
Bibliothek freigibt oder sie mit MAUI-Grafik (`Microsoft.Maui.Graphics`) machbar sind.

Abnahme: wie Phase 3 für jeden verbleibenden Screen; Gesamtbericht
`docs/angleichung/abschluss.md` mit Restabweichungen.

**Budget:** 17 %

Meine Aufgaben: wie Phase 3.

Bei Fehlschlag: wie Phase 3; nicht erfassbare Premium-Screens werden nach Tobias'
Beschreibung umgesetzt oder gestrichen.

### Phase 5 – Abnahme und Übergabe an die echte App

Ziel: Release-Build der angeglichenen App ersetzt die echte App ohne Datenverlust.

Aufgaben:
1. Alle Szenarien auf dem Demo-Gerät und dem Handy (Demo-Variante) als Gesamtlauf.
2. Release-APK mit dem bestehenden Keystore (signiert von Tobias, Keystore nie im Repo).
3. Migrationstest mit synthetischer Kopie: Datenbank im Schema von Version 1 → neue Version,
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
Handy auswerten oder geteilte Kassenbons), wiederkehrende Buchungen, Budgets. Dafür gelten
dieselben Regeln: Auswertung nur auf dem Gerät, keine Inhalte in Prompts, Tests mit
synthetischen Benachrichtigungen. Benachrichtigungszugriff wäre eine neue Android-Berechtigung
und braucht eine eigene Sicherheitsbetrachtung.

## 7. Rollen und Agenten

| Rolle | Modell | Darf schreiben | Aufgabe |
|---|---|---|---|
| Koordinator | opus | `docs/angleichung/`, Briefing-Status | plant, verteilt Screens, stoppt bei abort_if |
| Erfasser | sonnet | `tools/geraet/`, `tools/vergleich/`, `tools/szenarien/`, `testdata/`, `docs/soll/`, `docs/vergleich/`, `capture/` | einziger Agent mit Gerätezugriff; erfasst Alt-App, führt Vergleiche für die Umsetzer aus |
| UI-Umsetzer | sonnet | `src/Haushalt.App/` | Screens angleichen, Demo-Variante |
| Core-Umsetzer | sonnet | `src/Haushalt.Core/`, `src/Haushalt.Data/`, `src/Haushalt.Import/`, `tests/` | Logik, Migrationen, Tests (nur bei Bedarf aktiv) |
| Reviewer | opus | nur Review-Bericht | frisch je Phasenende und bei jeder Änderung an `tools/geraet/` |

- Höchstens drei Umsetzungsagenten gleichzeitig; meist zwei (Erfasser + UI-Umsetzer).
- Nur der Erfasser bedient Geräte (eine Sperre, kein paralleles Tippen). Umsetzer fordern
  Vergleiche über eine Auftragsdatei `docs/vergleich/auftraege.md` an.
- Kein Agent liest `data/`, `local/` oder die echte App.
- Überwachung und Lageberichte: lokaler Leitstand, kein Kontingent.
- Git: je Phase ein Branch `angleichung/phase-N`; Push erst nach Tobias' Phasenfreigabe.

## 8. Risiken und offene Fragen

Risiken:
- Technik der Alt-App unbekannt → uiautomator-Dump liefert wenig Text. Folge: mehr
  Gewicht auf Screenshots und OCR; Strukturvergleich (D7.1) nur für die neue App voll nutzbar.
  In Phase 1 prüfen.
- Premium-Screens ohne Abo nicht erfassbar; nach Kündigung des Abos gar nicht mehr (F2).
- Die vollständige Angleichung widerspricht teils bewussten Entscheidungen von Version 1 (Sofortbuchung,
  ≤ 3 Taps) (F6).
- Diagramme ohne Bibliothek aufwändig (F8).
- Emulator auf dem PC braucht RAM/CPU neben Strata; nicht gleichzeitig mit großen lokalen
  Modelljobs laufen lassen.
- Budget 70 % liegt über einer Woche; Phasen 3 und 4 verteilen sich voraussichtlich über
  zwei bis drei Wochen.

Offene Fragen an Tobias:
- **F1** Ist die Alt-App genau die bisher genutzte Abo-App, in der
  Version, die du nutzt? Updates der Alt-App während des Projekts abschalten?
- **F2** Läuft das Abo noch, und bis wann? Welche Screens sind nur mit Abo sichtbar und dir
  wichtig? Dürfen diese ohne Erfassung nach deiner Beschreibung gebaut werden?
- **F3** Demo-Gerät: Emulator (Empfehlung), Zweitgerät oder Zweitprofil auf deinem Handy?
  Hast du ein separates Google-Testkonto oder legst eines an?
- **F4** Export-Möglichkeiten der Alt-App: Gibt es außer dem Excel-Export einen Import
  (CSV/Backup), mit dem der Demo-Katalog schneller eingespielt werden kann? Synchronisiert die
  Alt-App über ein eigenes Konto?
- **F5** Prioritäten: Welche Screens nutzt du täglich, welche selten, welche nie?
- **F6** Gleiche Bedienung auch dort, wo Version 1 bewusst schneller ist (Sofortbuchung per Kachel), oder
  diese Abweichungen behalten?
- **F7** Funktionen der Alt-App, die das alte Briefing ausschließt (Multi-Währung,
  Live-Kurse, Konto-Sync): weiter ausgeschlossen?
- **F8** Darf für Diagramme bzw. Pixel-Vergleich eine Abhängigkeit dazukommen (z. B.
  LiveCharts2, im alten Briefing für Phase 2 genannt), oder nur Bordmittel?
- **F9** Welche bekannten Fehler sind am dringendsten (Phase 0 Liste)? Gibt es Fehler, die
  echte Daten betreffen (falsche Salden)? Dann vor der Angleichung beheben.
- **F10** `docs/abgleich.md` mit echten Summen ist im GitHub-Repo. Entfernen und
  Historie bereinigen (deine Entscheidung, eigener Schritt)?

## 9. Wartung nach Abschluss

- Demo-Gerät (Emulator-Snapshot) und Demo-Katalog bleiben erhalten: Bei jedem Update der neuen
  App laufen die Szenarien als Regressionstest (`tools/szenarien`, Erfasser oder von Hand).
- Ändert sich die Alt-App nicht mehr (Abo gekündigt, Updates aus), bleibt die Soll-Beschreibung
  in `docs/soll/` die Referenz.
- Rot-Liste bei Bedarf ergänzen (`rotliste-anlegen.ps1`, nur Tobias).
- Geräte neu koppeln nach Wechsel von Handy oder WLAN: Tobias, dann `local/geraete.json`.
- Keystore sichern (unverändert aus dem alten Briefing).
- Zusatzfunktionen über ein neues Briefing (Ausblick in §6).

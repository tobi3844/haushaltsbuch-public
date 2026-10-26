# UI-Entscheidungen (Phase 1)

Eigentümer: UI-Agent (`src/Haushalt.App`). Grundlage: Briefing §4 Phase 1, `docs/core-api.md` v0.3.

## 1. Erfassung: wie der Weg zustande kam

Ausgangspunkt war das Abnahmekriterium, nicht ein Layout: **typische Ausgabe in < 5 s,
≤ 3 Taps, Tastatur direkt auf dem Betragsfeld.**

Zählweise: Ein Tap ist eine Berührung, die navigiert, auswählt oder bestätigt. Ziffern auf
der Tastatur sind Eingabe, keine Taps (sonst wäre schon „12,50“ nicht erfüllbar).

Rückwärts gerechnet blieb nur eine Form übrig:

1. Jede Angabe, die bei einer typischen Ausgabe gleich ist, muss vorbelegt sein:
   Art = Ausgabe, Datum = heute, Konto = Standardkonto. Kein Tap dafür.
2. Der Betrag muss ohne Tap tippbar sein. Also ist **Erfassen der erste Tab und die
   Startseite**, das Betragsfeld hat beim Erscheinen den Fokus, die Zifferntastatur ist offen.
3. Bleibt die Kategorie. Ein separater „Speichern“-Knopf hätte einen Tap gekostet, ohne
   Information zu liefern. Deshalb **bucht das Antippen einer Kategorie-Kachel sofort.**
4. Damit die Kachel ohne Scrollen sichtbar ist, liegt das Raster direkt unter dem Betrag
   und die Activity nutzt `adjustResize`: Bei offener Tastatur bleiben 2–3 Kachelreihen
   (8–12 Kategorien) sichtbar. Die Reihenfolge kommt aus `GetChoicesForEntryAsync`
   (häufig/zuletzt benutzt zuerst), die typische Kategorie steht also oben.
5. Sofortbuchen macht Fehltipper teuer. Gegenmittel: Snackbar „Gebucht: −12,50 € ·
   Lebensmittel — RÜCKGÄNGIG“ für 6 s (Soft-Delete). Tippen ohne Betrag bucht nicht,
   sondern zeigt „Bitte zuerst einen Betrag eingeben“. Ein Doppeltipp bucht nur einmal
   (der Befehl läuft nicht parallel).

Ergebnis:

| Situation | Taps |
|---|---|
| App ist offen auf „Erfassen“ (nach jeder Buchung bleibt sie dort, Fokus wieder im Betrag) | **1** (Kachel) |
| Kaltstart vom Homescreen | **2** (App-Symbol, Kachel) |
| App kommt nach > 2 min aus dem Hintergrund | **2** (sie springt selbst auf „Erfassen“) |
| App kommt nach < 2 min zurück und stand auf einem anderen Tab | **3** (App, Tab „Erfassen“, Kachel) |
| Kategorie nicht in den sichtbaren Reihen | + Scrollen, Kachel |

Zeitbudget (Schätzung, auf dem Gerät zu messen): Kaltstart ~1,5–2 s, Betrag tippen
~1,5 s, Kachel ~0,5 s → rund 4 s. Der kritische Posten ist der Kaltstart; wenn er auf dem
Gerät länger dauert, ist das der erste Ansatzpunkt (Release-Build mit AOT, siehe offen).

Abweichungen kosten bewusst je einen Tap: Datum (Chip, nativer Datumsdialog), Konto (Chip,
Auswahlliste), Einnahme/Umbuchung (Umschalter oben), Notiz/Empfänger/Tags (Chip klappt
Felder auf, Empfänger mit Vorschlägen). Bei Umbuchung zeigt das Raster die Zielkonten,
Antippen bucht ebenso sofort.

Verworfen:

- **Eigener Ziffernblock statt System-Tastatur**: optisch näher am Briefing („Ziffernblock
  zuerst“), aber der Prompt verlangt ausdrücklich die Tastatur auf dem Betragsfeld, und
  ein eigener Block braucht Platz, den das Kachelraster braucht.
- **Kategorie als Liste/Picker**: mindestens zwei Taps (öffnen, wählen) plus Speichern.
- **Erfassung als FAB-Dialog über der Liste**: kostet einen Tap auf den FAB, bevor die
  Tastatur kommt.
- **Kategorie zuerst, dann Betrag**: Die Tastatur müsste nach der Kachel erst
  erscheinen, und Speichern bräuchte einen eigenen Tap.

## 2. Navigation

Shell mit vier Tabs: **Erfassen** (Start) · **Buchungen** · **Übersicht** · **Mehr**
(Konten, Kategorien, Sicherung und Export). Bearbeiten-Seiten werden auf den Tab gelegt.
Bearbeiten einer Buchung nutzt dieselbe Seite wie die Erfassung (gleiches Raster, gleiche
Chips), dort wählt die Kachel nur aus und „Speichern“ schreibt.

## 3. Weitere Bildschirme

- **Buchungen**: nach Monat gruppiert, Suche (Service-Semantik: Notiz, Empfänger, Tag,
  Betrag), Filter-Chips Zeitraum/Konto/Kategorie, Nachladen in 100er-Seiten.
  Wischen nach rechts löscht (mit Rückgängig), nach links oder Antippen bearbeitet. Mit
  Kontofilter zeigen Beträge das Vorzeichen aus Kontosicht (`SignedCentsFor`), ohne
  Kontofilter erscheinen Umbuchungen ohne Vorzeichen.
- **Übersicht**: Monat blätterbar, Einnahmen/Ausgaben/Saldo des Monats, Kategorien als
  Liste mit Balken (`ProgressBar`, kein Chart-Framework), Kontostände zum Monatsende und
  Gesamt. Tippen auf eine Kategorie öffnet die Buchungsliste mit Monat und Kategorie als
  Filter. Ist ein Export fällig (`ExportRecommended`), steht oben ein Hinweis.
- **Stammdaten**: Konten/Kategorien anlegen, umbenennen, archivieren, löschen (nur
  unbenutzt), Sortieren per Drag-and-drop (lange drücken). Konto: Art, Anfangssaldo
  (darf negativ sein), Standardkonto. Kategorie: Name, Farbe aus fester Palette; das
  Icon-Feld wird beim Speichern unverändert durchgereicht.
- **Sicherung und Export**: „Backup exportieren“ (`ExportBackupAsync` in den Cache, dann
  Teilen-Dialog), CSV-Export (Teilen), „Backup-Datei einspielen“ (Dateiauswahl → Kopie im
  Cache → Bestätigung → Restore), Liste der automatischen Sicherungen zum Wiederherstellen.
  Während des Restores deckt eine modale Seite die ganze App ab (keine anderen
  Service-Aufrufe, auch nicht die Tagessicherung beim Fortsetzen). Danach laden alle
  Ansichten neu.

## 4. MVVM-Aufbau

- `CommunityToolkit.Mvvm` 8.4.2 (im Briefing §5 freigegeben), keine weiteren Pakete.
- Je Bildschirm ein ViewModel; Seiten enthalten nur Bindings. Code-behind beschränkt sich
  auf: ViewModel an `OnAppearing` durchreichen, Fokus/Tastatur des Betragsfelds,
  Weiterleitung von Ereignissen, die kein Command anbieten (`SwipeItem`, `ReorderCompleted`).
- Formatierung (Beträge, Vorzeichen, Datum, Farben) liegt in Zeilen-ViewModels.
  Geld bleibt `long` in Cent; Eingaben gehen durch `Money.TryParse`, Ausgaben durch
  `Money.Format`. Der einzige `double` ist die Balkenlänge (Anteil 0..1, nur Anzeige).
- Datenänderungen laufen über eine `DataChangedMessage`; jede Ansicht lädt beim nächsten
  Erscheinen neu. „Heute“ kommt aus `TimeProvider`.
- Fachfehler (`DomainException`) werden als Dialog mit der deutschen Meldung gezeigt,
  alle anderen Exceptions ebenfalls angezeigt und protokolliert, nicht verschluckt.

## 5. Plattform-Entscheidungen

- `android:allowBackup="false"`: Die Datenbank geht nicht in Googles Cloud-Backup
  (Briefing: keine Cloud). Rückgängig machbar, falls Tobias das anders will.
- Keine `INTERNET`-Permission im Manifest (Debug-Builds ergänzen sie für den Debugger
  automatisch, Release-Builds nicht).
- Hochformat fest, `SupportedOSPlatformVersion` 26 (Android 8).
- Oberfläche immer de-DE, unabhängig von der Gerätesprache.

## 6. Offen

- Abnahme auf echtem Gerät (Bedienbarkeit, 5-s-Messung) steht aus, siehe Abnahmeliste.
- Release-Signatur (Keystore) und AOT-Release-Build für schnelleren Kaltstart.
- `Haushalt.App` ist nicht in `Haushaltsbuch.slnx` eingetragen (Datei gehört nicht dem
  UI-Agent). Ohne MAUI-Workload würde ein Root-`dotnet build` sonst brechen; App-Build
  separat: `dotnet build src/Haushalt.App -f net10.0-android`.
- Keine Unit-Tests für ViewModels: `tests/` gehört dem Core-Agent. Die ViewModels hängen
  nur an Interfaces (`IDialogService`, `INavigationService`, `IFileService`, Core-Services)
  und sind damit testbar, sobald ein Testprojekt vereinbart ist.

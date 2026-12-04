# Anim Browser Next — Neubau im eigenen Repo (Design)

Stand: 2026-12-03 · Status: Entwurf zur Freigabe · Vorbild: Pose Browser 6.x (`SuitIThub/PoseBrowser`)

## 1. Absicht und Warum

Der Anim Browser (Modul der Suite `HS2-Sandbox`, `src/AnimBrowser`, v1.4.0, ~17.5k Zeilen) wird so erneuert wie der
Pose Browser: eigenes Repo, neue Oberfläche, bessere Bedienung, und Funktionen aus dem Pose Browser, soweit sinnvoll.

Was den Nutzer heute stört:
- **Reihenfolge im Ordner:** Karten werden nach Namen sortiert (`AnimDisplayCatalog.CompareEntries`). Zusammengehörige
  Animationen („Fast Loop“ m/f, „Slow Loop“ m/f) werden in der Masse verstreut. Die Zipmods haben eine sinnvolle
  Reihenfolge, die verloren geht.
- **Gruppieren/Zusammenlegen von Kategorien** ist „UI/UX-technisch furchtbar und unübersichtlich“ (angedockter
  Review-Bereich, Aktionsleisten im Baum, vier Arten von Zusammenlegung).
- **Der Baum** ist „komisch und unflexibel“. Ursache (aus den Daten des Nutzers): Studio legt Paar-Animationen nach
  Geschlecht getrennt ab (z. B. Gruppe 7 = Männer, Gruppe 8 = Frauen, gleiche Kategorie- und Animationsnummern,
  `7/201/0` ↔ `8/201/0`). Der Nutzer hat das mit 64 Zusammenlegungen, 135 Umbenennungen und **4.637 gebündelten
  Karten** von Hand rückgängig gemacht (`anim_browser_groups.json`, 750 KB).
- **Übersetzungen** sind inkonsistent (heute live über XUnity bei jedem Start, ohne festen Speicher).
- **FK/IK** lässt sich vom Browser aus nicht abschalten.

Arbeitsweise des Nutzers: Mischung aus Durchklicken (er ahnt, wo etwas liegt) und sehr häufig Suche. Tags, Favoriten
und Filter sind erwünscht.

## 2. Ziele, Nicht-Ziele, Anti-Ziele

**Ziele**
- Eigenes Repo, Aufbau und Werkzeuge wie der Pose Browser (Build, Tests, CI-Release, Update-Check).
- Drei-Spalten-Fenster im Stil des Pose Browsers; Umsortieren des Baums in der **Mittelspalte**.
- Neuer Bibliotheks-Baum (§6): automatische Grundordnung, beliebig verschachtelbare eigene Ordner, Originalansicht.
- Mod-Reihenfolge innerhalb eines Ordners als Standard.
- Tags, Favoriten, Filter, Suche über alles.
- Feste, konsistente Übersetzungen.
- FK / IK / FK+IK je Figur im Steuerbereich.
- History (Undo/Redo je Figur) und Stash wie im Pose Browser.
- Smart Capture für Thumbnails (HS2/AI).
- Minimieren zum Logo mit Radialmenü, Hotkeys, eingebautes Handbuch, Plugins-Tab.
- **Geringer Einrichtungsaufwand für frische Installationen:** ohne eine einzige Nutzeraktion ein brauchbarer Baum
  mit m/f-Karten und sinnvoller Reihenfolge.

**Nicht-Ziele (in diesem Projekt)**
- **Animierte Hover-Vorschau** (Smart Capture nimmt einen Durchlauf als Sprite-Sheet auf, Kamera folgt wandernden
  Figuren) → eigenes **Folgeprojekt** direkt danach. Der Thumbnail-Speicher wird so angelegt, dass pro Eintrag später
  eine zweite Datei (Sheet) danebenliegen kann (§9).
- KK (net35) — entfällt. KK-Nutzer bleiben auf der alten Version aus HS2-Sandbox.
- HS2Wiki-Registrierung — ersetzt durch das eingebaute Handbuch.
- Gemeinsames Code-Repo mit dem Pose Browser (siehe §4, Ansatz B) — später möglich.

**Anti-Ziele (Fehlschlag, auch wenn es technisch läuft)**
- Organisation des Nutzers geht verloren: Zusammenlegungen, Umbenennungen, Karten, Thumbnails (1.982 Dateien),
  Prioritätsliste, Optionen.
- Eine Animation ist im neuen Baum nicht mehr auffindbar (jede Studio-Animation muss in der Bibliothek **und** in der
  Originalansicht erreichbar sein).
- Neue Nutzer müssen erst stundenlang Karten bündeln, bevor der Browser brauchbar ist.
- Spürbare Ruckler: Leerlauf-Kosten des Fensters höher als beim Pose Browser, Scrollen durch große Ordner ruckelt,
  Katalog-Analyse blockiert den Hauptthread.
- Das Anwenden gebündelter Karten verhält sich anders als heute (§7.2).

## 3. Rahmenbedingungen

- **Repo:** lokal `H:/Dateien/Dokumente/Repos/AnimBrowser`, GitHub `SuitIThub/AnimBrowser` (privat angelegt, wie beim
  Pose Browser). Entsteht per History-Filter aus `HS2-Sandbox` (`src/AnimBrowser`, `targets/{HS2,AI,KKS}/AnimBrowser`,
  `docs/AnimBrowser-*.md`, diese Spec), damit die Geschichte erhalten bleibt. Das HS2-Sandbox-Repo selbst wird in
  diesem Projekt **nicht** verändert (wie beim Pose Browser-Split).
- **Spiele:** net472 — HS2 (Haupt-Testziel), AI, KKS. `LangVersion latest`, keine net35-Rücksichten. Spielspezifisches
  über `#if HS2 / AI / KKS`.
- **Gleiche Identität:** DLL-Namen (`HS2Sandbox.AnimBrowser.dll`, `AISandbox.AnimBrowser.dll`,
  `KKSSandbox.AnimBrowser.dll`) und Plugin-GUIDs (`com.hs2.sandbox.animbrowser`, `com.ai.sandbox.animbrowser`,
  `com.kks.sandbox.animbrowser`) bleiben, damit BepInEx-Konfig und Hotkeys erhalten bleiben. Neue Version: **2.0.0**.
- **Daten:** in `BepInEx/config/com.hs2.sandbox/`. Bestehende Dateien (`anim_browser_groups.json`,
  `anim_browser_options.json`, `studio_character_priority.json`) werden **gelesen, nie überschrieben**; neue
  Informationen in neuen Dateien (§10). Die alte DLL funktioniert dadurch weiter mit ihrem alten Stand (Rückweg).
- **Thumbnails:** `UserData/com.hs2.sandbox/anim_thumbnails` bleibt der Ort; vorhandene Bilder werden weiter genutzt.
- **Code-Herkunft (Ansatz A, §4):** Gerüst aus dem Pose Browser kopiert, Anim-Fachlogik aus dem alten Anim Browser
  übernommen.
- **Testen im Spiel ist teuer** (~8 min pro Neustart): engine-freie Logik mit Unit-Tests abdecken, Spieltests bündeln.

## 4. Ansätze (wie gebaut wird)

**A) Pose-Browser-Gerüst + Anim-Kern übernehmen** — *gewählt (Nutzer).*
Aus dem Pose Browser kopiert: `src/Core` (aktuellster Stand), `Layout/`, `Ui/Kit`, `Ui/Style`, Galerie (justified
rows), Inspektor mit Tabs, Mittelspalten-Ansichten, Handbuch (Parser + Ansicht), Smart Capture (`Model/Capture`,
`SceneSnapshot`, Dialog), History/Stash-Speicher, Minimiert-Logo + Radialmenü, Update-Check, Plugins-Tab, Build-Skript,
Tests-Projekt, CI-Workflow. Aus dem alten Anim Browser übernommen: Katalog lesen (`AnimCatalogService`,
`AnimCatalogResolve`), Abspielen (`AnimPlaybackService`, `AnimControlCapabilities`), Rollen-Erkennung
(`AnimGroupDetector`, `AnimGroupHeuristics`), Gruppen-Anwendung (`ApplyGroupPhase`/`ApplyGroupMember`/
`ApplySlotStream`), Strichfiguren-Vorschau (`AnimPreview*`), Prioritätsliste. Neu: Oberfläche, Baum-Modell,
Daten-Übernahme, Übersetzungs-Cache, FK/IK, History-Zustände.
Trade-off: Core/UI-Bausteine liegen doppelt in zwei Repos; Korrekturen dort von Hand übertragen.

**B) Wie A, plus gemeinsames Code-Repo (Submodule/NuGet)** — verworfen für jetzt: Pose Browser müsste umgebaut werden,
Builds/Releases komplizierter, Kopplung zwischen den Browsern. Später nachrüstbar.

**C) Kompletter Neubau ohne alten Anim-Code** — verworfen: Abspielen, Erkennung und Vorschau enthalten mühsam
gefundenes Studio-Wissen; Neuschreiben bringt alte Fehler zurück.

## 5. Fenster-Aufbau

Wie der Pose Browser (drei Spalten, Seitenspalten einklappbar, Breiten ziehbar und gespeichert):

```
┌ ▶ Anims ············· [● Mia] [John] ··· ↶ ↷ ? ⋯ ─ ┐
│ SUCHE/FILTER  │ GALERIE / ANSICHT            │ INSPEKTOR          │
│ ⌕ Suche       │ Ordnerpfad › Basic   ⇅ Mod   │ [Auswahl|Steuerung|│
│ Tags-Chips    │ ▭▭ ▭(m f) ▭(in loop out) ▭   │  History|Chars|    │
│ ★ Favoriten   │ ▭▭▭ ▭ ▭                      │  Plugins]          │
│ ⏱ Zuletzt     │                              │ Bild, Name, Tags,  │
│ ▾ Bibliothek  │                              │ Rollen-Knöpfe,     │
│   ▸ Special H │                              │ Aktionen           │
│   ▸ Mein Ordner│                             │                    │
│ [Bibliothek|Original]                        │                    │
└───────────────┴──────────────────────────────┴────────────────────┘
```

- **Kopfzeile:** Icon + Titel, Figuren-Reiter (Ziel der Anwendung, aktive Figur), Undo/Redo, `?` (Handbuch),
  `⋯`-Menü (Bibliothek ordnen, Smart Capture, Tag-Kategorien, Katalog neu laden, Einstellungen, Hilfe), Minimieren.
  Elemente, die nicht passen, wandern ins `⋯`-Menü.
- **Linke Spalte:** Suchfeld, Tag-Filter-Chips (Modell wie Pose Browser: Kategorien, Klick = muss, Rechtsklick = darf
  nicht, Trefferzahlen), Favoriten, Zuletzt benutzt, Baum mit Umschalter Bibliothek | Original.
- **Mitte:** Galerie des gewählten Ordners **oder** eine Ansicht: *Bibliothek ordnen* (§6.4), Tag-Prüfansicht,
  Handbuch, Smart-Capture-Fortschritt.
- **Rechts (Inspektor), Tabs:**
  - *Auswahl* — eine Animation / eine Karte: großes Thumbnail (Hover = Strichfiguren-Vorschau), Name (umbenennbar,
    Original darunter), Pfad im Katalog, Tags, Favorit, Rollen-Knöpfe (m/f/m2…, in/loop/out), Anwenden, Thumbnail
    aufnehmen, Karte bearbeiten (Mitglieder, Rollen), Karte auflösen. Mehrere: Anzahl, Sammel-Tags, Bündeln zu
    einer Karte (mit Rollen-Prüfung inline, kein separater Review-Bereich), Thumbnails aufnehmen.
  - *Steuerung* — Abspiel-Steuerung (§7.3); zusätzlich als schwebendes Fenster wie heute (auch bei geschlossenem
    Browser, Hotkey).
  - *History* — Undo/Redo und Stash (§7.4).
  - *Chars* — Prioritätsliste für Mehrfach-Anwendung (bestehende `studio_character_priority.json`).
  - *Plugins* — XUnity AutoTranslator (Übersetzen an/aus, übersetzte Namen zeigen), weitere nach Bedarf.
- **Entfällt:** angedockte Kettenfenster (Controls/Characters/Options/Help/Review), Baum-Aktionsleiste,
  Inhalts-Aktionsleiste, „AB“-Chip, Grid/List-Umschalter (ersetzt durch Zoom + eingeklappte Spalten, wie Pose Browser).

## 6. Bibliothek (Baum)

### 6.1 Zwei Ansichten
- **Original:** Studios Rohkatalog, Gruppe → Kategorie → Animation, unverändert (Namen übersetzt, Umbenennungen
  angewendet). Immer verfügbar; garantiert, dass nichts verloren geht.
- **Bibliothek:** die geordnete Ansicht = automatische Grundordnung (§6.2) + Abweichungen des Nutzers (§6.3).
  Jede Kategorie des Rohkatalogs erscheint in der Bibliothek **genau einmal** (entweder an ihrem automatischen Platz
  oder in einem eigenen Ordner) — keine Duplikate, keine Verluste. Ein Test sichert das ab.

### 6.2 Automatische Grundordnung (ohne Nutzeraktion)
Wird beim Katalog-Laden im Hintergrund-Thread berechnet (Ergebnis gecacht, nur bei geändertem Katalog neu).
1. **Geschlechts-Paare von Gruppen:** zwei Gruppen werden als m/f-Paar erkannt, wenn ihre Kategorien und
   Animationsnummern weitgehend übereinstimmen (Schwelle einstellbar, Startwert ≥ 80 % gemeinsamer
   Kategorie/Nummer-Paare) und eine sich als männlich, die andere als weiblich einordnen lässt (Gruppenname, z. B.
   男/女/Male/Female, oder Studio-Konvention). Das Paar erscheint als **ein** Gruppenknoten, gleich nummerierte
   Kategorien werden vereint.
2. **Automatische Karten:** in einem Paar werden Animationen mit gleicher Kategorie + Nummer zu einer m/f-Karte.
   Zusätzlich läuft die vorhandene Namens-Erkennung (`AnimGroupDetector`/`AnimGroupHeuristics`) für in/loop/out und
   Mehrfach-Rollen innerhalb einer Kategorie.
2b. **Rollen-Aufteilung innerhalb einer Gruppe** (zweiter Erkenner, *Nutzerentscheidung: gehört in den Neubau, als
   letzter Baustein vor dem Release*). Studio trennt Rollen auch über Kategorien derselben Gruppe. Muster aus den
   Daten des Nutzers (~750 seiner Karten):
   - m/f-Kategorien mit festem Nummern-Abstand (Gruppe 15, Waffen: Kategorie 32 ↔ 50, Abstand 18);
   - Zweier-Aufteilung in zwei Kategorien (Gruppen 9, 18, 32, 34, 14);
   - 3P/4P/5P-Rollen über 3–5 Kategorien (Gruppen 29, 30, 10, 737).
   Erkennung über übereinstimmende Animationsnummern/-anzahlen zwischen Kategorien plus Namens-Hinweise
   (Geschlecht, Rollennummer). Ergebnis: Kategorien-Verbund + Karten mit Rollen (Geschlecht, Ordinal). Gleiche
   Regeln wie 1–2: Schwellen einstellbar, im Ordnen-Modus sichtbar und einzeln ablehnbar, Ablehnungen gespeichert,
   engine-freie Tests mit den Mustern aus der Nutzerdatei.
3. **Gleichnamige Kategorien** innerhalb eines Gruppenknotens werden zusammengelegt.
4. **Ebenen mit genau einem Kind** werden übersprungen (der Knoten zeigt dann direkt den Inhalt).
Jede automatische Entscheidung ist im Ordnen-Modus (§6.4) sichtbar und einzeln rückgängig zu machen („nicht
zusammenlegen“, „Karte auflösen“); diese Ablehnungen werden gespeichert.

### 6.3 Abweichungen des Nutzers
- **Eigene Ordner, beliebig verschachtelt.** Ein Ordner enthält Verweise auf Rohgruppen, Rohkategorien,
  automatische Gruppenknoten und weitere Ordner. Was in einen Ordner gezogen wird, verschwindet von seinem
  automatischen Platz. Ordner löschen → Inhalt kehrt an den automatischen Platz zurück.
- **Zusammenlegen** (ersetzt die bisherigen cm/mg/mgc/Bucket-Alias-Regeln durch zwei Verbund-Arten):
  - **Kategorie-Verbund:** mehrere Kategorien als **eine** Kategorie (Liste von Rohkategorien + Name).
  - **Gruppen-Verbund:** beliebig viele Gruppen (Rohgruppen oder automatische Paare) als **ein** Knoten; darin werden
    Kategorien mit gleichem (übersetztem/umbenanntem) Namen automatisch vereint, einzelne Kategorien lassen sich wie
    heute herausziehen oder zusätzlich vereinen. Nötig, weil der Nutzer z. B. „Special H“ = Gruppen 7, 26, 8, 27 und
    „Insertion“ = 6 Gruppen hat. *(Meine Festlegung: folgt aus „nichts darf verloren gehen“.)*
- **Umbenennen** jedes Knotens und jeder Karte.
- **Karten:** eigene Karten (Mitglieder + Rolle je Mitglied: Geschlecht, Ordinal, Phase) haben Vorrang vor
  automatischen; abgelehnte automatische Karten bleiben abgelehnt.
- **Reihenfolge:** eigene Ordner und Knoten per Ziehen sortierbar; Rohknoten standardmäßig nach Name.

### 6.4 Ordnen-Modus (Mittelspalte)
Ersetzt Review-Bereich und Baum-Aktionsleisten. Öffnet über `⋯` → „Bibliothek ordnen“ oder Rechtsklick im Baum.
```
┌ Bibliothek ordnen ─────────────────────────── [Fertig] ┐
│ ORIGINAL (Studio)            │ BIBLIOTHEK               │
│ ⌕ filtern                    │ ▾ Special H  (auto ✓ m/f) │
│ ▸ 7 H男 (auto → Special H)   │   ▸ Basic ⧉ (3 vereint)  │
│ ▸ 8 H女 (auto → Special H)   │ ▾ 📁 Mein Ordner          │
│ ▸ 26 …                       │    ▸ 📁 Unterordner       │
│                              │ + Ordner                  │
│ Auswahl: 3 Kategorien  [Zusammenlegen…] [In Ordner…]   │
└────────────────────────────────────────────────────────┘
```
- Links Rohkatalog (mit Hinweis, wo jeder Knoten in der Bibliothek landet), rechts die Bibliothek.
- Ziehen von links/rechts nach rechts = verschieben; Mehrfachauswahl mit Strg/Shift; Aktionen beziehen sich auf die
  Auswahl und erklären, warum sie gegebenenfalls nicht möglich sind (statt still nichts zu tun).
- Automatische Knoten tragen ein „auto“-Abzeichen mit Erklärung beim Überfahren und „Rückgängig“-Knopf.
- Änderungen werden **gesammelt** und erst mit „Fertig“ übernommen (ein Schreibvorgang, ein Baum-Neuaufbau);
  „Abbrechen“ verwirft alles (Prinzip der bisherigen `AnimMergeReviewTransaction` bleibt).
- Karten bündeln/auflösen geschieht in der Galerie/im Inspektor, nicht im Ordnen-Modus.

### 6.5 Reihenfolge in der Galerie
- Standard **Mod-Reihenfolge:** Rohgruppe, Rohkategorie, dann Studio-`sort`-Feld der Animation (falls vorhanden,
  `TryGetAnimeSort`), sonst Animationsnummer (= Reihenfolge der Zipmod-Liste). Eine Karte steht an der Position
  ihres ersten Mitglieds. Bei vereinten Kategorien: nach Reihenfolge der Quellen, innerhalb nach Mod-Reihenfolge.
- Umschalter in der Galerie-Kopfleiste: Mod-Reihenfolge | Name | Zuletzt benutzt (gespeichert je Ansicht).

### 6.6 Suche und Filter
- Suche über **alle** Animationen: übersetzter Name, Originalname, eigener Name, Pfad (Gruppe/Kategorie). Treffer in
  der Galerie mit Pfad-Zeile; der Baum zeigt Trefferzahlen und blendet leere Zweige aus.
- Tags (Modell, Kategorien und Filter-Chips wie Pose Browser) an Animationen und Karten; Karten-Tags gelten für die
  Karte. Favoriten an Animationen und Karten. „Zuletzt benutzt“ aus der History.
- **Tag-Vorschläge** für den Kaltstart: aus Namen/Pfaden (Wortliste mit Standard-Tags wie Loop, Idle, Walk, Dance,
  Sit, Lie …; übersetzte Namen einbezogen), Bestätigung nur per Klick, Tag-Prüfansicht in der Mittelspalte (wie
  Pose Browser). Die Ähnlichkeits-Stufe des Pose Browsers (Posendaten) entfällt.

## 7. Verhalten

### 7.1 Anwenden
Klick auf eine Animation = auf alle ausgewählten Figuren anwenden (wie heute). Klick auf eine Karte = Rollen-
Verteilung (§7.2). Rechtsklick/Strg/Shift/Checkbox = auswählen ohne Anwenden (wie Pose Browser). Vor/Zurück-Knöpfe
in der Galerie-Kopfleiste und Hotkeys (nächste/vorige/zufällige im aktuellen Ordner).

### 7.2 Gruppen-Anwendung (unverändert übernehmen)
Logik aus `AnimBrowserWindow.Grouping.cs` (`ApplyGroupPhase`, `ApplyGroupMember`, `ApplySlotStream`,
`ResolveGenderChars`): m-Rollen an Männer, f-Rollen an Frauen nach Prioritätsliste, Ordinal m2/f2 an die zweite
Figur, unbekannte Rollen an alle, Phasen-Knöpfe wechseln alle Beteiligten, Einzel-Rollenknöpfe wenden nur diese
Rolle an, Reihum-Verteilung bei mehr Varianten als Figuren. Automatische Karten verhalten sich genauso.

### 7.3 Steuerung
Wie heute: Tempo (Regler + Eingabe), Pause/Play, Zeit-Scrubben, Loop erzwingen, Animation neu starten, alle in der
Szene neu starten, geladene Elemente zeigen, Zusammenfassen nach Nähe. **Neu:** je Figur Schalter **FK**, **IK** und
**FK+IK aus/an** (Studio-API `OCIChar.ActiveKinematicMode` bzw. Spiel-Entsprechung), Zustand aus Studio gelesen,
damit die Anzeige stimmt, wenn der Nutzer in Studio umschaltet.

### 7.4 History und Stash (wie Pose Browser)
- Je Figur Undo/Redo-Verlauf. Ein Schritt = Animation (Gruppe/Kategorie/Nummer), Tempo, Pause, Zeit, Loop erzwingen,
  FK/IK-Zustand. *(Meine Festlegung: damit ein Undo die Figur wirklich zurückbringt.)*
- Ein Schritt entsteht beim Anwenden einer Animation/Karte und bei FK/IK-Änderungen; Tempo/Zeit-Änderungen werden zu
  einem Schritt zusammengefasst (Builder legt die Entprellung fest).
- Stash: Einträge mit ★ anheften, aus einem History-Eintrag in den Stash kopieren, „nach Anwenden entfernen“,
  schwebendes Stash-Fenster + Hotkey — wie Pose Browser 6.0.
- „Zuletzt benutzt“ (Baum) speist sich aus der History.

### 7.5 Übersetzungen
- Fester Cache `anim_name_translations.tsv` (Original → Übersetzung), Logik wie Pose Browser: gibt AutoTranslator den
  Originaltext zurück (weiterhin CJK), gilt es als fehlgeschlagen — nicht speichern, beim nächsten Start erneut
  versuchen; solche Einträge beim Laden verwerfen.
- Vorrang: eigener Name > Cache > Live-Übersetzung > Original. Anzeige schaltbar (übersetzt/original); Suche findet
  beides.

### 7.6 Thumbnails und Smart Capture
- Vorhandene Thumbnails werden weiter genutzt. Galerie zeigt echte Seitenverhältnisse.
- **Smart Capture (HS2/AI)**, übernommen aus dem Pose Browser (Rahmen aus Knochen, Blickwinkel, Format 16:9/1:1/9:16,
  Szenen-Schnappschuss und Wiederherstellung, Start-Dialog mit Kamera-Reglern und Live-Vorschau, Augen zur Kamera,
  Umfang = Auswahl, sonst aktuelle Ansicht). Anim-spezifisch: Animation bzw. Karte (alle Rollen auf passende Figuren)
  anwenden, warten, bis die Physik sich beruhigt hat, Standbild **aus der Mitte des Durchlaufs**; Rahmen aus den
  Knochen über mehrere Zeitpunkte des Durchlaufs, damit nichts abgeschnitten wird. Bei Karten mit Phasen: Bild aus der
  Loop-Phase.
- **KKS:** bisherige manuelle Aufnahme (Core `ThumbnailCaptureSession`) bleibt dort der Weg.
- Strichfiguren-Hover-Vorschau bleibt Standard und unverändert.

### 7.7 Minimieren, Hotkeys, Handbuch, Update
- Minimieren zu einem schwebenden Logo (eigenes Anim-Icon, Stil wie Pose-Browser-Mannequin) mit Radialmenü:
  vorige/nächste/zufällige Animation, Favorit umschalten, Pause/Play, Neu starten, Smart Capture der aktuellen
  Animation, Fenster wiederherstellen. Verschiebbar, Zustand gespeichert.
- Hotkeys über Configuration Manager, **ohne Standardbelegung** (wie Pose Browser); vorhandene Hotkeys bleiben.
- Eingebautes Handbuch (Format/Parser aus dem Pose Browser), Englisch, Seiten und Bilder neu für den Anim Browser;
  Inhalt aus `docs/AnimBrowser-HS2Wiki-Manual.md` als Ausgangspunkt. `?`-Sprungmarken an wichtigen Stellen.
- Update-Check gegen die neueste Release von `SuitIThub/AnimBrowser`, Update-Chip in der Kopfzeile; CI erstellt
  Releases aus Tags `v<version>` (wie Pose Browser).

## 8. Performance
Wie Pose-Browser-Vorgabe: Fenster im Leerlauf nicht teurer als dort; Galerie virtualisiert; Katalog-Analyse
(Paare, Karten, Übersetzungs-Abgleich, Tag-Vorschläge) im Hintergrund-Thread mit Cache; keine pro-Frame-Allokationen
im Zeichnen; Studio-Auswahl/FK-IK-Zustand gedrosselt abgefragt (nicht jeden Frame).

## 9. Vorbereitung Folgeprojekt (animierte Vorschau)
Thumbnail-Speicher je Eintrag mit stabilem Schlüssel (wie heute `ThumbnailKey`), sodass später neben `<key>.png`
eine `<key>.sheet.jpg` + Metadaten liegen kann. Keine weitere Arbeit daran in diesem Projekt.

## 10. Daten

| Datei | Status |
|---|---|
| `anim_browser_groups.json` | **nur lesen** (einmalige Übernahme), bleibt unverändert liegen |
| `anim_browser_options.json` | lesen für Übernahme (Fenster, Optionen); neue Optionen in `anim_browser_next_options.json` |
| `studio_character_priority.json` | weiter genutzt (gemeinsam mit Pose Browser, wie heute) |
| `anim_library.json` *(neu)* | eigene Ordner, Verbünde, Umbenennungen, eigene Karten, Ablehnungen automatischer Entscheidungen, Sortierung |
| `anim_tags.tsv`, `anim_tag_categories.tsv`, `anim_favorites.tsv` *(neu)* | Tags, Kategorien, Favoriten |
| `anim_name_translations.tsv` *(neu)* | Übersetzungs-Cache |
| `anim_browser_history.v1.gz`, `anim_stash.json` *(neu)* | History, Stash |
| `anim_library_auto.cache` *(neu)* | Cache der automatischen Grundordnung (verwerfbar) |

Schlüssel einer Animation: Rohreferenz `Gruppe/Kategorie/Nummer` wie bisher (`AnimCatalogRef`). Verweise auf
Animationen, die im Katalog fehlen (Mod entfernt), bleiben gespeichert und werden nicht angezeigt; kehrt die Mod
zurück, ist alles wieder da.

**Übernahme (einmalig, beim ersten Start, mit Hinweis in der Oberfläche):**
- `displayGroups` → Karten. Ist eine alte Karte **identisch** mit einer automatischen (gleiche Mitglieder, gleiche
  Rollen), wird sie nur als Bestätigung gezählt, nicht als eigene Karte gespeichert — so bleibt sie „lebendig“ und
  bekommt z. B. neue Varianten nach einem Mod-Update. Abweichende Karten werden eigene Karten (Vorrang).
  *(Meine Festlegung.)* `displayNames` → Umbenennungen.
- Option `hideNonStudioCatalogAnimations` wird als Filter übernommen (gilt in Bibliothek und Original).
- Alte und neue DLL tragen denselben Dateinamen; Installation ersetzt die alte Datei (README/Release-Notes sagen das
  wie beim Pose Browser).
- `treeMerges` → Bibliothek: Gruppen-Zusammenlegungen werden zu Gruppenknoten (bzw. bestätigen eine automatische
  Paarung), Kategorie-Zusammenlegungen und Bucket-Aliase zu Kategorie-Verbünden, herausgezogene Kategorien an ihren
  automatischen Platz. Ziel: **die Bibliothek zeigt nach der Übernahme dieselbe Struktur wie der alte Baum.**
  Was sich nicht 1:1 abbilden lässt, wird protokolliert und im Ordnen-Modus markiert.
- Engine-freier Test mit der echten Datei des Nutzers (anonymisierte Kopie als Testdatei) vergleicht alten und neuen
  Baum.

## 11. Was der Builder entscheidet
- Aufteilung in Teilschritte/Releases, Klassen- und Dateistruktur, wie viel alter Code 1:1 vs. überarbeitet übernommen
  wird.
- Genaue Schwellen der Paarerkennung (Startwert in §6.2), Wortliste der Tag-Vorschläge, Entprellung der History.
- Formate der neuen Dateien (Konvention Pose Browser: TSV für Listen, JSON für Strukturen).
- Gestaltung des Anim-Icons (dem Nutzer zur Abnahme zeigen).
- Ob NGW einen Animations-Knopf hat, den man wie beim Pose Browser (`GlobalSearchBridge.OpenTab`) umleiten kann —
  prüfen; falls ja, gleiche Lösung als Plugins-Tab-Option.
- Seitenliste des Handbuchs (dem Nutzer zur Bestätigung vorlegen, wie beim Pose Browser).

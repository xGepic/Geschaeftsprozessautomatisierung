---
version: 1
slug: "gen-kern-components-pages-prueffall-razor-d0b7b363"
primary_target: "src/Eingangsrechnungen.Kern/Components/Pages/Prueffall.razor"
related_targets: ["src/Eingangsrechnungen.Kern/Components/Pages/Prueffaelle.razor","src/Eingangsrechnungen.Kern/wwwroot/app.css"]
---

# Prüfoberfläche und Anwendungsrahmen

Scope: ganze Kern-Oberfläche (Vorgänge, Prüffälle, Prüffall, Audit-Trail, Läufe, Dashboard); Leitseite ist der Prüffall. Mode: Operate.
Aufgabe: Sachbearbeiter vergleichen Beleg und Felder, korrigieren, geben frei oder lehnen mit Begründung ab; viele Fälle am Tag, Bearbeitungszeit wird gemessen.

## Direction contract

THESIS: Jeder Prüffall ist ein abgelegter Beleg in einem Ordner. Abschnitte und Prüfgründe sind farbige Registerreiter an der rechten Kante, die man anspringt. Verweigert wird das generische Admin-Layout mit Seitenleiste und weißen Karten.

OWN-WORLD: Ordnerkarton-Grau als Grund (#e9e6df), Leitz-Blau (#1f3a68) für Kopfleiste und Struktur, weißes Rückenschild mit Lieferant, Nummer und Betrag in der Kopfleiste. Registerreiter in Signalfarben mit fester Bedeutung: Gelb = im Bild nicht bestätigt, Rot = Prüfregel verletzt, Grün = erledigt/freigeben, Grau = neutral. Jeder Zustand trägt zusätzlich ein Zeichen (◐ gelb, ✕ rot, ✓ grün). Ecken 2 px, Haarlinien statt Schatten, Systemschrift Segoe UI, tabellarische Ziffern.

STORY: Der Sachbearbeiter sieht sofort, warum der Fall hier liegt, springt über den Reiter zum betroffenen Abschnitt, vergleicht das Feld mit der umrahmten Fundstelle im Beleg und entscheidet unten in der festen Aktionsleiste.

FIRST VIEWPORT: Blaue Kopfleiste 56 px mit Navigation und Rückenschild rechts. Darunter links der Beleg (ca. 600 px, weiß), rechts die Feldspalte auf hellem Karton mit Titel, Prüfgründen als gelb/rot gerandete Zeilen und den Abschnitten; an der rechten Kante die Registerreiter. Unten eine feste Aktionsleiste: Freigeben (grün, primär) links, Korrektur prüfen daneben, Ablehnen abgesetzt rechts, rot umrandet.

FORM: Ordner und Register, Platz 4 der eigenen Liste, seed:4563f6ff9beea07e. Übernommen: abgesetztes Ablehnen (Konsole), registerhaltiger Beleg-Feld-Vergleich (Folio), ein Spaltenraster für alle Felder (Raster), Zustände als Form und Farbe (Belichtungsprotokoll).

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance

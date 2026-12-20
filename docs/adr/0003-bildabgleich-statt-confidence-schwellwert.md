---
status: accepted
---

# Bildabgleich statt Confidence-Schwellwert

Ob ein Vorgang ohne Menschen gebucht wird, entscheidet nicht mehr die Selbsteinschätzung des Modells, sondern eine nachvollziehbare
Bestätigung jedes kritischen Feldes. Ein Weg für alle PDFs und Scans: Docling erzeugt Text (Textschicht oder Tesseract-OCR), ein
Modell (`qwen3.6:27b`) liest daraus die Rechnung als JSON aus. Danach schreibt ein zweites, kleines Dokumentmodell (DeepSeek-OCR) die
Seitenbilder ab, ohne die ausgelesenen Werte zu kennen. Der Kern sucht jeden Wert eines kritischen Feldes nach festen Regeln in diesem
Text. Gebucht wird nur, wenn alle vorhandenen kritischen Felder so bestätigt sind und keine
Prüfregel verletzt ist; sonst wird der Vorgang Prüffall, die unbestätigten Felder sind markiert.

Die Token-Wahrscheinlichkeiten eines Modells sind reproduzierbar, aber nicht erklärbar: Sie entstehen nicht aus definierten Regeln,
trennen richtig und falsch je nach Eingabe (Text oder Bild) unterschiedlich gut und verschieben sich mit jedem Modell-Update. Eine
Buchung ließe sich damit nur statistisch begründen („das Modell war sicher genug“), nicht im Einzelfall. Für eine Produktivumgebung
reicht das nicht.

## Considered Options

- **Confidence-Schwellwert je Modell (bisher):** verworfen, siehe oben; dazu kleines → großes Modell mit Eskalation, Kalibrierung je Modell.
- **Wert vorgeben, finden lassen:** Das Prüfmodell bekommt jeden Wert, sucht ihn im Seitenbild (Rechteck) und schreibt den Ausschnitt
  ab. Zuerst gewählt, weil die Fundstelle zeigt, *wo* der Wert steht. Nach dem [Spike](../spike-pruefmodell.md) verworfen: DeepSeek-OCR
  lieferte über Ollama oft das Rechteck einer anderen Zeile oder keins, bestätigte nur ein Drittel der richtigen Werte und brauchte
  viermal so lange wie das Abschreiben der Seite. Gewählt ist damit das blinde Abschreiben; die Fundstelle für den Sachbearbeiter
  liefert weiter Docling.
- **Allgemeines großes Bildmodell als Prüfer (qwen3.6:27b, Gemma 4):** verworfen; dieselbe Familie wie Schritt 1 bzw. zweites großes
  Modell neben 27b in 24 GB, das bei jeder Rechnung umgeladen werden müsste.
- **Lernschleife (Few-Shot mit Korrekturen):** entfernt. Sie hätte den geprüften Schritt 1 mit jeder Korrektur verändert, die Messung
  verkompliziert (zweites Lesen, Lieferantenzuordnung über den gelesenen Namen) und ist für die Sicherheit nicht nötig.

## Consequences

- Vision-Pipeline, `auto`-Auswahl, Eskalation, Schwellwerte, Kalibrierung, Few-Shot und die Lerneffekt-Messung entfallen samt Code; die
  Tickets sind als ersetzt markiert. Korrekturen werden weiter gespeichert und bilden das Korrektur-Testset.
- Zwei Modellaufrufe pro Rechnung (Auslesen, Abgleich) statt ein bis drei. DeepSeek-OCR (~3B, geladen 7,4 GB) passt nicht neben
  `qwen3.6:27b` in 24 GB: Ollama lädt je Rechnung um (laut Spike rund 12 s, siehe [Spike](../spike-pruefmodell.md)).
- Scans hängen jetzt an Tesseract: Was die OCR nicht erkennt, kann Schritt 1 nicht auslesen.
- Fehler, die DeepSeek-OCR und Schritt 1 *gleich* machen, bleiben unerkannt. Gemessen wird das im Evaluationslauf (Fehler, die der
  Abgleich bestätigt hat), nicht angenommen.
- Fast-Path bleibt unverändert: Das XML ist maßgeblich, es gibt nichts im Bild zu bestätigen.

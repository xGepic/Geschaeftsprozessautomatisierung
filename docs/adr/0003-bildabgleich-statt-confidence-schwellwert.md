---
status: accepted
---

# Bildabgleich statt Confidence-Schwellwert

Ob ein Vorgang ohne Menschen gebucht wird, entscheidet nicht mehr die Selbsteinschätzung des Modells, sondern eine nachvollziehbare
Bestätigung jedes kritischen Feldes. Ein Weg für alle PDFs und Scans: Docling erzeugt Text (Textschicht oder Tesseract-OCR), ein
Modell (`qwen3.6:27b`) liest daraus die Rechnung als JSON aus. Danach sucht ein zweites, kleines Dokumentmodell (DeepSeek-OCR) jeden
Wert eines kritischen Feldes im Seitenbild und schreibt ab, was an der gefundenen Stelle steht. Der Kern vergleicht das Abgeschriebene
mit dem ausgelesenen Wert nach festen Regeln. Gebucht wird nur, wenn alle vorhandenen kritischen Felder so bestätigt sind und keine
Prüfregel verletzt ist; sonst wird der Vorgang Prüffall, die unbestätigten Felder sind markiert.

Anlass war die erste Kalibrierung (17.12.2026): Die Token-Wahrscheinlichkeiten sind reproduzierbar, aber nicht erklärbar, trennen
richtig und falsch je nach Pipeline sehr unterschiedlich (Median richtig/falsch beim großen Modell: Vision 0,94/0,25, OCR 0,79/0,61)
und verschieben sich mit jedem Modell-Update. Eine Buchung ließ sich damit nur statistisch begründen („das Modell war sicher genug“),
nicht im Einzelfall. Die Sicherheit kam ohnehin überwiegend aus den Prüfregeln, nicht aus dem Schwellwert.

## Considered Options

- **Confidence-Schwellwert je Modell (bisher):** verworfen, siehe oben; dazu kleines → großes Modell mit Eskalation, Kalibrierung je Modell.
- **Blind nachlesen:** Das Prüfmodell liest die kritischen Felder ohne Vorgabe selbst aus, der Kern vergleicht. Unabhängiger, weil das
  Modell keinem vorgegebenen Wert zustimmen kann. Verworfen zugunsten von „Wert vorgeben, finden lassen“, weil die Fundstelle im Bild
  für den Sachbearbeiter zeigt, *wo* der Wert steht. Das Zustimmungsrisiko wird dadurch begrenzt, dass das Modell abschreiben muss, was
  an der Stelle steht, und der Kern vergleicht – nicht das Modell.
- **Allgemeines großes Bildmodell als Prüfer (qwen3.6:27b, Gemma 4):** verworfen; dieselbe Familie wie Schritt 1 bzw. zweites großes
  Modell neben 27b in 24 GB, das bei jeder Rechnung umgeladen werden müsste.
- **Lernschleife (Few-Shot mit Korrekturen):** entfernt. Sie hätte den geprüften Schritt 1 mit jeder Korrektur verändert, die Messung
  verkompliziert (zweites Lesen, Lieferantenzuordnung über den gelesenen Namen) und ist für die Sicherheit nicht nötig.

## Consequences

- Vision-Pipeline, `auto`-Auswahl, Eskalation, Schwellwerte, Kalibrierung, Few-Shot und die Lerneffekt-Messung entfallen samt Code und
  Tickets. Korrekturen werden weiter gespeichert und bilden das Korrektur-Testset.
- Zwei Modellaufrufe pro Rechnung (Auslesen, Abgleich) statt ein bis drei. DeepSeek-OCR (~3B) passt neben `qwen3.6:27b` in den
  Grafikspeicher, umgeladen wird nicht.
- Scans hängen jetzt an Tesseract: Was die OCR nicht erkennt, kann Schritt 1 nicht auslesen.
- Fehler, die DeepSeek-OCR und Schritt 1 *gleich* machen, bleiben unerkannt. Gemessen wird das im Evaluationslauf (Fehler, die der
  Abgleich bestätigt hat), nicht angenommen.
- Fast-Path bleibt unverändert: Das XML ist maßgeblich, es gibt nichts im Bild zu bestätigen.

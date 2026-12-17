# 20: Pipeline-Vergleich

**What to build:** Evaluationsläufe vergleichen die beiden Pipelines (OCR+LLM und Vision) über digitale Dokumente und Scans, jeweils mit kleinem und großem Modell. Die ZUGFeRD-Dateien dienen dabei als Realitätscheck. Das Dashboard zeigt in einem eigenen Abschnitt, welcher Ansatz wann besser ist. Das Ergebnis entscheidet, ob die Voreinstellung `auto` bleibt.

**Blocked by:** 05 (Scans, Datensatz und ZUGFeRD-Realitätscheck), 10 (OCR-Pfad und Pipeline-Wahl), 19 (Dashboard: Vorher-Nachher)

**Status:** in-progress (Code und Dashboard-Abschnitt fertig, Messläufe stehen aus)

- [ ] Läufe über den Testteil für jede Kombination aus Pipeline (`ocr` oder `vision`), Dokumentform (digital oder Scan) und Modell (klein oder groß)
- [ ] Der ZUGFeRD-Realitätscheck läuft über beide Pipelines und beide Modelle. Das eingebettete XML wird dabei ignoriert, die Dateien werden wie normale PDFs ausgelesen.
- [x] Der Dashboard-Abschnitt zeigt pro Kombination Precision und Recall der Felder, Laufzeit und Automatisierungsquote
- [ ] Die Entscheidung über die Voreinstellung der Pipeline ist mit Begründung in der SPEC nachgetragen
- [ ] Optional: dasselbe mit der Modellfamilie Gemma 4 (`gemma4:e4b → gemma4:26b`)

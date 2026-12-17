# 23: Ein Auslese-Weg: Docling-Text und ein Modell

**What to build:** Alle PDFs und Scans nehmen denselben Weg: Docling (Textschicht oder Tesseract-OCR) → `qwen3.6:27b` liest aus. Entfernt wird alles, was ADR 0003 ersetzt: Vision-Pfad und `auto`-Auswahl, kleines und großes Modell mit Eskalation, Schwellwerte und Kalibrierung, Few-Shot-Beispiele und die Lerneffekt-Messung. Bis Ticket 25 den Bildabgleich bringt, entscheiden nur die Prüfregeln (Vorgänge ohne Verstoß werden gebucht).

**Blocked by:** None - can start immediately

**Status:** ready

- [ ] Eine Einstellung `Extraktion:Modell` statt `KleinesModell`, `GrossesModell`, `Pipeline` und `Schwellwerte`; Evaluationslauf mit Override `modell`
- [ ] Extraktionsdienst: `/auslesen` ohne Pipeline-Wahl und ohne Beispiele; Scans laufen über Docling-OCR (Teststelle 2 mit einem gescannten Generator-Dokument)
- [ ] Kern: kein Eskalationsschritt, keine Confidence-Entscheidung, keine Few-Shot-Auswahl; Modell-Wahrscheinlichkeiten bleiben gespeichert
- [ ] Kalibrierung entfernt: Endpunkt `/api/laeufe/{id}/kalibrierung`, Code, Tests, Anzeige in `/laeufe`
- [ ] Lerneffekt entfernt: Kennzahl, Dashboard-Abschnitt, Generator-Option `--lerneffekt`, Vorlage `schwierig`, Skript `lerneffekt`
- [ ] Pipeline-Vergleich aus dem Dashboard entfernt
- [ ] Die Evaluationsläufe der verworfenen Kalibrierung sind aus der Datenbank gelöscht
- [ ] README beschreibt den neuen Weg; alle Tests grün

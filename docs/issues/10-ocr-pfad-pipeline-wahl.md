# 10: OCR-Pfad und Pipeline-Wahl

**What to build:** Der Python-Dienst kann Dokumente zusätzlich über OCR und Layout-Analyse auslesen. Docling erzeugt Markdown für das Modell, und zu jedem Feld werden die Koordinaten seiner Fundstelle auf der Seite zurückgegeben. Im Kern wählt eine Einstellung die Pipeline: `ocr`, `vision` oder `auto`. Bei `auto` nimmt ein Dokument mit Textschicht den OCR-Pfad, ein Scan den Vision-Pfad.

**Blocked by:** 03 (Durchstich: Upload bis Buchung)

**Status:** done; Vision-Pfad und Pipeline-Wahl entfernt mit 23 (ADR 0003), der OCR-Pfad ist der einzige Weg

- [x] Docling (Version festgelegt) mit Tabellenstruktur in TableFormer `ACCURATE` und Tesseract CLI `deu` aus `tessdata_best`. Das Layout-Modell läuft auf CUDA.
- [x] Bei digitalen PDFs wird die Textschicht genutzt, nur Scans und Bildbereiche gehen in die OCR
- [x] Das Modell bekommt Docling-Markdown, mit demselben Prompt und demselben Schema wie im Vision-Pfad
- [x] Die Antwort enthält zu den Feldern die Koordinaten aus dem DoclingDocument, soweit zuordenbar
- [x] Der Kern wählt die Pipeline per Einstellung, Voreinstellung ist `auto`. Die genutzte Pipeline wird am Vorgang gespeichert.
- [x] Tests an Teststelle 2 lassen Docling echt auf einigen festen Generator-Dokumenten laufen, mit einer Attrappe der Modell-API

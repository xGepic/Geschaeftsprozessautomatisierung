# 14: Fast-Path XRechnung und ZUGFeRD

**What to build:** XRechnungen (UBL und CII) und ZUGFeRD/Factur-X-PDFs werden ohne Modell erkannt und direkt aus dem XML ausgelesen. Sie durchlaufen danach dieselben Prüfregeln wie alle anderen Rechnungen. Ungültiges XML und unbekannte Versionen werden ein Prüffall, nicht verworfen.

**Blocked by:** 03 (Durchstich: Upload bis Buchung), 07 (Auslesebedingte Prüfregeln)

**Status:** done

- [x] XML-Dateien werden an Wurzelelement und Namespace erkannt (UBL Invoice/CreditNote, CII). Das Profil wird über `CustomizationID` bzw. `GuidelineSpecifiedDocumentContextParameter/ID` per Präfix bestimmt.
- [x] Bei PDFs werden die eingebetteten Dateien `factur-x.xml`, `zugferd-invoice.xml`, `ZUGFeRD-invoice.xml` und `xrechnung.xml` mit PdfPig gefunden
- [x] Ein eigenes XPath-Mapping bildet CII und UBL auf das Rechnungsschema ab
- [x] Geprüft wird gegen das XML-Schema (XSD). Ungültiges XML oder eine unbekannte Version führt zum Prüffall.
- [x] Rechnungen ohne Positionen (nur Summen je Steuersatz) werden akzeptiert, die Positionsregeln entfallen dann
- [x] Fast-Path-Vorgänge sind als solche gekennzeichnet und überspringen den Python-Dienst
- [x] Fast-Path-Vorgänge haben Confidence 1 (aus Ticket 11): keine Eskalation, aber dieselben Regeln
- [x] Integrationstests an Teststelle 1 laufen mit Dateien aus der KoSIT-Testsuite und aus ZUGFeRD/corpus, auch mit absichtlich fehlerhaften
- [x] Die BMF-Originale (Schreiben vom 15.10.2025 und 15.10.2026) sind gegengelesen. Abweichungen zur SPEC sind dort nachgetragen.

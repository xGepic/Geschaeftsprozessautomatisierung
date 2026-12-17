# 05: Scans, Datensatz und ZUGFeRD-Realitätscheck

**What to build:** Der Generator erzeugt zusätzlich simulierte Scans und stellt den festgelegten Datensatz aus 600 Dokumenten zusammen, aufgeteilt in Kalibrierungsteil und Testteil. Ein Ladeskript holt 25 gültige ZUGFeRD-Hybrid-PDFs als Realitätscheck und zieht die Ground Truth aus deren eingebettetem XML.

**Blocked by:** 04 (Testdatengenerator für digitale Rechnungen)

**Status:** ready-for-agent

- [ ] Augraphy simuliert Scans in zwei Stufen, leicht und stark (Rauschen, Schräglage, Kopierer-Artefakte). Die Ground Truth bleibt dabei unverändert.
- [ ] Der Datensatz umfasst 600 Dokumente: 200 Kalibrierungsteil, 400 Testteil, 60 % digital, 40 % Scan, 80 % Rechnung, 8 % Gutschrift, 7 % Mahnung, 5 % Sonstiges, ca. 20 % Fehlerfälle
- [ ] Das Ladeskript holt 25 gültige Hybrid-PDFs aus ZUGFeRD/corpus, festgelegt auf einen Commit. Die Dateien werden nicht ins Repo kopiert.
- [ ] Vor der Auswahl ist geprüft, dass die Dateien keine echten Firmendaten enthalten. Das Ergebnis der Prüfung ist dokumentiert.
- [ ] Die Ground Truth der ZUGFeRD-Dateien wird aus dem eingebetteten CII-XML auf das Rechnungsschema abgebildet
- [ ] Eine Datei mit Drittanbieter-Hinweisen nennt alle Apache-2.0- und CC-BY-Quellen

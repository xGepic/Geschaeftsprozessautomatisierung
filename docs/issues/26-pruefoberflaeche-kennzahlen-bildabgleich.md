# 26: Prüfoberfläche, Kennzahlen und Dashboard zum Bildabgleich

**What to build:** Die Prüfoberfläche markiert im Bild nicht bestätigte Felder gelb, mit dem Hinweis, dass der Wert im abgeschriebenen Text des Prüfmodells nicht vorkommt. Der Evaluationslauf weist je kritischem Feld erkannte, übersehene und fälschlich gemeldete Lesefehler aus (Erkennungsrate, Fehlalarmquote) und alle Kennzahlen getrennt nach Dokumentform. Das Dashboard zeigt Verteilung (Dunkelverarbeitung, Prüffall), Bildabgleich und die Aufteilung nach Dokumentform.

**Blocked by:** 25 (Bildabgleich und Routing im Kern)

**Status:** ready

- [ ] Prüfoberfläche: gelbe Markierung der unbestätigten Felder mit Hinweis
- [ ] Kennzahlen: erkannt, übersehen, Fehlalarm je kritischem Feld (nur Vorgänge mit Bildabgleich); Lesefehler, die die Prüfregeln abgefangen haben; Erkennungsrate, Fehlalarmquote; Anteil falscher Felder in der Dunkelverarbeitung
- [ ] Kennzahlen nach Dokumentform (digital, Scan leicht, Scan stark)
- [ ] Seiten `/laeufe` und Dashboard angepasst (Formular ohne Pipeline/Eskalation, Spalten für den Bildabgleich)
- [ ] Teststelle 1 für die neuen Kennzahlen

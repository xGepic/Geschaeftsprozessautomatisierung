# 17: Kalibrierung der Schwellwerte

**What to build:** Die Schwellwerte für das Routing werden pro Modell auf dem Kalibrierungsteil bestimmt. Ziel ist, dass in der Dunkelverarbeitung höchstens 1 % der Felder falsch sind, also nicht mehr als bei manueller Erfassung. Unter dieser Bedingung soll die Automatisierungsquote möglichst hoch sein. Das Ergebnis wird auf dem Testteil bestätigt.

**Blocked by:** 05 (Scans, Datensatz und ZUGFeRD-Realitätscheck), 16 (Evaluationslauf und Kennzahlen)

**Status:** in-progress (Code fertig, Kalibrierungsläufe auf der GPU stehen aus)

- [x] Auf dem Kalibrierungsteil wird für jedes Modell der Schwellwert gesucht, der höchstens 1 % falsche Felder in der Dunkelverarbeitung ergibt, bei möglichst hoher Automatisierungsquote
- [ ] Die gefundenen Schwellwerte stehen in der Konfiguration und im Kalibrierungslauf
- [ ] Ein Lauf auf dem Testteil mit diesen Schwellwerten zeigt, ob die Fehlerquote in der Dunkelverarbeitung tatsächlich bei höchstens 1 % liegt. Das Ergebnis ist dokumentiert, auch wenn das Ziel verfehlt wird.

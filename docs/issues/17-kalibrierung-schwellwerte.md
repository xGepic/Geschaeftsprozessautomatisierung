# 17: Kalibrierung der Schwellwerte

**What to build:** Die Schwellwerte für das Routing werden pro Modell auf dem Kalibrierungsteil bestimmt. Ziel ist, dass in der Dunkelverarbeitung höchstens 1 % der Felder falsch sind, also nicht mehr als bei manueller Erfassung. Unter dieser Bedingung soll die Automatisierungsquote möglichst hoch sein. Das Ergebnis wird auf dem Testteil bestätigt.

**Blocked by:** 05 (Scans, Datensatz und ZUGFeRD-Realitätscheck), 16 (Evaluationslauf und Kennzahlen)

**Status:** in-progress (kalibriert, Testlauf auf dem Testteil steht aus)

- [x] Auf dem Kalibrierungsteil wird für jedes Modell der Schwellwert gesucht, der höchstens 1 % falsche Felder in der Dunkelverarbeitung ergibt, bei möglichst hoher Automatisierungsquote
- [x] Die gefundenen Schwellwerte stehen in der Konfiguration und im Kalibrierungslauf
- [ ] Ein Lauf auf dem Testteil mit diesen Schwellwerten zeigt, ob die Fehlerquote in der Dunkelverarbeitung tatsächlich bei höchstens 1 % liegt. Das Ergebnis ist dokumentiert, auch wenn das Ziel verfehlt wird.

## Ergebnis der Kalibrierung (17.12.2026)

Kalibrierungsteil, jedes 3. Dokument (67 von 200: 39 digital, 12 leicht und 16 stark gescannt; 49 erwarten Dunkelverarbeitung),
Pipeline `auto`, je ein Lauf ohne Eskalation, Kern-Version `0f90708` plus Vergleichskorrektur (Steuerzeilen-Reihenfolge, Leistungsdatum).

| Modell | Schwellwert | Automatisierungsquote | falsche Felder in der Dunkelverarbeitung |
|---|---|---|---|
| qwen3.5:4b | 0,609 | 3 % (2 von 67) | 0 % |
| qwen3.6:27b | 0,544 | 51 % (34 von 67) | 0,22 % |

- **qwen3.5:4b:** Allein kaum für Dunkelverarbeitung geeignet. Selbst bei Schwellwert 0 bestehen nur 7 von 67 die Prüfregeln, mit 9 % falschen
  Feldern. Typische Fehler: UID oder ganzer Block von Lieferant und Empfänger vertauscht, Steuerzeilen je Position statt je Steuersatz, auf Scans
  verrutschte Spalten. Der Schwellwert beruht auf zwei Dokumenten und ist entsprechend unsicher; die Rolle des kleinen Modells ist das schnelle
  erste Lesen mit Eskalation dahinter.
- **qwen3.6:27b:** Schon bei Schwellwert 0 liegen die falschen Felder unter 1 %, weil die Prüfregeln die meisten Lesefehler abfangen; der
  Schwellwert ist der höchste Wert ohne Verlust an Automatisierung. Verbleibender Hauptfehler: die UID des Empfängers (im Adressblock oben) als
  UID des Lieferanten (in der Fußzeile) gelesen, abgefangen durch `ust_idnr_abweichend`.

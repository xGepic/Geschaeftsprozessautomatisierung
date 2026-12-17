# 11: Confidence und Eskalation

**What to build:** Sichere Vorgänge laufen ohne Zutun eines Menschen bis zur Buchung (Dunkelverarbeitung). Unsichere oder auslesebedingt auffällige Vorgänge liest das große Modell ein zweites Mal aus (Eskalation). Fachliche Verstöße werden sofort zum Prüffall. Die Confidence setzt sich zusammen aus der Modell-Wahrscheinlichkeit, der Formatprüfung und dem Regelergebnis. Welche Signalquelle gilt, legt das Ergebnis des Spikes fest.

**Blocked by:** 01 (Spike: Logprobs), 06 (Fachliche Prüfregeln und Stammdatenabgleich), 07 (Auslesebedingte Prüfregeln)

**Status:** ersetzt durch 25 (Bildabgleich statt Confidence und Eskalation, ADR 0003)

- [x] Die Feld-Confidence ist die Modell-Wahrscheinlichkeit. Scheitert die Formatprüfung, wird sie auf 0 gesetzt. Felder, die von einer verletzten Regel betroffen sind, werden markiert.
- [x] Die Vorgangs-Confidence ist der kleinste Wert unter den kritischen Feldern
- [x] Routing: über dem Schwellwert und ohne Verstoß folgt Dunkelverarbeitung. Bei fachlichem Verstoß folgt sofort ein Prüffall. Bei Unsicherheit oder auslesebedingtem Verstoß folgt die Eskalation, danach erneute Prüfung. Ist der Vorgang dann noch unsicher, wird er ein Prüffall.
- [x] Der Kern ruft den Extraktionsdienst für die Eskalation mit dem großen Modell auf. Die Ergebnisse beider Modelle werden am Vorgang gespeichert.
- [x] Die Schwellwerte stehen pro Modell in der Konfiguration
- [x] Die Fallback-Stufe aus Ticket 01 ist umgesetzt. Ist es die Übereinstimmung beider Modelle, laufen alle Dokumente durch beide.
- [x] Fast-Path-Vorgänge bekommen Confidence 1 (verschoben nach Ticket 14, den Fast-Path gibt es erst dort)
- [x] Bei einer Mahnung ist der Hinweis „gemahnte Rechnung gebucht/nicht gebucht“ nur so gut wie die ausgelesene Rechnungsnummer. Ist die Confidence von Lieferant oder Rechnungsnummer unsicher, wird vor dem Hinweis eskaliert.
- [x] Integrationstests an Teststelle 1 decken Dunkelverarbeitung, Eskalation mit Erfolg, Eskalation ohne Erfolg und fachlichen Verstoß ohne Eskalation ab

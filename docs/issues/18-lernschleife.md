# 18: Lernschleife: Korrekturen und Few-Shot

**What to build:** Korrekturen des Sachbearbeiters werden auf zwei Wegen genutzt. Sie bilden ein Korrektur-Testset mit eigener Ground Truth. Außerdem gehen bei der nächsten Rechnung desselben Lieferanten bis zu zwei korrigierte Beispiele als Few-Shot an den Extraktionsdienst, damit derselbe Fehler nicht wieder passiert. Der Python-Dienst bleibt dabei zustandslos: Die Beispiele wählt der Kern aus.

**Blocked by:** 13 (Prüfoberfläche: Korrigieren und Markieren)

**Status:** ready-for-agent

- [ ] Jede Korrektur ist mit Vorgang, Lieferant, ursprünglichen und korrigierten Werten, Pipeline und Modell abfragbar
- [ ] Korrigierte Vorgänge lassen sich als Korrektur-Testset in einem Evaluationslauf verwenden. Die korrigierten Werte gelten dort als Ground Truth.
- [ ] Vor jeder Extraktion wählt der Kern bis zu 2 Korrekturen desselben Lieferanten aus, die jüngsten zuerst, und schickt sie mit
- [ ] Ist der Lieferant vor dem ersten Auslesen unbekannt, wird ohne Beispiele ausgelesen
- [ ] Bei `Extraktion:Pipeline=auto` entscheidet erst der Dienst über OCR oder Vision: Beispiele gehen als Text (Docling-Markdown) oder Bild passend zur Pipeline, in der das Dokument gelesen wird (etwa beide Formen mitschicken und den Dienst wählen lassen)
- [ ] Die Few-Shot-Auswahl ist an Teststelle 1 getestet, sichtbar an den Anfragen an die Attrappe des Extraktionsdienstes

# 21: Lerneffekt messen

**What to build:** Das Dashboard zeigt, wie sich die Genauigkeit für einen Lieferanten vor und nach seiner ersten Korrektur verändert. Damit ist belegt, dass die Lernschleife wirkt.

**Blocked by:** 18 (Lernschleife: Korrekturen und Few-Shot), 19 (Dashboard: Vorher-Nachher)

**Status:** ersetzt; entfernt mit 23 (keine Lernschleife mehr, ADR 0003)

- [x] Precision und Recall werden pro Lieferant getrennt berechnet: für Rechnungen vor und nach seiner ersten Korrektur
- [x] Ein reproduzierbares Vorgehen (Skript oder Evaluationsmodus) erzeugt den Effekt: Lieferanten mit absichtlich schwierigem Layout, einige Korrekturen, danach weitere Rechnungen derselben Lieferanten
- [x] Ein eigener Dashboard-Abschnitt zeigt den Effekt pro Lieferant und gesamt

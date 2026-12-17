# 19: Dashboard: Vorher-Nachher

**What to build:** Eine Blazor-Seite für das Demo-Publikum stellt die Ausgangslage aus Studien den gemessenen Werten nach der Automatisierung gegenüber: Durchlaufzeit, Kosten pro Vorgang, Fehlerquote und Automatisierungsquote. Jeder Vorher-Wert nennt seine Quelle, und für die Annahmen sind Spannen sichtbar.

**Blocked by:** 13 (Prüfoberfläche: Korrigieren und Markieren), 16 (Evaluationslauf und Kennzahlen)

**Status:** done

- [x] Vorher-Nachher-Kacheln für Durchlaufzeit, Kosten pro Vorgang, Fehlerquote und Automatisierungsquote, auf Grundlage eines wählbaren Evaluationslaufs
- [x] Die Ausgangslage zeigt die Werte aus der SPEC (Abschnitt „Ausgangslage“) mit Quelle. US-Werte sind als „US-Benchmark“ gekennzeichnet.
- [x] Durchlaufzeit nachher: bei Dunkelverarbeitung gemessen, bei Prüffällen 1 Arbeitstag Liegezeit (als Annahme gekennzeichnet) plus die gemessene Bearbeitungszeit
- [x] Kosten nachher bestehen aus drei Teilen. Personalkosten: Anteil der Prüffälle × mittlere gemessene Prüfminuten × 45 €/h. Rechenkosten: GPU-Sekunden × 450 W × 0,30 €/kWh. Dazu eine hochgerechnete Cloud-Vergleichsspalte (Tokens × Listenpreis).
- [x] Spannen für Stundensatz, Prüfminuten und Liegezeit werden angezeigt
- [x] Verteilung auf Dunkelverarbeitung, Eskalation und Prüffall, Precision und Recall pro Feld, Anteil Fast-Path
- [x] Die Prüfminuten beruhen auf rund 30 selbst bearbeiteten Prüffällen. Das ist in der Oberfläche vermerkt.

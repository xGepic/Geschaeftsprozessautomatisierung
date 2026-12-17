# 27: Messung mit Bildabgleich

**What to build:** Der neue Weg wird gemessen: ein Lauf über eine Stichprobe des Testteils (rund 80 Dokumente, digital und Scans) und der ZUGFeRD-Realitätscheck mit `fastPath: false`. Ziel: höchstens 1 % falsche Felder in der Dunkelverarbeitung. Das Ergebnis wird dokumentiert, auch wenn das Ziel verfehlt wird. Danach misst der Entwickler die Prüfminuten an rund 30 selbst bearbeiteten Prüffällen.

**Blocked by:** 26 (Prüfoberfläche, Kennzahlen und Dashboard zum Bildabgleich)

**Status:** ready (braucht die GPU, rund 25 Minuten)

- [ ] Lauf über den Testteil: Automatisierungsquote, falsche Felder in der Dunkelverarbeitung, Erkennungsrate und Fehlalarmquote des Bildabgleichs, Laufzeit, je Dokumentform
- [ ] ZUGFeRD-Realitätscheck mit `fastPath: false`
- [ ] Ergebnis mit Bewertung in diesem Ticket und im README; Abweichungen vom Ziel begründet
- [ ] Prüfminuten aus rund 30 Prüffällen im Dashboard hinterlegt

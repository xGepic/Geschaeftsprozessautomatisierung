# 13: Prüfoberfläche: Korrigieren und Markieren

**What to build:** Der Sachbearbeiter korrigiert Felder und Positionen eines Prüffalls. Vor der Freigabe laufen die Prüfregeln erneut, und er sieht, ob seine Korrektur die Probleme behebt. Unsichere Felder sind gelb markiert. Fokussiert er ein Feld, wird dessen Fundstelle im Original hervorgehoben (im OCR-Pfad). Die Bearbeitungszeit jedes Prüffalls wird gemessen.

**Blocked by:** 10 (OCR-Pfad und Pipeline-Wahl), 11 (Confidence und Eskalation), 12 (Prüfoberfläche: Liste, Detail, Freigeben, Ablehnen)

**Status:** ready-for-agent

- [ ] Kopfdaten und Positionen lassen sich bearbeiten, Positionen auch hinzufügen und entfernen
- [ ] „Korrigieren und freigeben“ lässt die Regeln erneut laufen. Bleiben Verstöße, sieht der Sachbearbeiter sie vor der endgültigen Freigabe.
- [ ] Felder unter dem Schwellwert sind gelb markiert
- [ ] Bei Fokus auf ein Feld wird seine Fundstelle im Original hervorgehoben, sofern Koordinaten vorliegen
- [ ] Die Bearbeitungszeit vom Öffnen bis zum Abschluss wird als Vorgangsereignis gespeichert
- [ ] Die Korrektur, also ursprüngliche und korrigierte Werte, ist am Vorgang gespeichert
- [ ] Korrigieren mit erneuter Regelprüfung ist an Teststelle 1 getestet

# 25: Bildabgleich und Routing im Kern

**What to build:** Nach dem Auslesen laufen die Prüfregeln; bei einem Verstoß wird der Vorgang sofort Prüffall, ohne Bildabgleich. Sonst schickt der Kern die Werte aller vorhandenen kritischen Felder an `/abgleichen` (nicht bei Mahnung und Sonstiges, nicht im Fast-Path) und entscheidet je Feld nach der Vergleichsregel der SPEC, ob es bestätigt ist. Gebucht wird nur mit allen vorhandenen kritischen Feldern bestätigt; sonst Prüffall mit dem auslesebedingten Verstoß `nicht_im_bild_bestaetigt` je unbestätigtem Feld.

**Blocked by:** 23 (Ein Auslese-Weg), 24 (Bildabgleich im Extraktionsdienst)

**Status:** ready

- [ ] Einstellung `Extraktion:Pruefmodell`; Evaluationslauf mit Override `pruefmodell`; Lauf speichert beide Modelle mit Digest
- [ ] Ereignis „Abgeglichen“ mit Wert, abgeschriebenem Text, Fundstelle und Ergebnis je Feld
- [ ] Vergleichsregel: Schreibweise des Werts als zusammenhängende Zeichenfolge an Wortgrenzen im vereinheitlichten abgeschriebenen Text
- [ ] Teststelle 1 (Attrappe für `/abgleichen`): alle bestätigt → gebucht; ein Feld nicht gefunden → Prüffall; anders abgeschrieben → Prüffall; Verstoß → Prüffall ohne Anfrage an `/abgleichen`; Mahnung und Fast-Path ohne Abgleich; welche Felder an den Abgleich gehen
- [ ] Nach einer Korrektur laufen nur die Prüfregeln erneut, kein Bildabgleich
- [ ] Fehlschlag des Abgleichs (Dienst nicht erreichbar) wird wie andere Schritte von Hangfire wiederholt

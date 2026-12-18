# 25: Bildabgleich und Routing im Kern

**What to build:** Nach dem Auslesen laufen die Prüfregeln; bei einem Verstoß wird der Vorgang sofort Prüffall, ohne Bildabgleich. Sonst lässt der Kern das Dokument über `/abschreiben` abschreiben (nicht bei Mahnung und Sonstiges, nicht im Fast-Path) und entscheidet je vorhandenem kritischem Feld nach der Vergleichsregel der SPEC, ob es bestätigt ist. Gebucht wird nur mit allen vorhandenen kritischen Feldern bestätigt; sonst Prüffall mit dem auslesebedingten Verstoß `nicht_im_bild_bestaetigt` je unbestätigtem Feld.

**Blocked by:** 23 (Ein Auslese-Weg), 24 (Bildabgleich im Extraktionsdienst)

**Status:** ready

- [ ] Einstellung `Extraktion:Pruefmodell`; Evaluationslauf mit Override `pruefmodell`; Lauf speichert beide Modelle mit Digest
- [ ] Ereignis „Abgeglichen“ mit Wert, abgeschriebener Zeile, Fundstelle (Seite, Streifen) und Ergebnis je Feld, dazu der abgeschriebene Text
- [ ] Schreibweisen der Werte und Vergleichsregel: Schreibweise als zusammenhängende Zeichenfolge an Wortgrenzen, ohne Leerraum, ohne Unterschied in Groß- und Kleinschreibung
- [ ] Teststelle 1 (Attrappe für `/abschreiben`): alle bestätigt → gebucht; ein Wert fehlt im Text → Prüffall; anders geschrieben (andere Ziffer, Teil einer längeren Zahl) → Prüffall; Betrag und Datum in deutscher Schreibweise bestätigt; Verstoß → Prüffall ohne Anfrage an `/abschreiben`; Mahnung und Fast-Path ohne Abgleich
- [ ] Nach einer Korrektur laufen nur die Prüfregeln erneut, kein Bildabgleich
- [ ] Fehlschlag des Abgleichs (Dienst nicht erreichbar) wird wie andere Schritte von Hangfire wiederholt

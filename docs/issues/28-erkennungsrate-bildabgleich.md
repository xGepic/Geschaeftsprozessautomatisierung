# 28: Erkennungsrate des Bildabgleichs belegen

**What to build:** Ein Versuch, der zeigt, ob der Bildabgleich einen echten Lesefehler bei Rechnungsnummer oder Rechnungsdatum erkennt. Für diese beiden kritischen Felder ist er die einzige Absicherung. Die übrigen kritischen Felder sichern die Prüfregeln ab:

- Lieferantenname, USt-IdNr. und IBAN: Vergleich mit den Stammdaten
- Bestellnummer: Abgleich mit dem ERP
- Beträge: Summenregel und Abgleich mit der Bestellung

**Warum:** In der Messung (Ticket 27) kam nie ein Lesefehler eines kritischen Felds bis zum Bildabgleich: Die Prüfregeln haben alle abgefangen. Der Bildabgleich hat 349 Felder bestätigt und keinen Fehlalarm gemeldet. Ob er einen Fehler findet, ist aber unbewiesen. Bei den beiden ungesicherten Feldern hätte ein Fehler diese Folgen:

- **Rechnungsnummer** (wird nur bei der Dublettenprüfung verwendet): Liest das Modell RE-0147 als RE-0174, verstößt das gegen keine Regel. Die Rechnung wird mit falscher Nummer gebucht. Kommt dieselbe Rechnung später noch einmal und wird diesmal richtig gelesen, erkennt die Dublettenprüfung sie nicht, und sie wird doppelt bezahlt.
- **Rechnungsdatum** (geprüft werden nur Format und Plausibilität): Ein falsches, aber plausibles Datum wie der 08.12. statt dem 03.12. fällt nicht auf. Die Folge ist eine falsche Fälligkeit oder Skontofrist. Rutscht das Datum in einen anderen Monat, landet die Rechnung im falschen Zeitraum der Umsatzsteuervoranmeldung.

**Blocked by:** keines

**Status:** offen

- [ ] Rund 20 bereits ausgelesene Rechnungen nehmen, je zur Hälfte digital und gescannt.
- [ ] In jede Rechnung einen plausiblen Fehler einbauen, entweder in die Rechnungsnummer oder ins Datum: vertauschte Ziffern, eine geänderte Ziffer oder ein um wenige Tage verschobenes Datum.
- [ ] Den Bildabgleich gegen das Seitenbild laufen lassen und zählen, wie viele Fehler er erkennt und wie viele er übersieht.
- [ ] Zur Kontrolle dieselben Rechnungen ohne eingebauten Fehler abgleichen, um zu sehen, ob er Fehlalarme meldet.
- [ ] Das Ergebnis in diesem Ticket und im README festhalten. Übersieht er Fehler, Gegenmaßnahmen festlegen, etwa diese Felder immer prüfen lassen oder eine zusätzliche Regel einführen.

**Aufwand:** etwa 10 Minuten GPU (nur Bildabgleich, kein Auslesen).

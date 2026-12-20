# 28: Erkennungsrate des Bildabgleichs belegen

**What to build:** Ein Versuch, der zeigt, ob der Bildabgleich einen echten Lesefehler bei Rechnungsnummer oder Rechnungsdatum erkennt. Für diese beiden kritischen Felder ist er die einzige Absicherung. Die übrigen kritischen Felder sichern die Prüfregeln ab:

- Lieferantenname, USt-IdNr. und IBAN: Vergleich mit den Stammdaten
- Bestellnummer: Abgleich mit dem ERP
- Beträge: Summenregel und Abgleich mit der Bestellung

**Warum:** In der Messung (Ticket 27) kam nie ein Lesefehler eines kritischen Felds bis zum Bildabgleich: Die Prüfregeln haben alle abgefangen. Der Bildabgleich hat 349 Felder bestätigt und keinen Fehlalarm gemeldet. Ob er einen Fehler findet, ist aber unbewiesen. Bei den beiden ungesicherten Feldern hätte ein Fehler diese Folgen:

- **Rechnungsnummer** (wird nur bei der Dublettenprüfung verwendet): Liest das Modell RE-0147 als RE-0174, verstößt das gegen keine Regel. Die Rechnung wird mit falscher Nummer gebucht. Kommt dieselbe Rechnung später noch einmal und wird diesmal richtig gelesen, erkennt die Dublettenprüfung sie nicht, und sie wird doppelt bezahlt.
- **Rechnungsdatum** (geprüft werden nur Format und Plausibilität): Ein falsches, aber plausibles Datum wie der 08.12. statt dem 03.12. fällt nicht auf. Die Folge ist eine falsche Fälligkeit oder Skontofrist. Rutscht das Datum in einen anderen Monat, landet die Rechnung im falschen Zeitraum der Umsatzsteuervoranmeldung.

**Blocked by:** keines

**Status:** erledigt (19.12.2026)

- [x] Statt neu auszulesen: die 35 Vorgänge der Dunkelverarbeitung aus dem Messlauf `01a289cc-cb90-7256-9a5f-698ef057f3b5` (28 digital, 4 Scan leicht, 3 Scan stark) mit der gespeicherten Abschrift des Prüfmodells.
- [x] Je Vorgang Rechnungsnummer und Rechnungsdatum verfälscht und den Bildabgleich des Kerns erneut über die Abschrift laufen lassen (Skript `spike/bildabgleich_erkennung.cs`, nach der Messung gelöscht; in der Historie unter Commit `b512a87`).
- [x] Kontrolle ohne Verfälschung: kein Fehlalarm.
- [x] Ergebnis in diesem Ticket und im README.

## Ergebnis (19.12.2026)

| Verfälschung | erkannt |
|---|---|
| Rechnungsnummer: zwei Ziffern vertauscht | 35 von 35 |
| Rechnungsnummer: eine Ziffer falsch | 35 von 35 |
| Rechnungsdatum: 1 Tag später | 35 von 35 |
| Rechnungsdatum: 5 Tage früher | 33 von 35 |
| Rechnungsdatum: Tag und Monat vertauscht | 13 von 13 (nur wo möglich) |
| **Zusammen** | **171 von 173 (98,8 %)**, kein Fehlalarm |

**Übersehen:** doc-0381 (12.12. → 07.12.) und doc-0411 (13.11. → 08.11.). In beiden Fällen steht das falsche
Datum als Leistungsdatum auf derselben Rechnung. Der Bildabgleich prüft nur, *ob* ein Wert im Dokument steht, nicht *wo*.
Ein Lesefehler fällt also nur durch, wenn das Modell das Rechnungsdatum mit einem anderen Datum derselben Rechnung
verwechselt. In der Messung (Ticket 27) ist das nicht vorgekommen. Die Rechnungsnummer hat dieses Problem kaum, weil andere Nummern auf der Rechnung
anders aussehen.

**Bewertung:** Der Bildabgleich erkennt Lesefehler bei Rechnungsnummer und Rechnungsdatum zuverlässig. Eine
Gegenmaßnahme ist nicht nötig. Falls Verwechslungen mit dem Leistungsdatum im Betrieb auftreten, wäre die nächste
Stufe, die Fundstelle mit der Bezeichnung davor zu vergleichen (etwa „Rechnungsdatum“).

**Einschränkungen:**
- Die Verfälschungen sind künstlich. Echte Lesefehler können anders aussehen.
- Scans sind mit 7 von 35 Vorgängen schwach vertreten.
- Getestet wird der Abgleich gegen eine gespeicherte Abschrift. Liest das Prüfmodell selbst falsch, zeigt das dieser
  Versuch nicht; Ticket 27 zeigt dazu nur, dass es richtige Werte ohne Fehlalarm bestätigt.

**Aufwand:** keine GPU, weil die Abschriften des Messlaufs gespeichert sind.

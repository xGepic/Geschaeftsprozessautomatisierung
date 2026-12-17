# 08: Dokumenttypen Mahnung, Sonstiges, Gutschrift

**What to build:** Der Kern behandelt die klassifizierten Dokumenttypen jeweils passend. Mahnungen werden nie gebucht, sondern ein Prüffall mit dem Hinweis, ob die gemahnte Rechnung schon gebucht ist. „Sonstiges“ wird ein Prüffall mit dem Vermerk „kein Rechnungsdokument“. Gutschriften laufen wie Rechnungen bis zur Buchung.

**Blocked by:** 06 (Fachliche Prüfregeln und Stammdatenabgleich)

**Status:** done

- [x] Eine Mahnung wird immer ein Prüffall. Der Grund nennt, ob Lieferant plus Rechnungsnummer der gemahnten Rechnung bereits gebucht ist.
- [x] Ein Dokument vom Typ Sonstiges wird ein Prüffall mit dem Vermerk „kein Rechnungsdokument“
- [x] Eine Gutschrift wird geprüft und gebucht. Der ERP-Mock unterscheidet bei der Buchung zwischen Rechnung und Gutschrift.
- [x] Integrationstests an Teststelle 1 decken alle vier Dokumenttypen ab

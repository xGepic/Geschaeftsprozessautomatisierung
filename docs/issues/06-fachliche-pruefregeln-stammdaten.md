# 06: Fachliche Prüfregeln und Stammdatenabgleich

**What to build:** Der ERP-Mock stellt die Stammdaten aus dem Generator bereit, und der Kern gleicht jeden Vorgang dagegen ab. Fachliche Verstöße machen den Vorgang zum Prüffall, mit verständlichem Grund am betroffenen Feld. Dazu gehören ein unbekannter Lieferant, eine abweichende USt-IdNr. oder IBAN, eine Bestellabweichung, eine fehlende Bestellnummer und eine Dublette. Die Gründe stehen in der Vorgangsliste.

**Blocked by:** 03 (Durchstich: Upload bis Buchung), 04 (Testdatengenerator für digitale Rechnungen)

**Status:** ready-for-agent

- [ ] Der ERP-Mock importiert die Stammdaten des Generators und bietet Lieferanten- und Bestellabfragen an
- [ ] Jede Regel hat eine Kennung, die Art „fachlich“, die betroffenen Felder und einen Meldungstext
- [ ] Geprüft werden: Lieferant bekannt, USt-IdNr. stimmt, IBAN stimmt (bei Abweichung zusätzlich Kennzeichen Betrugsverdacht), Bestellung existiert und gehört zum Lieferanten, Betragsabweichung höchstens 2 % oder 5 € (der kleinere Wert zählt), Bestellnummer vorhanden, keine Dublette aus Lieferant plus Rechnungsnummer
- [ ] Ist dieselbe Rechnung unter einem anderen Key schon gebucht, antwortet der ERP-Mock mit 409. Der Kern macht daraus einen Prüffall.
- [ ] Das System lehnt nie selbst ab
- [ ] Integrationstests an Teststelle 1 prüfen jede Regel in beide Richtungen, also mit Verstoß und ohne

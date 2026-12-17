# 04: Testdatengenerator für digitale Rechnungen

**What to build:** Ein eigenständiges Python-Werkzeug erzeugt reproduzierbar synthetische deutsche und österreichische Eingangsrechnungen als digitale PDFs, jeweils mit Ground Truth. Dazu erzeugt es passende Stammdaten, die der ERP-Mock importieren kann. Mit demselben Seed entstehen dieselben Dokumente.

**Blocked by:** 02 (Rechnungsschema und Extraktionsdienst)

**Status:** ready-for-agent

- [ ] Faker (`de_DE`, `de_AT`) erzeugt Firmen, Adressen, USt-IdNr. und gültige IBANs
- [ ] 8 Layout-Vorlagen (DE und AT, unterschiedliche Kopfbereiche und Tabellenstile) werden als HTML per Playwright/Chromium zu PDFs gerendert
- [ ] Die Dokumenttypen Rechnung, Gutschrift, Mahnung und Sonstiges werden erzeugt
- [ ] Erzeugte Stammdaten: 40 Lieferanten und 200 Bestellungen, exportiert in einem Format, das der ERP-Mock importieren kann
- [ ] Eingebaute Fehlerfälle: falsche Summe, unbekannter Lieferant, abweichende IBAN, fehlende Pflichtangabe, Bestellabweichung über der Toleranz, Dublette, fehlende Bestellnummer
- [ ] Zu jedem Dokument gibt es eine Ground-Truth-JSON mit den Feldern im Rechnungsschema, dem erwarteten Ergebnis (Dunkelverarbeitung oder Prüffall) und den erwarteten Regelverstößen
- [ ] Ein Selbstcheck prüft jedes Dokument: Die Summen sind konsistent (außer bei absichtlichen Summenfehlern), und die erwarteten Verstöße passen zu den eingebauten Fehlern
- [ ] Gleicher Seed erzeugt dieselbe Ground Truth und dieselben Stammdaten

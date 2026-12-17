# 07: Auslesebedingte Prüfregeln

**What to build:** Der Kern prüft jeden Vorgang auf Verstöße, die vermutlich durch falsches Auslesen entstehen: Summen, Steuersätze, gesetzliche Pflichtangaben, Formate und Datumsplausibilität. Ein Verstoß macht den Vorgang zum Prüffall, mit Grund am betroffenen Feld. Die Eskalation an das große Modell folgt erst in Ticket 11.

**Blocked by:** 03 (Durchstich: Upload bis Buchung)

**Status:** done

- [x] Jede Regel hat eine Kennung, die Art „auslesebedingt“, die betroffenen Felder und einen Meldungstext
- [x] Summen: Positionen ergeben Netto, Netto plus Steuer ergibt Brutto, Steuer entspricht Netto × Satz, jeweils mit Toleranz ±0,02 €
- [x] Zulässige Steuersätze: DE 19/7/0 %, AT 20/13/10/0 %
- [x] Pflichtangaben nach DE § 14 UStG und AT § 11 UStG. Kleinbetragsrechnungen (DE bis 250 €, AT bis 400 €) werden mit dem verkürzten Katalog geprüft. In AT ist über 10.000 € brutto die Empfänger-UID Pflicht; im vollen Katalog verlangt AT die UID des Lieferanten (Steuernummer genügt nicht).
- [x] Formatprüfung: IBAN-Prüfziffer, Aufbau der USt-IdNr., lesbares Datum
- [x] Datumsplausibilität: nicht in der Zukunft, nicht älter als 12 Monate
- [x] Integrationstests an Teststelle 1 prüfen jede Regel in beide Richtungen

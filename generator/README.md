# Testdatengenerator

Erzeugt synthetische deutsche und österreichische Eingangsrechnungen als digitale PDFs, jeweils mit Ground Truth,
dazu die passenden Stammdaten für den ERP-Mock. Derselbe Seed liefert dieselbe Ground Truth und dieselben Stammdaten.

```sh
uv run playwright install chromium   # einmalig
uv run testdaten --seed 42 --anzahl 50 --ziel ../daten/testdaten
uv run pytest
```

Ausgabe:

- `stammdaten.json`: 40 Lieferanten (`id`, `name`, `ustIdnr`, `iban`) und 200 Bestellungen (`nummer`, `lieferantId`,
  `betrag`), Feldnamen wie die Entitäten des ERP-Mocks. `betrag` ist der **Nettobetrag** der Bestellung.
- `dokumente/doc-NNNN.pdf` und `doc-NNNN.json` (Ground Truth).

## Ground Truth

```json
{
  "id": "doc-0007", "seed": 42, "stichtag": "2026-12-15", "land": "AT", "vorlage": "at-3",
  "fehlerfall": "iban_abweichend",
  "rechnung": { "...": "nach schema/rechnung.schema.json, genau wie auf dem Dokument gedruckt" },
  "erwartet": { "ergebnis": "Prüffall", "verstoesse": ["iban_abweichend"], "betrugsverdacht": true }
}
```

- `erwartet.ergebnis`: `Dunkelverarbeitung` oder `Prüffall`. Mahnung und Sonstiges (Lieferschein) sind immer Prüffall.
- Zusätzlich je nach Fall: `dublette_von` (Dokument-ID des Originals), `gemahnte_rechnung_gebucht` (Mahnung).
- `stichtag`: Bezugsdatum, um das die Rechnungsdaten liegen (1–60 Tage davor). Der Kern muss im Evaluationslauf
  dieses Datum für die Regel „Datum plausibel“ verwenden, sonst veralten die Daten.
- Eine Mahnung trägt Nummer, Datum und Betrag der **gemahnten** Rechnung.
- Dubletten sind Zweitexemplare einer bereits dunkel verarbeiteten Rechnung. Die erwarteten Verstöße gelten bei
  Verarbeitung **in der Reihenfolge der Dokument-IDs**.

## Regelkennungen

`summe`, `pflichtangaben`, `lieferant_unbekannt`, `ust_idnr_abweichend`, `iban_abweichend`, `bestellabweichung`,
`bestellnummer_fehlt`, `dublette`. Die Referenzfassung steht in [`src/testdaten/regeln.py`](src/testdaten/regeln.py)
und dient nur der Konsistenz der Ground Truth; maßgeblich sind die Regeln im Kern. Annahmen der Referenz:

- Der Lieferant wird über den Namen in den Stammdaten gefunden. Ist er unbekannt, entfallen USt-IdNr.-, IBAN-,
  Bestell- und Dublettenprüfung.
- Bestellabgleich vergleicht die Summe der Nettobeträge mit dem Bestellbetrag, Toleranz min(2 %, 5 €).
- Kleinbetragsrechnungen (DE bis 250 €, AT bis 400 € brutto) brauchen nur Lieferant, Datum, Positionen und Steuer.
- USt-IdNr. haben gültige Prüfziffern (DE nach ISO 7064, AT nach BMF-Verfahren).

Bekannte Grenzen:

- Die PDFs sind nicht byteidentisch zwischen Läufen (Chromium schreibt das Erstelldatum hinein); Inhalt und
  Ground Truth sind gleich.
- `pflichtangabe_fehlt` entfernt nur die USt-IdNr. des Lieferanten; die AT-Regel „ab 10.000 € Empfänger-UID“ wird
  nie verletzt.
- Gutschriften übernehmen die Positionen der Bestellung mit positiven Beträgen und laufen wie Rechnungen durch.

## Selbstcheck

`erzeuge()` prüft jedes Dokument, bevor etwas geschrieben wird: Die Summen sind konsistent (außer beim Fehlerfall
`summe`), und die erwarteten Verstöße sind genau die des eingebauten Fehlerfalls. Sonst bricht der Lauf mit
`SelbstcheckFehler` und der Dokument-ID ab.

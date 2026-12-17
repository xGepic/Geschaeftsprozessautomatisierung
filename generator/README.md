# Testdatengenerator

Erzeugt synthetische deutsche und österreichische Eingangsrechnungen als digitale PDFs und simulierte Scans, jeweils
mit Ground Truth, dazu die passenden Stammdaten für den ERP-Mock. Derselbe Seed liefert dieselbe Ground Truth,
dieselben Stammdaten und dieselben Scans.

```sh
uv run playwright install chromium   # einmalig
uv run testdaten                     # festgelegter Datensatz: Seed 42, 600 Dokumente, davon 200 Kalibrierungsteil
uv run testdaten --seed 7 --anzahl 20 --kalibrierung 0 --ziel ../daten/probe
uv run zugferd-laden                 # ZUGFeRD-Realitätscheck nach ../daten/zugferd (braucht Netz)
uv run testdaten --lerneffekt 4 --ziel ../daten/lerneffekt   # Lerneffekt-Datensatz (siehe unten)
uv run pytest
```

Der Datensatz für 600 Dokumente braucht einige Minuten (Chromium und Augraphy).

## Datensatz

| Merkmal | Wert |
|---|---|
| Umfang | 600 Dokumente: `doc-0001` … `doc-0200` Kalibrierungsteil, `doc-0201` … `doc-0600` Testteil |
| Form | je Teil genau 60 % digital, 20 % leichter Scan, 20 % starker Scan |
| Dokumenttyp | je Teil genau 80 % Rechnung, 8 % Gutschrift, 7 % Mahnung, 5 % Sonstiges |
| Eingebaute Fehlerfälle | ca. 20 %, zufällig auf Rechnungen und Gutschriften |

Die Teile sind unabhängig: Dubletten und Mahnungen verweisen nur auf Dokumente desselben Teils. Jeder Teil wird gegen
einen frischen ERP-Mock mit den Stammdaten verarbeitet, in der Reihenfolge der Dokument-IDs.

**Scans** sind Bild-PDFs ohne Textschicht, Graustufen, 200 dpi. Augraphy verfremdet sie in zwei Stufen:
`leicht` (feines Rauschen, Helligkeit, JPEG-Artefakte, bis 0,8° Schräglage) und `stark` (Kopierer-Schatten,
Trommelstreifen, Tintenaussetzer, Papierkörnung, starke JPEG-Artefakte, bis 2,5° Schräglage). Die Ground Truth bleibt
dieselbe wie beim digitalen Dokument.

## ZUGFeRD-Realitätscheck

`zugferd-laden` holt 25 gültige Hybrid-PDFs aus ZUGFeRD/corpus (Commit fest im Code) und schreibt `zf-NN.pdf` und
`zf-NN.json` mit `id`, `quelle` (Repo, Commit, Pfad), `profil` und `rechnung` (aus dem eingebetteten CII-XML auf das
Rechnungsschema abgebildet). Auswahl, Prüfung auf echte Firmendaten und Grenzen:
[docs/zugferd-realitaetscheck.md](../docs/zugferd-realitaetscheck.md).

Ausgabe:

- `stammdaten.json`: 40 Lieferanten (`id`, `name`, `ustIdnr`, `iban`) und 200 Bestellungen (`nummer`, `lieferantId`,
  `betrag`), Feldnamen wie die Entitäten des ERP-Mocks. `betrag` ist der **Nettobetrag** der Bestellung.
- `dokumente/doc-NNNN.pdf` und `doc-NNNN.json` (Ground Truth).

## Lerneffekt-Datensatz

`uv run testdaten --lerneffekt 4 --je-phase 3 --ziel ../daten/lerneffekt` schreibt statt des Hauptdatensatzes
fehlerfreie digitale Rechnungen von 4 Lieferanten (dieselben Stammdaten wie beim gleichen Seed) mit der Vorlage
`schwierig`: ungewohnte Bezeichnungen (Beleg-Nr., Belegdatum, Ihr Zeichen), Störnummern und -daten daneben und der
Nettobetrag als größte Zahl. `phase1/` enthält je Lieferant 3 Rechnungen (`lern-0001` …), `phase2/` 3 weitere.

`uv run lerneffekt --kern <url>` führt die Messung gegen einen laufenden Kern durch: Phase 1 als Evaluationslauf ohne
Eskalation mit Schwellwert 1 (alles wird Prüffall), alle Prüffälle auf die Ground Truth korrigieren, Phase 2 in denselben
Lauf nachreichen und Precision und Recall je Lieferant vor und nach der ersten Korrektur ausgeben (auch im Dashboard).

## Ground Truth

```json
{
  "id": "doc-0007", "seed": 42, "stichtag": "2026-12-15", "teil": "kalibrierung", "form": "scan_leicht",
  "land": "AT", "vorlage": "at-3",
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

- Die digitalen PDFs sind nicht byteidentisch zwischen Läufen (Chromium schreibt das Erstelldatum hinein); Inhalt
  und Ground Truth sind gleich. Scans sind byteidentisch.
- `pflichtangabe_fehlt` entfernt nur die USt-IdNr. des Lieferanten; die AT-Regel „über 10.000 € Empfänger-UID“ wird
  nie verletzt.
- Gutschriften übernehmen die Positionen der Bestellung mit positiven Beträgen und laufen wie Rechnungen durch.

## Selbstcheck

`erzeuge()` prüft jedes Dokument, bevor etwas geschrieben wird: Die Summen sind konsistent (außer beim Fehlerfall
`summe`), und die erwarteten Verstöße sind genau die des eingebauten Fehlerfalls. Sonst bricht der Lauf mit
`SelbstcheckFehler` und der Dokument-ID ab.

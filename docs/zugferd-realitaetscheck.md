# ZUGFeRD-Realitätscheck: Auswahl und Prüfung

Stand 17.12.2026. Quelle: [ZUGFeRD/corpus](https://github.com/ZUGFeRD/corpus) (Apache-2.0), Commit
`031269e9c4f15dc1ce79da7e4b3f7dd5d294f059` vom 16.12.2026. Das Ladeskript `uv run zugferd-laden` im Generator lädt
die Dateien nach `daten/zugferd/` (nicht im Repo) und schreibt je Datei eine Ground Truth aus dem eingebetteten CII-XML.

## Prüfung auf echte Firmendaten

Geprüft wurden alle PDFs unter `ZUGFeRDv2/correct/` und `XML-Rechnung/FX/` (104 Dateien). Aus jedem eingebetteten XML
wurden Verkäufer, Käufer, Zahlungsempfänger, Anschriften, Steuernummern, USt-IdNr. und IBANs ausgelesen.

Ergebnis: **keine echten Firmen- oder Personendaten** in der Auswahl.

- Namen sind Platzhalter: „Lieferant GmbH“, „Kunden AG Mitte“, „MUSTER-Autovermietung“, „MUSTERLIEFERANT GMBH“,
  „MVM Musterhafter Versicherungsverein Musterstadt a.G.“, „Herrn Max Mustermann“, „Bei Spiel GmbH“, „Theodor Est“.
- Anschriften sind Musteranschriften (Musterstraße, Lieferantenstraße, PLZ 12345, Musterhausen, Demoort).
- USt-IdNr. sind die bekannten Beispielnummern `DE123456789`, `DE136695976`, `DE234567891`, `GB123456789`.
- IBANs sind Beispielwerte (z. B. `DE02120300000000202051`, das gängige Lehrbuchbeispiel) oder offensichtlich
  ausgedacht (`DE12123456781234567890`). Einige tragen gültige Bankleitzahlen, keine ist einer echten Firma zugeordnet.
- „Metallbau Leipzig GmbH & Co. KG“, „Rohstoff AG Salzgitter“, „Global Supplies Ltd.“, „Grundbesitz GmbH & Co.“ und
  „ELEKTRON Industrieservice GmbH“ stammen aus den offiziellen FeRD-Beispielen und tragen dort Musteranschriften und
  Beispiel-USt-IdNr.

Laut Corpus-README enthält der Corpus auch echte Rechnungen. Ausgewählt wird nur aus den beiden geprüften Ordnern;
die übrigen (`ZUGFeRDv1/`, `unstructured/`, `incoming/`, `PEPPOL/`) wurden nicht geprüft und nicht verwendet.

## Auswahl (25 Dateien)

Kriterien: gültig (laut Corpus: Ordner `correct` bzw. `XML-Rechnung/FX`; nicht selbst gegen EN16931 validiert), ZUGFeRD 2.x / Factur-X (CII), Profil mit Positionen
(BASIC, EN16931, EXTENDED), deutschsprachig, je Rechnung nur eine Fassung (die neueste).

| ID | Datei | Profil | Typ |
|---|---|---|---|
| zf-01 … zf-19 | `XML-Rechnung/FX/EN16931_*.pdf` (19 der 22 Beispiele) | EN16931 | 380, 381/389, 384, 387, 575 |
| zf-20 … zf-23 | `ZUGFeRDv2/correct/symtrax/Beispiele/EXTENDED/*` ohne Rechnungskorrektur | EXTENDED | 380 |
| zf-24 | `ZUGFeRDv2/correct/symtrax/Beispiele/BASIC/zugferd_2p1_BASIC_Taxifahrt.pdf` | BASIC | 380 |
| zf-25 | `ZUGFeRDv2/correct/Mustangproject/MustangGnuaccountingBeispielRE-20201121_508.pdf` | EN16931 | 380 |

Die genaue Liste steht in `generator/src/testdaten/zugferd.py` (`AUSWAHL`).

Nicht ausgewählt:

- `EN16931_Einfach_DueDate`, `EN16931_Einfach_negativePaymentDue`: fast gleich wie `Einfach`.
- `EN16931_Elektron`: Typcode 204, keine Rechnung im Sinne des Rechnungsschemas.
- MINIMUM und BASIC WL: keine Positionen, also keine vollständige Ground Truth.
- Französische Beispiele (FNFE, `PHP_@gpFacturX`) und ältere Fassungen derselben FeRD-Beispiele (intarsys 2.0,
  symtrax 2.1 EN16931).
- `ZUGFeRDv2/fail/`: absichtlich fehlerhaft, taugt nur als Testfall für Prüfregeln (Ticket 14), nicht als Ground Truth.

## Bekannte Grenzen

- Mehrere Beispiele teilen dieselben Daten mit anderem Zweck: `Einfach`, `AbweichenderZahlungsempf`,
  `SEPA_Prenotification` und `Gutschrift` (Nummer 471102, 529,87 €), ebenso `ElektronischeAdresse`, `Miete` und
  `RechnungsUebertragung`. Es gibt nicht 25 inhaltlich verschiedene deutsche Beispiele im Corpus.
- Rechnungsdaten liegen 2018–2021; für die Prüfregel „Datum plausibel“ ist der Realitätscheck nicht gedacht,
  er misst nur das Auslesen.
- Die Ground Truth kommt aus dem XML. Stehen Werte nur als Freitext im PDF (z. B. eine Bestellnummer in einer
  Bemerkung), sind sie in der Ground Truth leer.
- Zu- und Abschläge auf Belegebene: Bei zf-01, zf-14, zf-20, zf-22 und zf-23 weicht die Summe der Positionen vom
  Nettobetrag der Steuerzeilen ab. Das ist nach EN16931 korrekt.
- zf-25 ist englisch beschriftet („VAT total“, „Due payable“).
- Die EN16931-Beispiele stammen aus den FeRD-Musterpaketen, deren Nutzungsbedingungen unklar sind. Sie werden nur zur
  Laufzeit aus dem Apache-2.0-lizenzierten Corpus geladen, nicht weitergegeben.

Alle 25 Ground Truths bestehen die Schemaprüfung; der Bruttobetrag entspricht jeweils der Summe aus Netto und Steuer
der Steuerzeilen, und Rechnungsnummer, Lieferant, IBAN, Bestellnummer und USt-IdNr. stehen in der Textschicht des PDFs.

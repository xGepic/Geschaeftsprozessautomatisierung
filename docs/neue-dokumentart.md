# Eine neue Dokumentart hinzufügen (Beispiel: Lieferschein)

Stand 20.12.2026. Noch nicht umgesetzt; dieses Dokument beschreibt, was dafür nötig wäre.

**Begriff:** Eine *Dokumentart* ist eine Familie von Dokumenten mit eigenen Feldern, etwa Eingangsrechnung, Lieferschein
oder Schadensmeldung. Davon zu unterscheiden ist der *Dokumenttyp* innerhalb einer Art ([GLOSSARY.md](GLOSSARY.md)):
Rechnung, Gutschrift, Mahnung und Sonstiges sind Typen der Dokumentart Eingangsrechnung. Ein weiterer Typ mit denselben
Feldern (etwa eine Anzahlungsrechnung) ist deutlich weniger Arbeit und hier nicht gemeint.

Heute kennt das System nur die Dokumentart Eingangsrechnung. Ein Lieferschein landet als Dokumenttyp „Sonstiges“ im
Prüffall „kein Rechnungsdokument“.

## Was wiederverwendet wird

Diese Teile sind unabhängig von der Dokumentart und bleiben, wie sie sind:

- Eingang (Upload, Batch-Import), Speichern der Originale per Hash, Dublette per Hash
- Vorgang mit Zustandsautomat, Vorgangsereignisse (Audit-Trail), Hangfire mit Wiederholungen
- Docling (Text, OCR, Fundstellen) und das Abschreiben durch das Prüfmodell (`/abschreiben`)
- Das Prinzip des Bildabgleichs: Kritische Felder müssen im abgeschriebenen Text stehen ([ADR 0003](adr/0003-bildabgleich-statt-confidence-schwellwert.md))
- Prüffall-Liste, Freigeben und Ablehnen, Messung der Bearbeitungszeit
- Evaluationsläufe als Ablauf (Ordner mit Ground Truth, eigener Mandant)

## Was neu gebaut werden muss

### 1. Fachlich klären

- **Felder:** Was steht auf einem Lieferschein? Zum Beispiel Lieferant, Lieferscheinnummer, Lieferdatum, Bestellnummer,
  Empfänger und Lieferanschrift, Positionen mit Artikelnummer, Bezeichnung, Menge und Einheit.
- **Kritische Felder:** Welche Felder müssen im Bild bestätigt sein, bevor das System ohne Menschen weitermacht? Beim
  Lieferschein etwa Lieferant, Lieferscheinnummer, Bestellnummer und die Mengen.
- **Prüfregeln:** Was muss stimmen? Etwa: Bestellung existiert und gehört zum Lieferanten, gelieferte Mengen passen zur
  Bestellung, Lieferschein ist nicht schon erfasst.
- **Ziel:** Was passiert mit einem geprüften Lieferschein im ERP? Statt einer Buchung etwa ein Wareneingang zur Bestellung.
- **Erkennung:** Woher weiß das System, welche Dokumentart vorliegt? Siehe Entscheidung in Schritt 2.

Das Ergebnis gehört in die SPEC (User Stories, Regeln, Kennzahlen) und die neuen Begriffe ins GLOSSARY.

### 2. Entscheiden, wie die Dokumentart erkannt wird

| Möglichkeit | Vorteil | Nachteil |
|---|---|---|
| **Eingangskanal:** eigener Upload, eigener Ordner oder eigenes Feld beim Einreichen | deterministisch, kein Modellaufruf, sofort umsetzbar | jemand muss vorher sortieren |
| **Klassifikation:** ein erster Modellaufruf auf dem Docling-Text entscheidet die Art, danach liest der passende Prompt aus | kein Vorsortieren | ein Aufruf mehr je Dokument; Fehlklassifikation braucht eigene Regel und eigenen Prüffall |

Empfehlung: mit dem Eingangskanal beginnen. Die Klassifikation lässt sich später davorsetzen, ohne den Rest zu ändern.
Das wäre eine eigene ADR.

### 3. Schema

- Neues JSON-Schema `schema/lieferschein.schema.json`, nach dem Muster von `rechnung.schema.json`
  (`additionalProperties: false`, Pflichtfelder, Formate).
- Es gilt wie das Rechnungsschema für Auslesen, Ground Truth und Korrekturen.

### 4. Extraktionsdienst (`extraktion/`)

- Pydantic-Modell `lieferschein.py` nach dem Muster von `rechnung.py`, mit Test, der es gegen das JSON-Schema prüft.
- Eigener Prompt; der Rechnungsprompt in `app.py` spricht von Rechnung, Lieferant und Bankverbindung.
- `/auslesen` bekommt die Dokumentart als Parameter (oder ein eigener Endpunkt) und wählt Prompt und Antwortformat.
- Fundstellen (`ocr.py`) suchen Werte so, wie eine deutsche Rechnung sie druckt; für Mengen und Artikelnummern prüfen.
- Tests an Teststelle 2 mit einem festen Lieferschein-Dokument.

### 5. Kern (`src/Eingangsrechnungen.Kern`)

| Stelle | Änderung |
|---|---|
| `Vorgaenge/Vorgang.cs` | Dokumentart am Vorgang speichern (neue Spalte, Migration). `Rechnung()`, `Buchbar` und die Korrektur sind heute auf die Eingangsrechnung zugeschnitten und müssen die Art berücksichtigen. |
| `Vorgaenge/VorgangService.cs`, `Program.cs` | Dokumentart beim Einreichen annehmen (Upload, API, Batch-Import). |
| `Vorgaenge/Schritte.cs` | Auslesen mit der Dokumentart aufrufen; Regeln, Bildabgleich und Abschluss je Art wählen. Der Fast-Path (E-Rechnung) gilt nur für Rechnungen. |
| `Pruefung/` | Eigenes Schema einbetten (wie `Rechnungsschema.cs`), eigene Regeln (wie `Pruefregeln.cs`), eigene Liste kritischer Felder (wie `KritischeFelder.cs`). `Bildabgleich.cs` kennt Schreibweisen für Beträge und Datumsangaben; Mengen mit Einheit und Artikelnummern brauchen eigene Schreibweisen. |
| `Zielsystem/IZielsystem.cs`, `ErpMockAdapter.cs` | Neue Operation, etwa `WareneingangAsync`, idempotent mit der Vorgangs-ID wie `BuchenAsync`. Neuer Zustand oder Ereignis, falls „Gebucht“ fachlich nicht passt. |
| `Components/` | Formular für die neuen Felder: `Rechnungsfelder.cs` kennt nur Rechnungsfelder und ihre Beschriftungen. `Prueffall.razor` wählt das Formular nach der Art. Liste und Fallkopf zeigen die Art an. |
| `Evaluation/` | Vergleich gegen Ground Truth (`Kennzahlen.cs`) mit den neuen Feldern und kritischen Feldern. Das Dashboard (`VorherNachher.cs`) rechnet mit Vorher-Werten für Rechnungen; für Lieferscheine fehlen Studienwerte. |

### 6. ERP-Mock (`src/Eingangsrechnungen.ErpMock`)

- Endpunkt für den Wareneingang (idempotent, mit Mandant, mit den Störungen wie bei Buchungen).
- Neue Tabelle und Migration; Bestellungen brauchen dann Positionen mit Mengen, nicht nur einen Betrag.

### 7. Testdatengenerator (`generator/`)

- HTML-Vorlagen für Lieferscheine, Erzeugung passend zu den Bestellungen in den Stammdaten.
- Ground Truth nach dem neuen Schema, eingebaute Fehlerfälle (falsche Menge, unbekannte Bestellung, Dublette).
- Referenzregeln und Selbstcheck wie für Rechnungen.

### 8. Tests und Messung

- Teststelle 1 (Kern): Lieferschein einreichen und prüfen, wo er landet, je Regel in beide Richtungen, Wareneingang
  idempotent.
- Teststelle 2 (Extraktionsdienst): Antwort gegen das neue Schema.
- Evaluationslauf auf erzeugten Lieferscheinen: Automatisierungsquote, falsche Felder in der Dunkelverarbeitung,
  Erkennungsrate des Bildabgleichs. Das Ziel von höchstens 1 % falschen Feldern gilt sinngemäß.

## Reihenfolge

1. Fachliche Klärung, SPEC und GLOSSARY ergänzen, ADR zur Erkennung der Dokumentart
2. Schema und Generator (Testdaten mit Ground Truth zuerst, damit jeder weitere Schritt messbar ist)
3. Extraktionsdienst mit Prompt und Tests
4. Kern: Dokumentart am Vorgang, Regeln, kritische Felder, Bildabgleich
5. ERP-Mock und Adapter: Wareneingang
6. Prüfoberfläche
7. Evaluationslauf und Dashboard

## Folgemöglichkeit

Mit Lieferscheinen im System wird der **3-Way-Match** möglich: Rechnung, Bestellung und Wareneingang gegeneinander
prüfen. Heute steht er in der SPEC unter „Out of Scope“, weil es keinen Wareneingang gibt.

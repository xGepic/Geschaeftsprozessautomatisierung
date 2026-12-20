# Eingangsrechnungen automatisiert verarbeiten

Lokale Demo: Eingangsrechnungen hochladen, mit einem lokalen Modell auslesen und im ERP-Mock buchen.
Fachsprache: [docs/GLOSSARY.md](docs/GLOSSARY.md) · Spezifikation: [docs/SPEC.md](docs/SPEC.md) · Lizenzen Dritter: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)

## Starten

Voraussetzungen: .NET SDK 10+, Docker Desktop (SQL Server), [uv](https://docs.astral.sh/uv/), Ollama nativ unter Windows mit
`ollama pull qwen3.6:27b` und `ollama pull deepseek-ocr`, Tesseract für gescannte Dokumente und eine NVIDIA-GPU
(Einrichtung: [extraktion/README.md](extraktion/README.md)).

```sh
dotnet run --project src/Eingangsrechnungen.AppHost
```

Der AppHost startet SQL Server, ERP-Mock, Kern und den Python-Extraktionsdienst; die Konsole zeigt den Link zum Aspire-Dashboard.

| | Adresse |
|---|---|
| Oberfläche (Upload, Vorgänge) | https://localhost:7258 |
| Prüfoberfläche (offene Prüffälle) | https://localhost:7258/pruefung |
| Vorgangs-API (dazu `POST {id}/freigabe`, `POST {id}/ablehnung` mit `{"begruendung"}`, `POST {id}/korrektur/pruefung` und `POST {id}/korrektur` mit `{"rechnung"}`, jeweils optional `"bearbeitungszeitSekunden"`, `GET {id}/original`) | https://localhost:7258/api/vorgaenge |
| Hangfire-Dashboard | https://localhost:7258/hangfire |
| ERP-Mock-Buchungen | http://localhost:5103/buchungen |

Eine andere Modell-API (z. B. llama.cpp) setzt `ModellApiUrl` in `src/Eingangsrechnungen.AppHost/appsettings.json`.
**Auslesen:** Jedes PDF und jeder Scan nimmt denselben Weg (ADR 0003): Docling macht das Dokument zu Text (Textschicht, sonst
Tesseract-OCR), das Modell `Extraktion:Modell` (Voreinstellung `qwen3.6:27b`) liest daraus die Rechnung aus. Die
Modell-Wahrscheinlichkeiten werden gespeichert, entscheiden aber nichts.
**Routing:** Mit einem Verstoß gegen eine Prüfregel wird der Vorgang sofort Prüffall. Sonst folgt der **Bildabgleich**: Das
Prüfmodell `Extraktion:Pruefmodell` (Voreinstellung `deepseek-ocr`) schreibt das Dokument in Streifen ab, der Kern sucht
jedes kritische Feld darin (Schreibweise an Wortgrenzen, ohne Leerraum, ohne Groß-/Kleinschreibung). Sind alle bestätigt,
wird gebucht, sonst Prüffall mit `nicht_im_bild_bestaetigt` je unbestätigtem Feld. Ereignisse „Geprüft“ (Modell,
Verstöße) und „Abgeglichen“ (je Feld Wert, Zeile, Fundstelle; dazu der abgeschriebene Text). Kein Abgleich im Fast-Path und
nach einer Korrektur; die Kopfdaten aus dem XML eines ZUGFeRD-Teilprofils gleicht er nicht ab. Ollama tauscht dafür je
Dokument das Modell (einige Sekunden).
**Fast-Path:** XRechnung (UBL, CII), ZUGFeRD/Factur-X-PDFs und ebInterface 6.0/6.1 liest der Kern ohne Python-Dienst direkt aus dem XML (Pipeline
`fastpath`, dieselben Regeln). Geprüft wird gegen die XSD von CII D16B, UBL 2.1 und ebInterface
(`src/Eingangsrechnungen.Kern/ERechnung/xsd`). Ungültiges XML, Schemaverstöße und unbekannte Profile werden Prüffall
(`e_rechnung_ungueltig`). Bei ZUGFeRD MINIMUM und BASIC WL gelten die Kopfdaten (BASIC WL: auch die Steuerzeilen) aus dem XML, die Positionen liest der
Extraktionsdienst. Reine XML-Rechnungen zeigt die Prüfoberfläche statt des Originals als lesbare Felder.
Originaldokumente liegen unter `daten/originale/`, benannt nach ihrem SHA-256-Hash.

**Stammdaten:** Der ERP-Mock importiert beim Start `daten/testdaten/stammdaten.json` (vorher `cd generator && uv run testdaten`),
aber nur in eine leere Datenbank. Ersetzen: `curl -X PUT http://localhost:5103/stammdaten -H "Content-Type: application/json" --data-binary @daten/testdaten/stammdaten.json`.
Ohne Stammdaten ist jeder Lieferant unbekannt und jeder Vorgang ein Prüffall.

**Prüfregeln:** Die Regel „Datum plausibel“ (nicht in der Zukunft, nicht älter als 12 Monate) misst am heutigen Tag.
Für die erzeugten Testdaten muss der Kern den Stichtag des Datensatzes nutzen: `Pruefung__Stichtag=2026-12-15`
(Einstellung `Pruefung:Stichtag`), sonst veralten die Rechnungsdaten.

**Dokumenttypen:** Rechnungen und Gutschriften werden geprüft und gebucht; der ERP-Mock speichert den Dokumenttyp.
Mahnungen und Sonstiges werden nie gebucht, sondern Prüffall (`mahnung` mit Hinweis, ob die gemahnte Rechnung
gebucht ist, bzw. `kein_rechnungsdokument`).

**Evaluationsläufe** (Seite `/laeufe`, Dashboard unter `/dashboard`): Ein Lauf liest einen Ordner unter `daten/` mit Ground
Truth je Dokument ein, etwa `curl -X POST <kern>/api/laeufe -H "Content-Type: application/json" -d '{"ordner":"testdaten/dokumente","teil":"kalibrierung","jedes":3}'`
(dazu optional `"modell"`, `"pruefmodell"`, `"fastPath": false`, `"korrekturen": true` für das Korrektur-Testset).
Jeder Lauf bucht in einen eigenen Mandanten des ERP-Mocks und nutzt den Stichtag seiner Ground Truth; in der Prüfoberfläche
erscheinen nur Vorgänge ohne Lauf. `POST /api/vorgaenge/import` mit `{"ordner": ...}` reicht einen Ordner als gewöhnliche Vorgänge ein.
Korrigierte Vorgänge des Betriebs bilden das Korrektur-Testset; als Beispiele gehen sie an kein Modell.
Je kritischem Feld zählt der Lauf erkannte, übersehene und fälschlich gemeldete Lesefehler des Bildabgleichs
(Erkennungsrate, Fehlalarmquote) und die Lesefehler, die schon die Prüfregeln abgefangen haben; alle Kennzahlen auch je
Dokumentform (`nachForm`). Die Prüfoberfläche markiert im Bild nicht bestätigte Felder gelb.
**Messung (Ticket 27, 80 Dokumente des Testteils):** Mit dem am Kalibrierungsteil geschärften Auslese-Prompt 43,8 %
Dunkelverarbeitung (vorher 27,5 %), 0,6 % falsche Felder darin (keines davon kritisch), kein Fehlalarm des Bildabgleichs.
Für Rechnungsnummer und Rechnungsdatum ist er die einzige Absicherung: Von 173 absichtlich verfälschten Werten erkennt er
171; übersehen hat er nur zwei Daten, die als Leistungsdatum auf derselben Rechnung stehen
([Ticket 28](docs/issues/28-erkennungsrate-bildabgleich.md)).
Ein Prüffall dauerte im Mittel 40 Sekunden (Median 22 s, gemessen an 36 vom Entwickler selbst entschiedenen Fällen, ohne
Rückfragen); das Dashboard rechnet daraus Prüfkosten von rund 0,28 € je Rechnung.
Jedes Textfeld ist für das Modell auf 300 Zeichen begrenzt, jede Antwort auf 4096 Tokens: Das verhindert
Wiederholungsschleifen. Details und Bewertung in [docs/issues/27-messung-bildabgleich.md](docs/issues/27-messung-bildabgleich.md).

**ERP-Ausfälle vorführen:** Der ERP-Mock stört auf Wunsch die Aufrufe des Kerns (nicht den Stammdatenimport):
`Stoerung__Fehlerquote` (Anteil 0–1 mit 503 vor der Verarbeitung), `Stoerung__AntwortVerloren` (Anteil 0–1: gebucht,
aber 503 zurück) und `Stoerung__VerzoegerungMs` (ab 10 000 ms bricht der Kern jeden Aufruf ab). Hangfire wiederholt gescheiterte Schritte (`Hangfire__Wiederholungen`,
Standard 10, mit wachsenden Abständen; `Hangfire__WartezeitSekunden` setzt einen festen Abstand). Scheitert auch der
letzte Versuch, wird der Vorgang `Fehlgeschlagen`; „Requeue“ im Hangfire-Dashboard (Failed Jobs) nimmt ihn
wieder auf (mit genau einem Versuch, Hangfire zählt die Wiederholungen weiter). Dank Idempotenz-Key (Vorgangs-ID) entsteht trotzdem genau eine Buchung je Vorgang.

## Tests

```sh
dotnet test                       # Teststelle 1: Kern + ERP-Mock, SQL Server per Testcontainers (Docker nötig)
cd extraktion && uv run pytest    # Teststelle 2: Python-Extraktionsdienst
cd generator && uv run pytest     # Testdatengenerator (Testdaten erzeugen: siehe generator/README.md)
```

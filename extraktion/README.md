# Extraktionsdienst

Zustandsloser FastAPI-Dienst (ADR 0001): nimmt ein Dokument an und liefert Dokumenttyp, Kopfdaten, Positionen
und je Feld die Modell-Wahrscheinlichkeit. Das Schema liegt in [`../schema/rechnung.schema.json`](../schema/rechnung.schema.json).

```sh
uv run uvicorn extraktion.app:app --port 8000   # Swagger: http://localhost:8000/docs
uv run pytest
```

| Umgebungsvariable | Bedeutung | Standard |
|---|---|---|
| `MODELL_API_URL` | OpenAI-kompatible API (Ollama oder llama.cpp `llama-server`) | `http://localhost:11434/v1` |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | schaltet OpenTelemetry ein (setzt Aspire) | aus |
| `TESSERACT_CMD` | Tesseract-CLI für den OCR-Pfad | `tesseract` im PATH, sonst `C:\Program Files\Tesseract-OCR\tesseract.exe` |
| `TESSDATA_PREFIX` | Ordner mit `deu.traineddata` (tessdata_best), `osd.traineddata` und `configs/` | `%LOCALAPPDATA%\Eingangsrechnungen\tessdata` |

**OCR-Pfad einrichten** (einmalig): Docling 2.159.1 und PyTorch mit CUDA installiert `uv sync` (rund 3 GB). Dazu Tesseract
und das deutsche Modell aus tessdata_best:

```powershell
winget install UB-Mannheim.TesseractOCR
$ziel = "$env:LOCALAPPDATA\Eingangsrechnungen\tessdata"; mkdir $ziel
curl.exe -L -o "$ziel\deu.traineddata" https://github.com/tesseract-ocr/tessdata_best/raw/main/deu.traineddata
copy "C:\Program Files\Tesseract-OCR\tessdata\osd.traineddata" $ziel
xcopy /e /i "C:\Program Files\Tesseract-OCR\tessdata\configs" "$ziel\configs"
```

Der tessdata-Pfad muss nur ASCII-Zeichen enthalten: Docling liest Tesseracts Sprachliste als UTF-8, Windows schreibt sie in
der ANSI-Codepage. Ohne `configs/` liefert Tesseract Text statt TSV und Docling scheitert.

`POST /auslesen` (multipart): `dokument` (PDF oder Bild), `modell`.

Docling nutzt bei digitalen PDFs die Textschicht und schickt nur Scans und Bildbereiche durch Tesseract
(`deu`). Tabellen erkennt TableFormer `ACCURATE`, das Layout-Modell läuft auf CUDA. Das Modell bekommt Docling-Markdown
mit Kopf- und Fußzeilen, dazu den Prompt und das Schema der Rechnung als Antwortformat.

`fundstellen` bildet JSON-Pointer auf `{seite, links, oben, rechts, unten}` ab, als Anteil der Seite (0–1)
mit Ursprung oben links. Die Fundstelle ist das kleinste Textelement oder die kleinste Tabellenzelle, in der der Wert so
steht, wie eine deutsche Rechnung ihn druckt (`1.246,46`, `30.10.2026`). Werte, die nirgends stehen, fehlen.

`wahrscheinlichkeiten` bildet JSON-Pointer der Felder (z. B. `/kopfdaten/iban`) auf die kleinste
Token-Wahrscheinlichkeit im Wert ab. Liefert die Modell-API keine Logprobs, bleibt die Abbildung leer.
Vor jedem Aufruf lädt der Dienst das Modell über Ollamas `/api/generate` vor. `ladezeit_s` ist die Dauer dieses Vorladens
(0 bei llama.cpp, das den Endpunkt nicht kennt), `gpu_sekunden` die Dauer des eigentlichen Modellaufrufs ohne Ladezeit.
`POST /abschreiben` (multipart): `dokument`, `modell` (Prüfmodell, etwa `deepseek-ocr`). Jede Seite wird mit 150 dpi
gerendert, in fünf überlappende Streifen (je 30 % der Höhe, versetzt um 17,5 %) geschnitten und vom Prüfmodell über Ollamas
native API `/api/generate` abgeschrieben (`Free OCR.`, höchstens 800 Tokens je Streifen). Die Antwort enthält je Streifen
`seite`, `oben`, `unten` und `text`; welche Werte damit bestätigt sind, entscheidet der Kern (ADR 0003,
[Spike](../docs/spike-pruefmodell.md)).

`POST /seitenbilder` liefert die Seiten als PNG-Data-URLs für die Prüfoberfläche; Bilder (Scans) werden wie PDFs auf A4 mit
150 dpi verkleinert, also auf höchstens 1754 px an der langen Seite.

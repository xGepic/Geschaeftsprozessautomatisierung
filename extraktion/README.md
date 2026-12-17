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

`POST /auslesen` (multipart): `dokument` (PDF oder Bild), `pipeline` (`vision`; `ocr` folgt), `modell`,
optional `beispiele` als JSON-Liste mit höchstens 2 Einträgen `{dokument_text | dokument_bild (Data-URL), felder}`.

`wahrscheinlichkeiten` bildet JSON-Pointer der Felder (z. B. `/kopfdaten/iban`) auf die kleinste
Token-Wahrscheinlichkeit im Wert ab. Liefert die Modell-API keine Logprobs, bleibt die Abbildung leer.
Vor jedem Aufruf lädt der Dienst das Modell über Ollamas `/api/generate` vor. `ladezeit_s` ist die Dauer dieses Vorladens
(0 bei llama.cpp, das den Endpunkt nicht kennt), `gpu_sekunden` die Dauer des eigentlichen Modellaufrufs ohne Ladezeit.
Bilder (Scans) werden wie PDFs auf A4 mit 150 dpi verkleinert, also auf höchstens 1754 px an der langen Seite.

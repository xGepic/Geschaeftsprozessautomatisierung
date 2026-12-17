"""Zustandsloser Extraktionsdienst: Dokument rein, Rechnung mit Modell-Wahrscheinlichkeiten raus (ADR 0001)."""

import base64
import io
import json
import os
import time
from typing import Annotated, Literal

if os.getenv("OTEL_EXPORTER_OTLP_ENDPOINT"):  # von Aspire gesetzt; muss vor dem Import von FastAPI laufen
    from opentelemetry.instrumentation.auto_instrumentation import initialize

    initialize()

import httpx
import pypdfium2
from fastapi import Depends, FastAPI, Form, HTTPException, UploadFile
from pydantic import BaseModel, Field, TypeAdapter, ValidationError, model_validator

from extraktion.rechnung import SCHEMA, Rechnung
from extraktion.wahrscheinlichkeit import feldwahrscheinlichkeiten

MODELL_API_URL = os.getenv("MODELL_API_URL", "http://localhost:11434/v1")
DPI = 150

SYSTEM_PROMPT = (
    "Du liest Eingangsrechnungen aus. Bestimme den Dokumenttyp und übernimm Kopfdaten und Positionen "
    "genau so, wie sie auf dem Dokument stehen. Erfinde nichts: Fehlt eine Angabe, setze null. "
    "Datumsangaben im Format JJJJ-MM-TT, Beträge als Zahl mit Punkt als Dezimaltrenner, Steuersätze in Prozent."
)

app = FastAPI(title="Extraktionsdienst")


class Beispiel(BaseModel):
    """Few-Shot-Beispiel: ein Dokument als Text oder Bild (Data-URL) und seine korrigierten Felder."""

    dokument_text: str | None = None
    dokument_bild: Annotated[str, Field(pattern=r"^data:image/[\w.+-]+;base64,")] | None = None
    felder: Rechnung

    @model_validator(mode="after")
    def _genau_eine_form(self):
        if (self.dokument_text is None) == (self.dokument_bild is None):
            raise ValueError("Ein Beispiel braucht genau eines von dokument_text oder dokument_bild.")
        return self


_BEISPIELE = TypeAdapter(Annotated[list[Beispiel], Field(max_length=2)])


def _nutzernachricht(text: str, inhalt: list[dict]) -> dict:
    return {"role": "user", "content": [{"type": "text", "text": text}, *inhalt]}


def _bild(url: str) -> dict:
    return {"type": "image_url", "image_url": {"url": url}}


class Antwort(BaseModel):
    rechnung: Rechnung
    wahrscheinlichkeiten: dict[str, float]  # JSON-Pointer des Felds → Modell-Wahrscheinlichkeit
    pipeline: Literal["ocr", "vision"]
    modell: str
    laufzeit_s: float
    eingabetokens: int
    ausgabetokens: int
    gpu_sekunden: float


async def modell_client():
    # Extraktionen dauern mit großem Modell und Ladezeit leicht Minuten.
    async with httpx.AsyncClient(base_url=MODELL_API_URL, timeout=600) as client:
        yield client


def seitenbilder(dokument: bytes, mime: str) -> list[str]:
    """Data-URLs je Seite: PDFs werden mit DPI gerendert, Bilder unverändert weitergegeben."""
    if mime.startswith("image/"):
        return [f"data:{mime};base64,{base64.b64encode(dokument).decode()}"]
    if mime != "application/pdf":
        raise HTTPException(415, f"Dokumentformat {mime} wird nicht unterstützt (PDF oder Bild).")
    try:
        pdf = pypdfium2.PdfDocument(dokument)
    except pypdfium2.PdfiumError as fehler:
        raise HTTPException(422, f"PDF nicht lesbar: {fehler}")
    urls = []
    for seite in pdf:
        puffer = io.BytesIO()
        bild = seite.render(scale=DPI / 72)  # pyright: ignore[reportArgumentType]  (pypdfium2 annotiert int, nimmt float)
        bild.to_pil().save(puffer, format="PNG")
        urls.append(f"data:image/png;base64,{base64.b64encode(puffer.getvalue()).decode()}")
    return urls


@app.post("/auslesen", response_model=Antwort)
async def auslesen(
    dokument: UploadFile,
    pipeline: Literal["ocr", "vision"] = Form(),
    modell: str = Form(),
    beispiele: str = Form("[]", description="JSON-Liste mit höchstens 2 Few-Shot-Beispielen"),
    client: httpx.AsyncClient = Depends(modell_client),
) -> Antwort:
    start = time.perf_counter()
    if pipeline == "ocr":
        raise HTTPException(501, "Der OCR-Pfad ist noch nicht umgesetzt.")
    try:
        few_shot = _BEISPIELE.validate_json(beispiele)
    except ValidationError as fehler:
        raise HTTPException(422, json.loads(fehler.json(include_url=False)))
    bilder = seitenbilder(await dokument.read(), dokument.content_type or "")
    nachrichten = [{"role": "system", "content": SYSTEM_PROMPT}]
    for b in few_shot:
        if b.dokument_bild is None:
            nachrichten.append(_nutzernachricht(f"Lies dieses Dokument aus:\n\n{b.dokument_text}", []))
        else:
            nachrichten.append(_nutzernachricht("Lies dieses Dokument aus.", [_bild(b.dokument_bild)]))
        nachrichten.append({"role": "assistant", "content": b.felder.model_dump_json()})
    nachrichten.append(_nutzernachricht("Lies dieses Dokument aus.", [_bild(url) for url in bilder]))
    modell_start = time.perf_counter()
    try:
        r = await client.post(
            "/chat/completions",
            json={
                "model": modell,
                "messages": nachrichten,
                "temperature": 0,
                "think": False,
                "logprobs": True,
                "response_format": {"type": "json_schema", "json_schema": {"name": "rechnung", "schema": SCHEMA}},
            },
        )
    except httpx.HTTPError as fehler:
        raise HTTPException(502, f"Modell-API-Aufruf fehlgeschlagen: {fehler!r}")
    # shortcut: GPU-Zeit = Dauer des Modellaufrufs inkl. Ladezeit; die OpenAI-API liefert keine Eval-Dauer, bei Bedarf nativ abfragen.
    gpu_sekunden = time.perf_counter() - modell_start
    if r.is_error:
        raise HTTPException(502, f"Modell-API antwortet {r.status_code}: {r.text}")
    daten = r.json()
    wahl = daten["choices"][0]
    inhalt = wahl["message"]["content"]
    try:
        rechnung = Rechnung.model_validate_json(inhalt)
    except ValidationError as fehler:
        raise HTTPException(502, f"Modellantwort passt nicht zum Rechnungsschema: {fehler}")
    return Antwort(
        rechnung=rechnung,
        wahrscheinlichkeiten=feldwahrscheinlichkeiten(inhalt, (wahl.get("logprobs") or {}).get("content")),
        pipeline=pipeline,
        modell=daten.get("model", modell),
        laufzeit_s=time.perf_counter() - start,
        eingabetokens=daten["usage"]["prompt_tokens"],
        ausgabetokens=daten["usage"]["completion_tokens"],
        gpu_sekunden=gpu_sekunden,
    )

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
from PIL import Image
from pydantic import BaseModel, Field, TypeAdapter, ValidationError, model_validator

from extraktion.rechnung import SCHEMA, Rechnung
from extraktion.wahrscheinlichkeit import feldwahrscheinlichkeiten

MODELL_API_URL = os.getenv("MODELL_API_URL", "http://localhost:11434/v1")
OLLAMA_URL = MODELL_API_URL.removesuffix("/v1")
DPI = 150
A4_LANGE_SEITE_PX = round(297 / 25.4 * DPI)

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
    ladezeit_s: float  # Laden des Modells in den VRAM, in gpu_sekunden nicht enthalten
    eingabetokens: int
    ausgabetokens: int
    gpu_sekunden: float


async def modell_client():
    # Extraktionen dauern mit großem Modell und Ladezeit leicht Minuten.
    async with httpx.AsyncClient(base_url=MODELL_API_URL, timeout=600) as client:
        yield client


def _png_url(bild: Image.Image) -> str:
    puffer = io.BytesIO()
    bild.save(puffer, format="PNG")
    return f"data:image/png;base64,{base64.b64encode(puffer.getvalue()).decode()}"


def seitenbilder(dokument: bytes, mime: str) -> list[str]:
    """Data-URLs je Seite: PDFs werden mit DPI gerendert, Bilder auf dieselbe Auflösung verkleinert."""
    if mime.startswith("image/"):
        try:
            # shortcut: nur das erste Bild einer mehrseitigen TIFF, bei Bedarf alle Frames durchlaufen.
            bild = Image.open(io.BytesIO(dokument)).convert("RGB")
        except (OSError, Image.DecompressionBombError) as fehler:
            raise HTTPException(422, f"Bild nicht lesbar: {fehler}")
        bild.thumbnail((A4_LANGE_SEITE_PX, A4_LANGE_SEITE_PX))  # verkleinert nur, vergrößert nie
        return [_png_url(bild)]
    if mime != "application/pdf":
        raise HTTPException(415, f"Dokumentformat {mime} wird nicht unterstützt (PDF oder Bild).")
    try:
        pdf = pypdfium2.PdfDocument(dokument)
    except pypdfium2.PdfiumError as fehler:
        raise HTTPException(422, f"PDF nicht lesbar: {fehler}")
    # pypdfium2 annotiert scale als int, nimmt aber float
    return [_png_url(seite.render(scale=DPI / 72).to_pil()) for seite in pdf]  # pyright: ignore[reportArgumentType]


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
    try:
        # Ollama lädt das Modell vorab, damit gpu_sekunden die Ladezeit nicht enthält; llama-server kennt das nicht (404).
        lade_start = time.perf_counter()
        laden = await client.post(f"{OLLAMA_URL}/api/generate", json={"model": modell})
        ladezeit_s = time.perf_counter() - lade_start if laden.is_success else 0.0
        modell_start = time.perf_counter()
        r = await client.post(
            "/chat/completions",
            json={
                "model": modell,
                "messages": nachrichten,
                "temperature": 0,
                "reasoning_effort": "none",  # think: false ignoriert Ollama über /v1 (Spike 01)
                "logprobs": True,
                "response_format": {"type": "json_schema", "json_schema": {"name": "rechnung", "schema": SCHEMA}},
            },
        )
    except httpx.HTTPError as fehler:
        raise HTTPException(502, f"Modell-API-Aufruf fehlgeschlagen: {fehler!r}")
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
        ladezeit_s=ladezeit_s,
        eingabetokens=daten["usage"]["prompt_tokens"],
        ausgabetokens=daten["usage"]["completion_tokens"],
        gpu_sekunden=gpu_sekunden,
    )

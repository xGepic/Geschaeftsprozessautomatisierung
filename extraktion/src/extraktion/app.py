"""Zustandsloser Extraktionsdienst: Dokument rein, Rechnung mit Modell-Wahrscheinlichkeiten raus (ADR 0001)."""

import base64
import importlib.metadata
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
from docling.exceptions import ConversionError
from docling.utils.locks import pypdfium2_lock
from fastapi import Depends, FastAPI, Form, HTTPException, UploadFile
from fastapi.concurrency import run_in_threadpool
from PIL import Image
from pydantic import BaseModel, Field, TypeAdapter, ValidationError, model_validator

from extraktion import ocr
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

# Im Evaluationslauf gespeichert, damit Messungen reproduzierbar bleiben (SPEC: Versionen pinnen).
VERSIONEN = {paket: importlib.metadata.version(paket) for paket in ("extraktion", "docling")}

app = FastAPI(title="Extraktionsdienst")


class Beispiel(BaseModel):
    """Few-Shot-Beispiel und seine korrigierten Felder. Das Dokument kommt als Text, als Bild (Data-URL) oder als Original
    (Data-URL, PDF oder Bild); ein Original wird passend zur Pipeline zu Docling-Markdown oder zu Seitenbildern."""

    dokument_text: str | None = None
    dokument_bild: Annotated[str, Field(pattern=r"^data:image/[\w.+-]+;base64,")] | None = None
    dokument: Annotated[str, Field(pattern=r"^data:(application/pdf|image/[\w.+-]+);base64,")] | None = None
    felder: Rechnung

    @model_validator(mode="after")
    def _genau_eine_form(self):
        if sum(f is not None for f in (self.dokument_text, self.dokument_bild, self.dokument)) != 1:
            raise ValueError("Ein Beispiel braucht genau eines von dokument_text, dokument_bild oder dokument.")
        return self

    def original(self) -> tuple[bytes, str]:
        """Bytes und MIME-Typ des Originals."""
        kopf, daten = self.dokument.split(",", 1)  # pyright: ignore[reportOptionalMemberAccess]
        try:
            return base64.b64decode(daten, validate=True), kopf.removeprefix("data:").removesuffix(";base64")
        except ValueError as fehler:
            raise HTTPException(422, f"Beispiel: Original ist kein gültiges Base64: {fehler}")


_BEISPIELE = TypeAdapter(Annotated[list[Beispiel], Field(max_length=2)])


def _nutzernachricht(text: str, inhalt: list[dict]) -> dict:
    return {"role": "user", "content": [{"type": "text", "text": text}, *inhalt]}


def _bild(url: str) -> dict:
    return {"type": "image_url", "image_url": {"url": url}}


class Antwort(BaseModel):
    rechnung: Rechnung
    wahrscheinlichkeiten: dict[str, float]  # JSON-Pointer des Felds → Modell-Wahrscheinlichkeit
    fundstellen: dict[str, ocr.Fundstelle]  # JSON-Pointer des Felds → Fundstelle, nur im OCR-Pfad
    pipeline: Literal["ocr", "vision"]
    modell: str
    modell_digest: str | None  # aus Ollamas Modellliste; None, wenn die Modell-API keine liefert (llama-server)
    versionen: dict[str, str]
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


def _pdf(dokument: bytes, mime: str) -> pypdfium2.PdfDocument | None:
    """Das geöffnete PDF, None bei einem Bild; andere Formate und kaputte PDFs erreichen das Modell nicht."""
    if mime.startswith("image/"):
        return None
    if mime != "application/pdf":
        raise HTTPException(415, f"Dokumentformat {mime} wird nicht unterstützt (PDF oder Bild).")
    try:
        return pypdfium2.PdfDocument(dokument)
    except pypdfium2.PdfiumError as fehler:
        raise HTTPException(422, f"PDF nicht lesbar: {fehler}")


def hat_textschicht(dokument: bytes, mime: str) -> bool:
    pdf = _pdf(dokument, mime)
    return pdf is not None and any(seite.get_textpage().count_chars() > 0 for seite in pdf)


def seitenbilder(dokument: bytes, mime: str) -> list[str]:
    """Data-URLs je Seite: PDFs werden mit DPI gerendert, Bilder auf dieselbe Auflösung verkleinert."""
    pdf = _pdf(dokument, mime)
    if pdf is None:
        try:
            # shortcut: nur das erste Bild einer mehrseitigen TIFF, bei Bedarf alle Frames durchlaufen.
            bild = Image.open(io.BytesIO(dokument)).convert("RGB")
        except (OSError, Image.DecompressionBombError) as fehler:
            raise HTTPException(422, f"Bild nicht lesbar: {fehler}")
        bild.thumbnail((A4_LANGE_SEITE_PX, A4_LANGE_SEITE_PX))  # verkleinert nur, vergrößert nie
        return [_png_url(bild)]
    # pypdfium2 annotiert scale als int, nimmt aber float
    return [_png_url(seite.render(scale=DPI / 72).to_pil()) for seite in pdf]  # pyright: ignore[reportArgumentType]


@app.post("/seitenbilder")
async def seitenbilder_der_pruefoberflaeche(dokument: UploadFile) -> list[str]:
    """Seitenbilder wie im Vision-Pfad, für die Prüfoberfläche: Darüber liegen die Fundstellen (Anteile der Seite)."""
    daten = await dokument.read()
    with pypdfium2_lock:
        return seitenbilder(daten, dokument.content_type or "")


@app.post("/auslesen", response_model=Antwort)
async def auslesen(
    dokument: UploadFile,
    pipeline: Literal["ocr", "vision", "auto"] = Form(description="auto: OCR bei Textschicht, sonst Vision"),
    modell: str = Form(),
    beispiele: str = Form("[]", description="JSON-Liste mit höchstens 2 Few-Shot-Beispielen"),
    client: httpx.AsyncClient = Depends(modell_client),
) -> Antwort:
    start = time.perf_counter()
    try:
        few_shot = _BEISPIELE.validate_json(beispiele)
    except ValidationError as fehler:
        raise HTTPException(422, json.loads(fehler.json(include_url=False)))
    daten, mime = await dokument.read(), dokument.content_type or ""
    bilder: list[str] = []
    with pypdfium2_lock:  # pdfium ist nicht thread-sicher, Docling nutzt es nebenher im Threadpool
        if pipeline == "auto":
            pipeline = "ocr" if hat_textschicht(daten, mime) else "vision"
        if pipeline == "ocr":
            _pdf(daten, mime)  # dieselben Fehler wie im Vision-Pfad, bevor Docling startet
        else:
            bilder = seitenbilder(daten, mime)
    # Originale der Beispiele in der Form, in der auch das Dokument gelesen wird.
    beispiel_bilder: list[list[str]] = []
    beispiel_texte: list[str | None] = []
    for b in few_shot:
        if b.dokument is None:
            beispiel_texte.append(b.dokument_text)
            beispiel_bilder.append([b.dokument_bild] if b.dokument_bild else [])
            continue
        original, original_mime = b.original()
        if pipeline == "ocr":
            with pypdfium2_lock:
                _pdf(original, original_mime)
            try:
                beispiel_texte.append(ocr.markdown(await run_in_threadpool(ocr.lesen, original, original_mime)))
            except ConversionError as fehler:
                raise HTTPException(422, f"Docling kann das Original eines Beispiels nicht lesen: {fehler}")
            beispiel_bilder.append([])
        else:
            with pypdfium2_lock:
                beispiel_bilder.append(seitenbilder(original, original_mime))
            beispiel_texte.append(None)
    docling_dok = None
    if pipeline == "ocr":
        try:
            docling_dok = await run_in_threadpool(ocr.lesen, daten, mime)
        except ConversionError as fehler:
            raise HTTPException(422, f"Docling kann das Dokument nicht lesen: {fehler}")
        dokument_inhalt = _nutzernachricht(f"Lies dieses Dokument aus:\n\n{ocr.markdown(docling_dok)}", [])
    else:
        dokument_inhalt = _nutzernachricht("Lies dieses Dokument aus.", [_bild(url) for url in bilder])
    nachrichten = [{"role": "system", "content": SYSTEM_PROMPT}]
    for b, text, urls in zip(few_shot, beispiel_texte, beispiel_bilder):
        if text is not None:
            nachrichten.append(_nutzernachricht(f"Lies dieses Dokument aus:\n\n{text}", []))
        else:
            nachrichten.append(_nutzernachricht("Lies dieses Dokument aus.", [_bild(url) for url in urls]))
        nachrichten.append({"role": "assistant", "content": b.felder.model_dump_json()})
    nachrichten.append(dokument_inhalt)
    try:
        # Ollama lädt das Modell vorab, damit gpu_sekunden die Ladezeit nicht enthält; llama-server kennt das nicht (404).
        lade_start = time.perf_counter()
        laden = await client.post(f"{OLLAMA_URL}/api/generate", json={"model": modell})
        ladezeit_s = time.perf_counter() - lade_start if laden.is_success else 0.0
        tags = await client.get(f"{OLLAMA_URL}/api/tags")
        digest = next((m.get("digest") for m in tags.json().get("models", []) if m.get("name") == modell), None) if tags.is_success else None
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
        fundstellen=ocr.fundstellen(docling_dok, rechnung.model_dump(mode="json")) if docling_dok else {},
        pipeline=pipeline,
        modell=daten.get("model", modell),
        modell_digest=digest,
        versionen=VERSIONEN,
        laufzeit_s=time.perf_counter() - start,
        ladezeit_s=ladezeit_s,
        eingabetokens=daten["usage"]["prompt_tokens"],
        ausgabetokens=daten["usage"]["completion_tokens"],
        gpu_sekunden=gpu_sekunden,
    )

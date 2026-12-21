"""Zustandsloser Extraktionsdienst: Dokument rein, Rechnung mit Modell-Wahrscheinlichkeiten raus (ADR 0001);
für den Bildabgleich schreibt das Prüfmodell die Seiten ab (ADR 0003)."""

import base64
import importlib.metadata
import io
import os
import time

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
from pydantic import BaseModel, ValidationError

from extraktion import ocr
from extraktion.rechnung import SCHEMA, Rechnung
from extraktion.wahrscheinlichkeit import feldwahrscheinlichkeiten

MODELL_API_URL = os.getenv("MODELL_API_URL", "http://localhost:11434/v1")
OLLAMA_URL = MODELL_API_URL.removesuffix("/v1")
DPI = 150
A4_LANGE_SEITE_PX = round(297 / 25.4 * DPI)
# Fünf überlappende Streifen je Seite, je 30 % hoch: Am Stück lässt das Prüfmodell ganze Bereiche aus, und eine
# Wiederholungsschleife kostet höchstens ihren Streifen, die Überlappung deckt ihn ab (Spike Prüfmodell).
STREIFEN = tuple((i * 0.175, i * 0.175 + 0.3) for i in range(5))
STREIFEN_TOKENS = 800
# Normale Antworten brauchen unter 1000 Tokens; ohne Grenze hing ein Dokument in einer Wiederholungsschleife
# bis zum Zeitlimit und blockierte mit jeder Hangfire-Wiederholung den Lauf (Messung Testteil).
AUSLESE_TOKENS = 4096
# Höchstlänge je Textfeld, nur für das Modell: In der Schleife hängte es an die Anschrift endlos Adressen oder „null“
# an; mit der Grenze bricht das Feld ab und der Rest der Rechnung wird trotzdem ausgelesen. Echte Werte sind kürzer.
TEXTFELD_ZEICHEN = 300


def _gedeckelt(knoten):
    if isinstance(knoten, dict):
        typ = knoten.get("type")
        zusatz = {"maxLength": TEXTFELD_ZEICHEN} if typ == "string" or (isinstance(typ, list) and "string" in typ) else {}
        return {**{k: _gedeckelt(v) for k, v in knoten.items()}, **zusatz}
    return [_gedeckelt(v) for v in knoten] if isinstance(knoten, list) else knoten


ANFRAGESCHEMA = _gedeckelt(SCHEMA)

SYSTEM_PROMPT = (
    "Du liest Eingangsrechnungen aus. Bestimme den Dokumenttyp und übernimm Kopfdaten und Positionen "
    "genau so, wie sie auf dem Dokument stehen. Erfinde nichts: Fehlt eine Angabe, setze null. "
    # Ohne diese Unterscheidung las das Modell im Messlauf V5 alle 8 Mahnungen und 6 Lieferscheine als Rechnung.
    "Der Dokumenttyp richtet sich nach Überschrift und Zweck, nicht danach, ob Rechnungsnummer und Betrag vorkommen: "
    "Mahnung ist eine Mahnung oder Zahlungserinnerung, die den offenen Betrag einer früheren Rechnung einfordert; "
    "Gutschrift schreibt dem Empfänger einen Betrag gut; Sonstiges ist alles, was nichts abrechnet, etwa ein "
    "Lieferschein ohne Preise. Nur ein Dokument, das selbst eine Leistung abrechnet, ist eine Rechnung. "
    # Docling liest den Adressblock des Empfängers oft vor dem Briefkopf: ohne diesen Hinweis nahm das Modell
    # in 18 von 50 Kalibrierungsdokumenten die UID des Empfängers als ust_idnr, mit ihm in 4 (alle Scan stark).
    "Der Text wurde aus dem Seitenlayout gewonnen, seine Reihenfolge sagt nichts darüber, wer Lieferant ist. "
    "Lieferant ist, wer die Rechnung ausstellt und das Geld bekommt: Seine Angaben stehen meist in der Fußzeile "
    "zusammen mit Bankverbindung und IBAN. Die Bankverbindung gehört immer ihm; Lieferantenname und ust_idnr "
    "nimmst du von der Partei, zu der sie gehört. Empfänger ist die andere Partei, an die die Rechnung adressiert "
    "ist; eine USt-IdNr. bei ihrer Anschrift ist empfaenger.uid und niemals ust_idnr. Eine Anschrift ist genau "
    "eine Adresse (Straße mit Hausnummer, PLZ und Ort) einer einzigen Partei und enthält nie Name oder Adresse der "
    "anderen Partei. "
    "Stehen Bezeichnungen (etwa Rechnungsnummer, Rechnungsdatum, Ihre Bestellung) als Block untereinander und die "
    "Werte als eigener Block darunter, gehören sie in derselben Reihenfolge zusammen: erste Bezeichnung zum ersten Wert. "
    "Datumsangaben im Format JJJJ-MM-TT, Beträge als Zahl mit Punkt als Dezimaltrenner, Steuersätze in Prozent."
)

# Im Evaluationslauf gespeichert, damit Messungen reproduzierbar bleiben (SPEC: Versionen pinnen).
VERSIONEN = {paket: importlib.metadata.version(paket) for paket in ("extraktion", "docling")}

app = FastAPI(title="Extraktionsdienst")


def _nutzernachricht(text: str) -> dict:
    return {"role": "user", "content": [{"type": "text", "text": text}]}


class Antwort(BaseModel):
    rechnung: Rechnung
    wahrscheinlichkeiten: dict[str, float]  # JSON-Pointer des Felds → Modell-Wahrscheinlichkeit
    fundstellen: dict[str, ocr.Fundstelle]  # JSON-Pointer des Felds → Fundstelle im Docling-Text
    modell: str
    modell_digest: str | None  # aus Ollamas Modellliste; None, wenn die Modell-API keine liefert (llama-server)
    versionen: dict[str, str]
    laufzeit_s: float
    ladezeit_s: float  # Laden des Modells in den VRAM, in gpu_sekunden nicht enthalten
    eingabetokens: int
    ausgabetokens: int
    gpu_sekunden: float


class Streifen(BaseModel):
    seite: int
    oben: float  # Anteil der Seitenhöhe, Ursprung oben
    unten: float
    text: str


class Abschrift(BaseModel):
    streifen: list[Streifen]
    modell: str
    modell_digest: str | None
    versionen: dict[str, str]
    laufzeit_s: float
    ladezeit_s: float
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


def seitenbilder(dokument: bytes, mime: str) -> list[Image.Image]:
    """Die Seiten: PDFs werden mit DPI gerendert, Bilder auf dieselbe Auflösung verkleinert."""
    pdf = _pdf(dokument, mime)
    if pdf is None:
        try:
            # shortcut: nur das erste Bild einer mehrseitigen TIFF, bei Bedarf alle Frames durchlaufen.
            bild = Image.open(io.BytesIO(dokument)).convert("RGB")
        except (OSError, Image.DecompressionBombError) as fehler:
            raise HTTPException(422, f"Bild nicht lesbar: {fehler}")
        bild.thumbnail((A4_LANGE_SEITE_PX, A4_LANGE_SEITE_PX))  # verkleinert nur, vergrößert nie
        return [bild]
    # pypdfium2 annotiert scale als int, nimmt aber float
    return [seite.render(scale=DPI / 72).to_pil().convert("RGB") for seite in pdf]  # pyright: ignore[reportArgumentType]


@app.post("/seitenbilder")
async def seitenbilder_der_pruefoberflaeche(dokument: UploadFile) -> list[str]:
    """Seitenbilder für die Prüfoberfläche: Darüber liegen die Fundstellen (Anteile der Seite)."""
    daten = await dokument.read()
    with pypdfium2_lock:
        return [_png_url(bild) for bild in seitenbilder(daten, dokument.content_type or "")]


async def _vorladen(client: httpx.AsyncClient, modell: str) -> tuple[float, str | None]:
    """Ladezeit und Digest. Ollama lädt das Modell vorab, damit gpu_sekunden die Ladezeit nicht enthält;
    llama-server kennt beide Endpunkte nicht (404): Ladezeit 0, kein Digest."""
    lade_start = time.perf_counter()
    laden = await client.post(f"{OLLAMA_URL}/api/generate", json={"model": modell})
    ladezeit_s = time.perf_counter() - lade_start if laden.is_success else 0.0
    tags = await client.get(f"{OLLAMA_URL}/api/tags")
    namen = {modell, modell if ":" in modell else modell + ":latest"}  # ohne Tag meint Ollama :latest
    digest = next((m.get("digest") for m in tags.json().get("models", []) if m.get("name") in namen), None) if tags.is_success else None
    return ladezeit_s, digest


@app.post("/abschreiben", response_model=Abschrift)
async def abschreiben(dokument: UploadFile, modell: str = Form(), client: httpx.AsyncClient = Depends(modell_client)) -> Abschrift:
    """Das Prüfmodell schreibt jede Seite in Streifen ab; welche Werte bestätigt sind, entscheidet der Kern (ADR 0003)."""
    start = time.perf_counter()
    daten = await dokument.read()
    with pypdfium2_lock:
        seiten = seitenbilder(daten, dokument.content_type or "")
    streifen: list[Streifen] = []
    gpu_sekunden = 0.0
    try:
        ladezeit_s, digest = await _vorladen(client, modell)
        for nummer, seite in enumerate(seiten, start=1):
            breite, hoehe = seite.size
            for oben, unten in STREIFEN:
                puffer = io.BytesIO()
                seite.crop((0, int(oben * hoehe), breite, int(unten * hoehe))).save(puffer, format="PNG")
                # Nur die native API: Über /v1 gehen die Steuerzeichen von DeepSeek-OCR verloren (Spike Prüfmodell).
                modell_start = time.perf_counter()
                r = await client.post(f"{OLLAMA_URL}/api/generate", json={
                    "model": modell, "prompt": "Free OCR.", "images": [base64.b64encode(puffer.getvalue()).decode()],
                    "stream": False, "options": {"temperature": 0, "num_predict": STREIFEN_TOKENS}})
                gpu_sekunden += time.perf_counter() - modell_start
                if r.is_error:
                    raise HTTPException(502, f"Prüfmodell antwortet {r.status_code}: {r.text}")
                try:
                    text = r.json()["response"]
                except (ValueError, KeyError) as fehler:
                    raise HTTPException(502, f"Antwort des Prüfmodells unlesbar: {fehler!r}")
                streifen.append(Streifen(seite=nummer, oben=oben, unten=unten, text=text))
    except httpx.HTTPError as fehler:
        raise HTTPException(502, f"Prüfmodell-Aufruf fehlgeschlagen: {fehler!r}")
    return Abschrift(streifen=streifen, modell=modell, modell_digest=digest, versionen=VERSIONEN,
                     laufzeit_s=time.perf_counter() - start, ladezeit_s=ladezeit_s, gpu_sekunden=gpu_sekunden)


@app.post("/auslesen", response_model=Antwort)
async def auslesen(
    dokument: UploadFile,
    modell: str = Form(),
    client: httpx.AsyncClient = Depends(modell_client),
) -> Antwort:
    """Docling macht das Dokument zu Text (Textschicht, sonst OCR), das Modell liest daraus die Rechnung aus (ADR 0003)."""
    start = time.perf_counter()
    daten, mime = await dokument.read(), dokument.content_type or ""
    with pypdfium2_lock:  # pdfium ist nicht thread-sicher, Docling nutzt es nebenher im Threadpool
        _pdf(daten, mime)  # unbekannte Formate und kaputte PDFs, bevor Docling startet
    try:
        docling_dok = await run_in_threadpool(ocr.lesen, daten, mime)
    except ConversionError as fehler:
        raise HTTPException(422, f"Docling kann das Dokument nicht lesen: {fehler}")
    nachrichten = [
        {"role": "system", "content": SYSTEM_PROMPT},
        _nutzernachricht(f"Lies dieses Dokument aus:\n\n{ocr.markdown(docling_dok)}"),
    ]
    try:
        ladezeit_s, digest = await _vorladen(client, modell)
        modell_start = time.perf_counter()
        r = await client.post(
            "/chat/completions",
            json={
                "model": modell,
                "messages": nachrichten,
                "temperature": 0,
                "max_tokens": AUSLESE_TOKENS,
                "reasoning_effort": "none",  # think: false ignoriert Ollama über /v1 (Spike 01)
                "logprobs": True,
                "response_format": {"type": "json_schema", "json_schema": {"name": "rechnung", "schema": ANFRAGESCHEMA}},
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
    if wahl.get("finish_reason") == "length":
        raise HTTPException(502, f"Modellantwort am Tokenlimit ({AUSLESE_TOKENS}) abgeschnitten, vermutlich Wiederholungsschleife")
    try:
        rechnung = Rechnung.model_validate_json(inhalt)
    except ValidationError as fehler:
        raise HTTPException(502, f"Modellantwort passt nicht zum Rechnungsschema: {fehler}")
    return Antwort(
        rechnung=rechnung,
        wahrscheinlichkeiten=feldwahrscheinlichkeiten(inhalt, (wahl.get("logprobs") or {}).get("content")),
        fundstellen=ocr.fundstellen(docling_dok, rechnung.model_dump(mode="json")),
        modell=daten.get("model", modell),
        modell_digest=digest,
        versionen=VERSIONEN,
        laufzeit_s=time.perf_counter() - start,
        ladezeit_s=ladezeit_s,
        eingabetokens=daten["usage"]["prompt_tokens"],
        ausgabetokens=daten["usage"]["completion_tokens"],
        gpu_sekunden=gpu_sekunden,
    )

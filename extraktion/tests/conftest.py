import io
import json
import math
import re
import time
from pathlib import Path

import httpx
import pypdfium2
import pytest
from fastapi.testclient import TestClient

from extraktion.app import app, modell_client

SCHEMA = json.loads((Path(__file__).parents[2] / "schema" / "rechnung.schema.json").read_text(encoding="utf-8"))


@pytest.fixture
def beispiel() -> dict:
    return json.loads((Path(__file__).parent / "rechnung_beispiel.json").read_text(encoding="utf-8"))


def pdf(seiten: int = 1) -> bytes:
    dok = pypdfium2.PdfDocument.new()
    for _ in range(seiten):
        dok.new_page(595, 842)  # A4 in Punkt
    puffer = io.BytesIO()
    dok.save(puffer)
    return puffer.getvalue()


def modell_antwort(inhalt: str, logprob=lambda token: math.log(0.99), mit_logprobs: bool = True) -> dict:
    """Antwort wie von Ollamas OpenAI-kompatibler API; Tokens grob nach Wörtern geschnitten."""
    tokens = re.findall(r"\w+|\s+|[^\w\s]", inhalt)
    antwort = {
        "model": "qwen3.5:4b",
        "choices": [{"index": 0, "message": {"role": "assistant", "content": inhalt}, "finish_reason": "stop"}],
        "usage": {"prompt_tokens": 1234, "completion_tokens": 321, "total_tokens": 1555},
    }
    if mit_logprobs:
        antwort["choices"][0]["logprobs"] = {
            "content": [{"token": t, "logprob": logprob(t), "bytes": list(t.encode())} for t in tokens]
        }
    return antwort


class ModellAttrappe:
    """Attrappe der OpenAI-kompatiblen Modell-API; merkt sich die Anfragen."""

    def __init__(self, antwort, laden: httpx.Response, ladedauer: float, tags: httpx.Response):
        self.antwort = antwort  # dict, httpx.Response oder Exception; beim Abschreiben: Funktion (Anfrage, Nummer) → Text
        self.laden = laden  # Antwort auf Ollamas Vorladen über /api/generate
        self.tags = tags  # Antwort auf Ollamas Modellliste /api/tags (Digest)
        self.ladedauer = ladedauer
        self.anfragen: list[dict] = []
        self.ladeanfragen: list[dict] = []
        self.abschreibanfragen: list[dict] = []

    def __call__(self, request: httpx.Request) -> httpx.Response:
        if request.url.path == "/api/generate" and "images" in (anfrage := json.loads(request.content)):
            self.abschreibanfragen.append(anfrage)
            if isinstance(self.antwort, Exception):
                raise self.antwort
            if isinstance(self.antwort, httpx.Response):
                return self.antwort
            return httpx.Response(200, json={"model": anfrage["model"], "response": self.antwort(anfrage, len(self.abschreibanfragen)), "done": True})
        if request.url.path == "/api/generate":
            self.ladeanfragen.append(json.loads(request.content))
            time.sleep(self.ladedauer)
            return self.laden
        if request.url.path == "/api/tags":
            return self.tags
        self.anfragen.append(json.loads(request.content))
        assert request.url.path.endswith("/chat/completions")
        if isinstance(self.antwort, Exception):
            raise self.antwort
        if isinstance(self.antwort, httpx.Response):
            return self.antwort
        return httpx.Response(200, json=self.antwort)


@pytest.fixture
def dienst():
    """Liefert (TestClient, Setzer der Modellantwort)."""
    attrappen = []

    def mit_antwort(antwort, laden=httpx.Response(200, json={"done": True, "done_reason": "load"}), ladedauer=0.0,
                    tags=httpx.Response(200, json={"models": [{"name": "qwen3.5:4b", "digest": "d8b0f5e9760c" + "0" * 52}]})):
        attrappe = ModellAttrappe(antwort, laden, ladedauer, tags)
        attrappen.append(attrappe)
        app.dependency_overrides[modell_client] = lambda: httpx.AsyncClient(
            transport=httpx.MockTransport(attrappe), base_url="http://modell/v1"
        )
        return attrappe

    yield TestClient(app), mit_antwort
    app.dependency_overrides.clear()


DOKUMENTE = Path(__file__).parent / "dokumente"


def auslesen(client, dokument=None, dateiname="rechnung.pdf", mime="application/pdf", **form):
    """Standard: eine digitale Generator-Rechnung, denn jedes Dokument läuft echt durch Docling."""
    daten = {"modell": "qwen3.5:4b", **form}
    inhalt = dokument or (DOKUMENTE / "digital.pdf").read_bytes()
    return client.post("/auslesen", data=daten, files={"dokument": (dateiname, inhalt, mime)})


def abschreiben(client, dokument=None, mime="application/pdf", modell="deepseek-ocr"):
    return client.post("/abschreiben", data={"modell": modell}, files={"dokument": ("rechnung.pdf", dokument or pdf(), mime)})


def ohne_hoechstlaenge(knoten):
    """Das Anfrage-Schema ohne die Höchstlängen, die nur das Modell begrenzen."""
    if isinstance(knoten, dict):
        return {k: ohne_hoechstlaenge(v) for k, v in knoten.items() if k != "maxLength"}
    if isinstance(knoten, list):
        return [ohne_hoechstlaenge(v) for v in knoten]
    return knoten

import base64
import io
import json
import math

import httpx
import jsonschema
import pytest
from PIL import Image

from conftest import SCHEMA, auslesen, modell_antwort, pdf


def test_vision_pfad_liefert_rechnung_nach_schema_und_messwerte(dienst, beispiel):
    client, mit_antwort = dienst
    mit_antwort(modell_antwort(json.dumps(beispiel, ensure_ascii=False)))

    r = auslesen(client, pdf(seiten=2))

    assert r.status_code == 200, r.text
    body = r.json()
    jsonschema.validate(body["rechnung"], SCHEMA, format_checker=jsonschema.FormatChecker())
    assert body["rechnung"] == beispiel
    assert body["pipeline"] == "vision"
    assert body["modell"] == "qwen3.5:4b"
    assert body["eingabetokens"] == 1234
    assert body["ausgabetokens"] == 321
    assert body["laufzeit_s"] >= body["gpu_sekunden"] >= 0


def test_modellaufruf_erzwingt_schema_ohne_thinking_mit_logprobs_und_seitenbildern(dienst, beispiel):
    client, mit_antwort = dienst
    attrappe = mit_antwort(modell_antwort(json.dumps(beispiel)))

    auslesen(client, pdf(seiten=2), modell="qwen3.6:27b")

    anfrage = attrappe.anfragen[0]
    assert anfrage["model"] == "qwen3.6:27b"
    assert anfrage["temperature"] == 0
    assert anfrage["reasoning_effort"] == "none"  # Ollama ignoriert think über /v1 (Spike 01)
    assert anfrage["logprobs"] is True
    assert anfrage["response_format"]["type"] == "json_schema"
    assert anfrage["response_format"]["json_schema"]["schema"] == SCHEMA
    bilder = _bild_urls(attrappe)
    assert len(bilder) == 2
    assert all(url.startswith("data:image/png;base64,") for url in bilder)


def test_feldwahrscheinlichkeit_ist_kleinste_tokenwahrscheinlichkeit_im_wert(dienst, beispiel):
    client, mit_antwort = dienst
    unsicher = {"0042": 0.4, "rechnungsnummer": 0.05, "7781": 0.7, "Kopierpapier": 0.6, "Pkg": 0.3}
    mit_antwort(
        modell_antwort(
            json.dumps(beispiel, ensure_ascii=False),
            logprob=lambda t: math.log(unsicher.get(t, 0.99)),
        )
    )

    w = auslesen(client).json()["wahrscheinlichkeiten"]

    # Der Schlüssel "rechnungsnummer" ist unsicher (0.05), zählt aber nicht: nur Tokens im Wert "RE-2026-0042".
    assert w["/kopfdaten/rechnungsnummer"] == pytest.approx(0.4)
    assert w["/kopfdaten/bestellnummer"] == pytest.approx(0.7)
    assert w["/kopfdaten/bruttobetrag"] == pytest.approx(0.99)
    assert w["/kopfdaten/steuernummer"] == pytest.approx(0.99)  # null ist auch ein ausgelesener Wert
    assert w["/kopfdaten/lieferant/name"] == pytest.approx(0.99)
    assert w["/positionen/0/beschreibung"] == pytest.approx(0.6)
    assert w["/positionen/0/einheit"] == pytest.approx(0.3)
    assert w["/dokumenttyp"] == pytest.approx(0.99)
    assert len(w) == 26  # jedes Blattfeld genau einmal: Dokumenttyp + 19 Kopfdaten + 6 der einen Position


def test_ohne_logprobs_bleiben_die_wahrscheinlichkeiten_leer(dienst, beispiel):
    client, mit_antwort = dienst
    mit_antwort(modell_antwort(json.dumps(beispiel), mit_logprobs=False))

    r = auslesen(client)

    assert r.status_code == 200
    assert r.json()["wahrscheinlichkeiten"] == {}


@pytest.mark.parametrize("pipeline", ["vision", "ocr"])
def test_few_shot_beispiele_stehen_als_vorherige_runden_im_prompt(dienst, beispiel, pipeline):
    client, mit_antwort = dienst
    attrappe = mit_antwort(modell_antwort(json.dumps(beispiel)))
    korrigiert = {**beispiel, "dokumenttyp": "Gutschrift"}
    beispiele = [
        {"dokument_text": "Gutschrift Nr. GS-1 ...", "felder": korrigiert},
        {"dokument_bild": "data:image/png;base64,QUJD", "felder": beispiel},
    ]

    r = auslesen(client, pipeline=pipeline, beispiele=json.dumps(beispiele))

    assert r.status_code == 200, r.text
    nachrichten = attrappe.anfragen[0]["messages"]
    assert [n["role"] for n in nachrichten] == ["system", "user", "assistant", "user", "assistant", "user"]
    assert "Gutschrift Nr. GS-1 ..." in json.dumps(nachrichten[1]["content"])
    assert json.loads(nachrichten[2]["content"]) == korrigiert
    assert {"type": "image_url", "image_url": {"url": "data:image/png;base64,QUJD"}} in nachrichten[3]["content"]
    assert json.loads(nachrichten[4]["content"]) == beispiel


def test_mehr_als_zwei_beispiele_werden_abgelehnt(dienst, beispiel):
    client, mit_antwort = dienst
    attrappe = mit_antwort(modell_antwort(json.dumps(beispiel)))
    eins = {"dokument_text": "x", "felder": beispiel}

    r = auslesen(client, beispiele=json.dumps([eins, eins, eins]))

    assert r.status_code == 422
    assert attrappe.anfragen == []


def test_beispiel_braucht_genau_text_oder_bild(dienst, beispiel):
    client, mit_antwort = dienst
    mit_antwort(modell_antwort(json.dumps(beispiel)))

    r = auslesen(client, beispiele=json.dumps([{"felder": beispiel}]))

    assert r.status_code == 422


@pytest.mark.parametrize(
    "antwort",
    [
        httpx.ConnectError("Verbindung abgelehnt"),
        httpx.Response(404, json={"error": {"message": 'model "qwen3.5:4b" not found'}}),
        httpx.Response(500, text="CUDA out of memory"),
    ],
    ids=["nicht-erreichbar", "modell-fehlt", "serverfehler"],
)
def test_fehler_der_modell_api_ergeben_502_mit_ursache(dienst, antwort):
    client, mit_antwort = dienst
    mit_antwort(antwort)

    r = auslesen(client)

    assert r.status_code == 502
    assert r.json()["detail"]


@pytest.mark.parametrize("inhalt", ['{"dokumenttyp": "Rechnung"}', "kein json", '{"dokumenttyp": "Rechn'])
def test_modellantwort_ausserhalb_des_schemas_ergibt_502(dienst, inhalt):
    client, mit_antwort = dienst
    mit_antwort(modell_antwort(inhalt))

    assert auslesen(client).status_code == 502


def test_scan_wird_wie_ein_pdf_auf_a4_mit_150_dpi_verkleinert(dienst, beispiel):
    client, mit_antwort = dienst
    attrappe = mit_antwort(modell_antwort(json.dumps(beispiel)))
    scan = io.BytesIO()
    Image.new("RGB", (2480, 3508), "white").save(scan, format="JPEG")  # A4 mit 300 dpi

    r = auslesen(client, scan.getvalue(), "scan.jpg", "image/jpeg")

    assert r.status_code == 200, r.text
    (url,) = _bild_urls(attrappe)
    assert url.startswith("data:image/png;base64,")
    assert Image.open(io.BytesIO(base64.b64decode(url.split(",", 1)[1]))).size == (1240, 1754)


def test_ladezeit_wird_getrennt_von_den_gpu_sekunden_ausgewiesen(dienst, beispiel):
    client, mit_antwort = dienst
    attrappe = mit_antwort(modell_antwort(json.dumps(beispiel)), ladedauer=0.3)

    body = auslesen(client, modell="qwen3.6:27b").json()

    assert attrappe.ladeanfragen == [{"model": "qwen3.6:27b"}]
    assert body["ladezeit_s"] >= 0.3
    assert body["gpu_sekunden"] < 0.3
    assert body["laufzeit_s"] >= body["ladezeit_s"] + body["gpu_sekunden"]


def test_ohne_ollama_vorladen_etwa_bei_llama_server_ist_die_ladezeit_null(dienst, beispiel):
    client, mit_antwort = dienst
    mit_antwort(modell_antwort(json.dumps(beispiel)), laden=httpx.Response(404))

    r = auslesen(client)

    assert r.status_code == 200, r.text
    assert r.json()["ladezeit_s"] == 0


def _bild_urls(attrappe):
    return [t["image_url"]["url"] for t in attrappe.anfragen[0]["messages"][-1]["content"] if t["type"] == "image_url"]


@pytest.mark.parametrize("pipeline", ["vision", "ocr", "auto"])
@pytest.mark.parametrize(
    "dokument, mime, status",
    [(b"<xml/>", "application/xml", 415), (b"%PDF-kaputt", "application/pdf", 422), (b"kein bild", "image/jpeg", 422)],
)
def test_unbrauchbare_dokumente_erreichen_das_modell_nicht(dienst, beispiel, dokument, mime, status, pipeline):
    client, mit_antwort = dienst
    attrappe = mit_antwort(modell_antwort(json.dumps(beispiel)))

    assert auslesen(client, dokument, "datei", mime, pipeline=pipeline).status_code == status
    assert attrappe.anfragen == []


def test_seitenbilder_fuer_die_pruefoberflaeche(dienst):
    client, _ = dienst

    r = client.post("/seitenbilder", files={"dokument": ("rechnung.pdf", pdf(seiten=2), "application/pdf")})

    assert r.status_code == 200, r.text
    bilder = r.json()
    assert len(bilder) == 2
    assert all(url.startswith("data:image/png;base64,") for url in bilder)
    assert client.post("/seitenbilder", files={"dokument": ("x.xml", b"<xml/>", "application/xml")}).status_code == 415

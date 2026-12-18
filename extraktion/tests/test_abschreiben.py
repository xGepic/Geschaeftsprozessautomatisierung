import base64
import io

import httpx
import pytest
from PIL import Image

from conftest import abschreiben, pdf

DEEPSEEK = {"models": [{"name": "deepseek-ocr:latest", "digest": "0e7b018b8a22" + "0" * 52}]}


def test_jede_seite_wird_in_fuenf_ueberlappenden_streifen_abgeschrieben(dienst):
    client, mit_antwort = dienst
    attrappe = mit_antwort(lambda anfrage, nummer: f"Streifen {nummer}", tags=httpx.Response(200, json=DEEPSEEK))

    r = abschreiben(client, pdf(seiten=2))

    assert r.status_code == 200, r.text
    body = r.json()
    assert [(s["seite"], s["oben"], s["unten"], s["text"]) for s in body["streifen"]] == [
        (seite, pytest.approx(i * 0.175), pytest.approx(i * 0.175 + 0.3), f"Streifen {(seite - 1) * 5 + i + 1}")
        for seite in (1, 2) for i in range(5)
    ]
    assert body["modell"] == "deepseek-ocr"
    assert body["modell_digest"] == "0e7b018b8a22" + "0" * 52
    assert body["laufzeit_s"] >= body["gpu_sekunden"] >= 0
    assert set(body["versionen"]) == {"extraktion", "docling"}
    # Das Prüfmodell bekommt nur den Streifen, keinen Wert (ADR 0003), über Ollamas native API.
    anfrage = attrappe.abschreibanfragen[0]
    assert anfrage["prompt"] == "Free OCR."
    assert anfrage["stream"] is False
    assert anfrage["options"] == {"temperature": 0, "num_predict": 800}
    streifen = Image.open(io.BytesIO(base64.b64decode(anfrage["images"][0])))
    assert streifen.size == (1240, round(1754 * 0.3))  # A4 mit 150 dpi, 30 % der Höhe


@pytest.mark.parametrize("antwort", [
    httpx.ConnectError("Ollama läuft nicht"),
    httpx.Response(500, text="model not found"),
    httpx.Response(200, text="kein JSON"),
    httpx.Response(200, json={"error": "out of memory"}),
], ids=["nicht_erreichbar", "fehlerstatus", "kein_json", "ohne_text"])
def test_fehler_des_pruefmodells_ergeben_502_mit_ursache(dienst, antwort):
    client, mit_antwort = dienst
    mit_antwort(antwort)

    r = abschreiben(client)

    assert r.status_code == 502
    assert "Prüfmodell" in r.json()["detail"]


def test_ein_scan_als_bild_ist_eine_seite(dienst):
    client, mit_antwort = dienst
    mit_antwort(lambda anfrage, nummer: "")
    puffer = io.BytesIO()
    Image.new("RGB", (2480, 3508), "white").save(puffer, format="JPEG")  # A4 mit 300 dpi

    r = abschreiben(client, puffer.getvalue(), mime="image/jpeg")

    assert r.status_code == 200, r.text
    assert {s["seite"] for s in r.json()["streifen"]} == {1}
    assert len(r.json()["streifen"]) == 5

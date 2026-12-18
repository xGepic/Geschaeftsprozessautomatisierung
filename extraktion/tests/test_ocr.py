"""Auslesen: Docling läuft echt auf festen Generator-Dokumenten (tests/dokumente), das Modell ist eine Attrappe."""

import io
import json
from pathlib import Path

import jsonschema
import pypdfium2
import pytest
from PIL import Image

from conftest import SCHEMA, auslesen, modell_antwort, ohne_hoechstlaenge
from extraktion.app import SYSTEM_PROMPT

DOKUMENTE = Path(__file__).parent / "dokumente"


def dokument(name: str) -> bytes:
    return (DOKUMENTE / f"{name}.pdf").read_bytes()


def wahrheit(name: str) -> dict:
    return json.loads((DOKUMENTE / f"{name}.json").read_text(encoding="utf-8"))["rechnung"]


def _text_der_nachricht(anfrage: dict) -> str:
    (teil,) = anfrage["messages"][-1]["content"]
    assert teil["type"] == "text"  # kein Seitenbild beim Auslesen
    return teil["text"]


def test_auslesen_schickt_docling_markdown_mit_prompt_und_schema(dienst):
    client, mit_antwort = dienst
    rechnung = wahrheit("digital")
    attrappe = mit_antwort(modell_antwort(json.dumps(rechnung, ensure_ascii=False)))

    r = auslesen(client, dokument("digital"))

    assert r.status_code == 200, r.text
    body = r.json()
    jsonschema.validate(body["rechnung"], SCHEMA, format_checker=jsonschema.FormatChecker())
    anfrage = attrappe.anfragen[0]
    assert anfrage["messages"][0] == {"role": "system", "content": SYSTEM_PROMPT}
    assert ohne_hoechstlaenge(anfrage["response_format"]["json_schema"]["schema"]) == SCHEMA
    markdown = _text_der_nachricht(anfrage)
    for gedruckt in ["RE-2026-0101", "DE26899946460880738168", "1.246,46", "Mülichen"]:
        assert gedruckt in markdown
    # Tabellenstruktur: Die Position steht als eine Markdown-Zeile mit ihrem Betrag.
    zeile = next(z for z in markdown.splitlines() if "Schreibtischleuchte LED" in z)
    assert zeile.startswith("|") and "389,09" in zeile


@pytest.mark.parametrize(
    "zeiger, gedruckt",
    [
        ("/kopfdaten/rechnungsnummer", "RE-2026-0101"),
        ("/kopfdaten/iban", "DE26899946460880738168"),
        ("/kopfdaten/bruttobetrag", "1.246,46"),
        ("/kopfdaten/rechnungsdatum", "30.10.2026"),
        ("/positionen/0/beschreibung", "Schreibtischleuchte LED"),
    ],
)
def test_fundstelle_eines_feldes_umschliesst_den_gedruckten_wert(dienst, zeiger, gedruckt):
    client, mit_antwort = dienst
    mit_antwort(modell_antwort(json.dumps(wahrheit("digital"), ensure_ascii=False)))

    f = auslesen(client, dokument("digital")).json()["fundstellen"][zeiger]

    assert f["seite"] == 1
    assert 0 <= f["links"] < f["rechts"] <= 1 and 0 <= f["oben"] < f["unten"] <= 1
    # Unabhängige Wahrheit: die Textschicht des PDFs innerhalb der Box (PDF-Punkte, Ursprung unten links).
    seite = pypdfium2.PdfDocument(dokument("digital"))[0]
    breite, hoehe = seite.get_size()
    text = seite.get_textpage().get_text_bounded(
        left=f["links"] * breite, right=f["rechts"] * breite, top=(1 - f["oben"]) * hoehe, bottom=(1 - f["unten"]) * hoehe
    )
    assert gedruckt in text


def test_feld_ohne_gedruckten_wert_hat_keine_fundstelle(dienst):
    client, mit_antwort = dienst
    rechnung = wahrheit("digital")
    rechnung["kopfdaten"]["bestellnummer"] = "NIRGENDS-123"  # das Modell halluziniert
    mit_antwort(modell_antwort(json.dumps(rechnung, ensure_ascii=False)))

    fundstellen = auslesen(client, dokument("digital")).json()["fundstellen"]

    assert "/kopfdaten/bestellnummer" not in fundstellen
    assert "/kopfdaten/steuernummer" not in fundstellen  # null steht nirgends


def test_scans_werden_per_tesseract_gelesen(dienst):
    client, mit_antwort = dienst
    rechnung = wahrheit("scan")
    attrappe = mit_antwort(modell_antwort(json.dumps(rechnung, ensure_ascii=False)))

    r = auslesen(client, dokument("scan"))

    assert r.status_code == 200, r.text
    assert rechnung["kopfdaten"]["rechnungsnummer"] in _text_der_nachricht(attrappe.anfragen[0])



"""Spike Ticket 01: Trennen Logprobs bei Schema-Zwang, Bild und think=false richtige von falschen Feldwerten?

Aufruf (Ollama läuft, Modelle sind gezogen):
    uv run --project extraktion python spike/logprobs_spike.py [modell ...]
Für llama.cpp: MODELL_API_URL=http://localhost:8080/v1 setzen. Ausgabe ist Markdown für docs/spike-logprobs.md.
"""

import base64
import io
import json
import subprocess
import sys
import time
from pathlib import Path

import httpx
from fastapi.testclient import TestClient
from PIL import Image, ImageDraw, ImageFilter, ImageFont

from extraktion.app import MODELL_API_URL, app

OLLAMA = MODELL_API_URL.removesuffix("/v1")
MODELLE = sys.argv[1:] or ["qwen3.5:4b", "qwen3.6:27b"]
GT = json.loads((Path(__file__).parents[1] / "extraktion" / "tests" / "rechnung_beispiel.json").read_text("utf-8"))


def rechnungsbild(gt: dict, unschaerfe: float) -> bytes:
    """A4 mit 150 dpi; Unschärfe provoziert Lesefehler, damit es falsche Werte zum Vergleichen gibt."""
    k, p = gt["kopfdaten"], gt["positionen"][0]
    zeilen = [
        k["lieferant"]["name"], k["lieferant"]["anschrift"], f"USt-IdNr.: {k['ust_idnr']}", "",
        k["empfaenger"]["name"], k["empfaenger"]["anschrift"], f"UID: {k['empfaenger']['uid']}", "",
        f"{gt['dokumenttyp'].upper()} Nr. {k['rechnungsnummer']}", f"Rechnungsdatum: {k['rechnungsdatum']}",
        f"Leistungsdatum: {k['leistungszeitraum']['von']}", f"Ihre Bestellung: {k['bestellnummer']}", "",
        "Beschreibung            Menge  Einheit  Einzelpreis  USt   Betrag",
        f"{p['beschreibung']:<22} {p['menge']:>6} {p['einheit']:>7} {p['einzelpreis_netto']:>11.2f} "
        f"{p['steuersatz']:>4}% {p['betrag_netto']:>8.2f}", "",
        *(f"Netto {s['steuersatz']}%: {s['nettobetrag']:.2f} {k['waehrung']}   USt: {s['steuerbetrag']:.2f}"
          for s in k["steuern"]),
        f"Gesamtbetrag: {k['bruttobetrag']:.2f} {k['waehrung']}", "",
        f"Zahlbar bis {k['faelligkeitsdatum']} auf IBAN {k['iban']}",
    ]
    bild = Image.new("L", (1240, 1754), 255)
    zeichnen, schrift = ImageDraw.Draw(bild), ImageFont.truetype("cour.ttf", 22)
    for i, zeile in enumerate(zeilen):
        zeichnen.text((100, 120 + i * 36), zeile, font=schrift, fill=0)
    puffer = io.BytesIO()
    bild.filter(ImageFilter.GaussianBlur(unschaerfe)).save(puffer, format="PNG")
    return puffer.getvalue()


def blaetter(wert, pfad=""):
    if isinstance(wert, dict):
        for k, v in wert.items():
            yield from blaetter(v, f"{pfad}/{k}")
    elif isinstance(wert, list):
        for i, v in enumerate(wert):
            yield from blaetter(v, f"{pfad}/{i}")
    else:
        yield pfad, wert


def gleich(a, b) -> bool:
    return abs(a - b) < 0.005 if isinstance(a, (int, float)) and isinstance(b, (int, float)) else a == b


def vram_mib() -> int:
    aus = subprocess.run(["nvidia-smi", "--query-gpu=memory.used", "--format=csv,noheader,nounits"],
                         capture_output=True, text=True, check=True).stdout
    return int(aus.split()[0])


def entladen(modell: str) -> None:
    """Nur Ollama kann Modelle per API entladen; bei llama-server bleibt das Modell geladen (kalt = warm)."""
    httpx.post(f"{OLLAMA}/api/generate", json={"model": modell, "keep_alive": 0}, timeout=120)


def bildtokens(modell: str, seite: bytes) -> int:
    def tokens(inhalt) -> int:
        r = httpx.post(f"{MODELL_API_URL}/chat/completions", timeout=600, json={
            "model": modell, "max_tokens": 1, "reasoning_effort": "none", "messages": [{"role": "user", "content": inhalt}]})
        return r.raise_for_status().json()["usage"]["prompt_tokens"]

    url = f"data:image/png;base64,{base64.b64encode(seite).decode()}"
    return tokens([{"type": "text", "text": "x"}, {"type": "image_url", "image_url": {"url": url}}]) - tokens("x")


def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")  # type: ignore[union-attr]  (Windows-Konsole ist cp1252)
    client = TestClient(app)
    tags = httpx.get(f"{OLLAMA}/api/tags")  # nur Ollama; llama-server liefert 404
    digests = {m["name"]: m["digest"] for m in tags.json()["models"]} if tags.is_success else {}
    seiten = {"scharf": rechnungsbild(GT, 0), "unscharf": rechnungsbild(GT, 2.8), "sehr unscharf": rechnungsbild(GT, 3.6)}
    gt_werte = dict(blaetter(GT))
    for modell in MODELLE:
        print(f"\n## {modell} (Digest `{digests.get(modell, '?')}`)\n")
        entladen(modell)
        vram_leer = vram_mib()
        print(f"Bildtokens pro A4-Seite (150 dpi): {bildtokens(modell, seiten['scharf'])}\n")
        print("| Seite | Lauf | Laufzeit s | Ein/Aus-Tokens | VRAM MiB | falsch | p richtig (min/median) | p falsch (max) | Trennung |")
        print("|---|---|---|---|---|---|---|---|---|")
        for name, seite in seiten.items():
            entladen(modell)
            for lauf in ("kalt", "warm"):
                t = time.perf_counter()
                r = client.post("/auslesen", data={"pipeline": "vision", "modell": modell},
                                files={"dokument": ("r.png", seite, "image/png")})
                dauer = time.perf_counter() - t
                if r.status_code != 200:
                    print(f"| {name} | {lauf} | {dauer:.1f} | – | – | Fehler {r.status_code}: {r.text[:200]} |||")
                    continue
                body = r.json()
                ist, w = dict(blaetter(body["rechnung"])), body["wahrscheinlichkeiten"]
                richtig = sorted(w.get(p, -1) for p in gt_werte if p in ist and gleich(ist[p], gt_werte[p]))
                falsch = {p: (ist.get(p), round(w.get(p, -1), 3)) for p in gt_werte if not (p in ist and gleich(ist[p], gt_werte[p]))}
                paare = [(v[1], r_) for v in falsch.values() for r_ in richtig]
                trennung = sum(f < r_ for f, r_ in paare) / len(paare) if paare else float("nan")
                print(f"| {name} | {lauf} | {dauer:.1f} | {body['eingabetokens']}/{body['ausgabetokens']} | "
                      f"{vram_mib() - vram_leer} | {len(falsch)} | {min(richtig, default=-1):.3f}/{(richtig or [-1])[len(richtig) // 2]:.3f} | "
                      f"{max((v[1] for v in falsch.values()), default=float('nan')):.3f} | {trennung:.2f} |")
                if lauf == "warm" and falsch:
                    print(f"\nFalsch gelesen ({name}): `{json.dumps(falsch, ensure_ascii=False)}`\n")
        print("\nLadezeit Modellwechsel ≈ Laufzeit kalt − warm. Trennung = Anteil (falsch, richtig)-Paare mit p_falsch < p_richtig.")


if __name__ == "__main__":
    main()

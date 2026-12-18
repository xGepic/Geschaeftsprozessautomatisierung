"""Spike Ticket 22: Kann DeepSeek-OCR über Ollama den Bildabgleich leisten?

Aufruf (Ollama läuft, deepseek-ocr ist gezogen):
    uv run --project extraktion python spike/pruefmodell_spike.py [ergebnis.json]
Misst auf 10 Rechnungen des Kalibrierungsteils (4 digital, 3 Scan leicht, 3 Scan stark) die richtigen Werte der kritischen
Felder aus der Ground Truth und vier verfälschte Werte je Rechnung, in drei Varianten:
  A  Locate: Wert vorgeben, Rechteck zurück, den Ausschnitt abschreiben lassen (ein Aufruf je Feld und Seite, plus einer)
  B  Seiten-OCR mit Rechtecken (<|grounding|>, ein Aufruf je Seite); bestätigt, wenn ein Block den Wert enthält
  C  Seiten-OCR ohne Rechtecke („Free OCR.“, ein Aufruf je Seite)
  D  wie C, aber je Seite drei überlappende Streifen (oben, Mitte, unten), damit das Modell keinen Bereich auslässt
  E  wie D mit fünf Streifen und höchstens 800 Tokens je Streifen: Eine Wiederholungsschleife kostet nur ihren Streifen
Nur einzelne Varianten: VARIANTEN=de uv run ... (Standard: abcde).
Bestätigt nach der Vergleichsregel der SPEC: eine Schreibweise des Werts zusammenhängend an Wortgrenzen, ohne Leerraum,
ohne Unterschied in Groß- und Kleinschreibung.
"""

import base64
import io
import json
import os
import re
import sys
import time
from pathlib import Path

import httpx
import pypdfium2 as pdfium

OLLAMA = "http://localhost:11434"
MODELL = "deepseek-ocr"
DOKUMENTE = Path(__file__).parents[1] / "daten" / "testdaten" / "dokumente"
VARIANTEN = os.environ.get("VARIANTEN", "abcde")
STREIFEN = ((0.0, 0.4), (0.3, 0.7), (0.6, 1.0))
STREIFEN_E = tuple((i * 0.175, i * 0.175 + 0.3) for i in range(5))
BOX = re.compile(r"\[\[(\d+),\s*(\d+),\s*(\d+),\s*(\d+)\]\]")


def generieren(prompt: str, bild_png: bytes, laenge: int = 400) -> tuple[str, float]:
    start = time.perf_counter()
    r = httpx.post(f"{OLLAMA}/api/generate", timeout=600, json={
        "model": MODELL, "prompt": prompt, "images": [base64.b64encode(bild_png).decode()], "stream": False,
        "keep_alive": "30m", "options": {"temperature": 0, "num_predict": laenge}})
    r.raise_for_status()
    return r.json()["response"], time.perf_counter() - start


def png(bild) -> bytes:
    puffer = io.BytesIO()
    bild.save(puffer, "PNG")
    return puffer.getvalue()


def schreibweisen(feld: str, wert) -> list[str]:
    if feld in ("bruttobetrag", "nettobetrag", "steuerbetrag"):
        s = f"{wert:,.2f}"  # 1,266.88
        de = s.replace(",", "_").replace(".", ",").replace("_", ".")
        return [de, de.replace(".", ""), s, s.replace(",", "")]
    if feld == "rechnungsdatum":
        j, m, t = wert.split("-")
        return [f"{t}.{m}.{j}", f"{int(t)}.{int(m)}.{j}", wert, f"{t}.{m}.{j[2:]}"]
    return [str(wert)]


def bestaetigt(text: str, spellings: list[str]) -> bool:
    for s in spellings:
        kern = r"\s*".join(re.escape(z) for z in s if not z.isspace())
        if re.search(rf"(?<![0-9A-Za-zÄÖÜäöüß]){kern}(?![0-9A-Za-zÄÖÜäöüß])", text, re.IGNORECASE):
            return True
    return False


def felder(gt: dict) -> list[tuple[str, str, object]]:
    k = gt["rechnung"]["kopfdaten"]
    liste = [("/kopfdaten/lieferant/name", "name", k["lieferant"]["name"]), ("/kopfdaten/ust_idnr", "ust_idnr", k["ust_idnr"]),
             ("/kopfdaten/rechnungsnummer", "rechnungsnummer", k["rechnungsnummer"]),
             ("/kopfdaten/rechnungsdatum", "rechnungsdatum", k["rechnungsdatum"]),
             ("/kopfdaten/bruttobetrag", "bruttobetrag", k["bruttobetrag"]), ("/kopfdaten/iban", "iban", k["iban"]),
             ("/kopfdaten/bestellnummer", "bestellnummer", k["bestellnummer"])]
    for i, s in enumerate(k["steuern"]):
        liste += [(f"/kopfdaten/steuern/{i}/nettobetrag", "nettobetrag", s["nettobetrag"]),
                  (f"/kopfdaten/steuern/{i}/steuerbetrag", "steuerbetrag", s["steuerbetrag"])]
    return [f for f in liste if f[2] not in (None, "")]


def ziffer_aendern(text: str) -> str:
    stellen = [i for i, z in enumerate(text) if z.isdigit()]
    i = stellen[-1]
    return text[:i] + str((int(text[i]) + 1) % 10) + text[i + 1:]


def verfaelscht(gt: dict) -> list[tuple[str, str, object, str]]:
    k = gt["rechnung"]["kopfdaten"]
    liste = [("/kopfdaten/rechnungsnummer", "rechnungsnummer", ziffer_aendern(k["rechnungsnummer"]), "Ziffer geändert")]
    if k["iban"]:
        liste.append(("/kopfdaten/iban", "iban", ziffer_aendern(k["iban"]), "Ziffer geändert"))
    if (uid := k["empfaenger"].get("uid")) and uid != k["ust_idnr"]:
        liste.append(("/kopfdaten/ust_idnr", "ust_idnr", uid, "UID des Empfängers"))
    ziffern = f"{k['bruttobetrag']:.2f}"
    for i in range(len(ziffern) - 1):
        if ziffern[i].isdigit() and ziffern[i + 1].isdigit() and ziffern[i] != ziffern[i + 1]:
            liste.append(("/kopfdaten/bruttobetrag", "bruttobetrag",
                          float(ziffern[:i] + ziffern[i + 1] + ziffern[i] + ziffern[i + 2:]), "Ziffern vertauscht"))
            break
    return liste


def variante_a(seiten, feld: str, wert) -> dict:
    """Locate je Seite; das erste Rechteck wird ausgeschnitten, vergrößert und abgeschrieben."""
    sekunden, ergebnis = 0.0, {"gefunden": False, "text": "", "box": None}
    vorgabe = schreibweisen(feld, wert)[0]
    for nr, bild in enumerate(seiten):
        antwort, s = generieren(f"Locate <|ref|>{vorgabe}<|/ref|> in the image.", png(bild), 120)
        sekunden += s
        erste = antwort.strip().splitlines()[0] if antwort.strip() else ""
        if not (m := BOX.search(erste)):
            continue
        x1, y1, x2, y2 = map(int, m.groups())
        b, h = bild.size
        rand = 8
        ausschnitt = bild.crop((max(0, x1 - rand) * b / 999, max(0, y1 - rand) * h / 999,
                                min(999, x2 + rand) * b / 999, min(999, y2 + rand) * h / 999))
        ausschnitt = ausschnitt.resize((ausschnitt.width * 2, ausschnitt.height * 2))
        text, s = generieren("Free OCR.", png(ausschnitt), 200)
        sekunden += s
        ergebnis = {"gefunden": True, "text": text.strip(), "box": [nr + 1, x1, y1, x2, y2]}
        if bestaetigt(text, schreibweisen(feld, wert)):
            break
    ergebnis["sekunden"] = round(sekunden, 1)
    return ergebnis


def main() -> None:
    gts = [json.loads(p.read_text("utf-8")) for p in sorted(DOKUMENTE.glob("doc-*.json"))]
    auswahl = []
    for form, anzahl in (("digital", 4), ("scan_leicht", 3), ("scan_stark", 3)):
        auswahl += [g for g in gts if g["teil"] == "kalibrierung" and g["form"] == form
                    and g["rechnung"]["dokumenttyp"] == "Rechnung"][:anzahl]
    ergebnisse = []
    for gt in auswahl:
        pdf = pdfium.PdfDocument(DOKUMENTE / f"{gt['id']}.pdf")
        seiten = [seite.render(scale=150 / 72).to_pil().convert("RGB") for seite in pdf]
        texte = {v: [] for v in "bcde"}
        zeiten = {v: 0.0 for v in "abcde"}
        for bild in seiten:
            auftraege = [("b", "<|grounding|>Convert the document to markdown.", bild, 3000), ("c", "Free OCR.", bild, 3000)]
            b, h = bild.size
            auftraege += [("d", "Free OCR.", bild.crop((0, int(o * h), b, int(u * h))), 3000) for o, u in STREIFEN]
            auftraege += [("e", "Free OCR.", bild.crop((0, int(o * h), b, int(u * h))), 800) for o, u in STREIFEN_E]
            for v, prompt, ausschnitt, laenge in auftraege:
                if v in VARIANTEN:
                    t, s = generieren(prompt, png(ausschnitt), laenge)
                    texte[v].append(t)
                    zeiten[v] += s
        text = {v: "\n".join(t) for v, t in texte.items()}
        faelle = [(z, f, w, "richtig") for z, f, w in felder(gt)] + verfaelscht(gt)
        dok = {"id": gt["id"], "form": gt["form"], "seiten": len(seiten), "texte": text, "faelle": []}
        for zeiger, feld, wert, art in faelle:
            sw = schreibweisen(feld, wert)
            fall = {"zeiger": zeiger, "wert": wert, "art": art}
            if "a" in VARIANTEN:
                fall["a"] = variante_a(seiten, feld, wert)
                fall["a_bestaetigt"] = fall["a"]["gefunden"] and bestaetigt(fall["a"]["text"], sw)
                zeiten["a"] += fall["a"]["sekunden"]
            for v in "bcde":
                if v in VARIANTEN:
                    fall[f"{v}_bestaetigt"] = bestaetigt(text[v], sw)
            dok["faelle"].append(fall)
        dok |= {f"zeit_{v}": round(z, 1) for v, z in zeiten.items()}
        ergebnisse.append(dok)
        print(gt["id"], gt["form"], " ".join(f"{v.upper()} {dok[f'zeit_{v}']}s" for v in VARIANTEN), flush=True)
    ziel = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("pruefmodell_spike.json")
    ziel.write_text(json.dumps(ergebnisse, ensure_ascii=False, indent=1), "utf-8")
    zusammenfassen(ergebnisse)


def zusammenfassen(ergebnisse: list[dict]) -> None:
    print("\n| Variante | Form | richtige bestätigt | verfälschte nicht bestätigt | Sekunden je Rechnung |")
    print("|---|---|---|---|---|")
    varianten = [v for v in "abcde" if all(f"{v}_bestaetigt" in f for d in ergebnisse for f in d["faelle"])]
    for v in varianten:
        for form in ("digital", "scan_leicht", "scan_stark", None):
            doks = [d for d in ergebnisse if form in (None, d["form"])]
            richtig = [f for d in doks for f in d["faelle"] if f["art"] == "richtig"]
            falsch = [f for d in doks for f in d["faelle"] if f["art"] != "richtig"]
            zeit = sum(d[f"zeit_{v}"] for d in doks) / len(doks)
            print(f"| {v.upper()} | {form or 'alle'} | {sum(f[f'{v}_bestaetigt'] for f in richtig)}/{len(richtig)} | "
                  f"{sum(not f[f'{v}_bestaetigt'] for f in falsch)}/{len(falsch)} | {zeit:.0f} |")
    print("\nVerfälschte Werte nach Art (nicht bestätigt / gesamt):")
    for v in varianten:
        arten: dict[str, list[bool]] = {}
        for d in ergebnisse:
            for f in d["faelle"]:
                if f["art"] != "richtig":
                    arten.setdefault(f["art"], []).append(not f[f"{v}_bestaetigt"])
        print(v.upper(), {a: f"{sum(x)}/{len(x)}" for a, x in arten.items()})
    print("\nRichtige Werte nach Feld (bestätigt / gesamt):")
    for v in varianten:
        nach: dict[str, list[bool]] = {}
        for d in ergebnisse:
            for f in d["faelle"]:
                if f["art"] == "richtig":
                    nach.setdefault(re.sub(r"/\d+/", "/*/", f["zeiger"]), []).append(f[f"{v}_bestaetigt"])
        print(v.upper(), {k: f"{sum(x)}/{len(x)}" for k, x in nach.items()})


if __name__ == "__main__":
    if len(sys.argv) > 2 and sys.argv[1] == "--auswerten":
        zusammenfassen(json.loads(Path(sys.argv[2]).read_text("utf-8")))
    else:
        main()

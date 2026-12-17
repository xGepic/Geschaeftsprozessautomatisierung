"""Führt den Lerneffekt (Ticket 21) gegen einen laufenden Kern durch: Phase 1 als Evaluationslauf ohne Eskalation und mit
Schwellwert 1 (jedes Dokument wird Prüffall), alle Prüffälle auf die Ground Truth korrigieren, Phase 2 in denselben Lauf
nachreichen, dann Precision und Recall je Lieferant vor und nach der ersten Korrektur ausgeben.

Voraussetzung: `testdaten --lerneffekt N --ziel ../daten/lerneffekt` hat die Ordner phase1 und phase2 geschrieben."""

import argparse
import json
import time
import urllib.request
from collections.abc import Callable
from pathlib import Path

Anfrage = Callable[[str, str, dict | None], dict]


def http(kern: str) -> Anfrage:
    def anfrage(methode: str, pfad: str, inhalt: dict | None = None) -> dict:
        daten = json.dumps(inhalt).encode() if inhalt is not None else None
        request = urllib.request.Request(kern.rstrip("/") + pfad, data=daten, method=methode,
                                         headers={"Content-Type": "application/json"})
        with urllib.request.urlopen(request, timeout=60) as antwort:
            return json.loads(antwort.read() or b"{}")
    return anfrage


def abwarten(anfrage: Anfrage, lauf: str, warten: float = 5) -> dict:
    while not (stand := anfrage("GET", f"/api/laeufe/{lauf}", None))["kennzahlen"]["abgeschlossen"]:
        time.sleep(warten)
    return stand


def durchfuehren(anfrage: Anfrage, ordner: str, daten: Path, modell: str, warten: float = 5) -> dict:
    """`ordner` relativ zum Datenpfad des Kerns, `daten` derselbe Ordner lokal (für die Ground Truth)."""
    lauf = anfrage("POST", "/api/laeufe", {
        "ordner": f"{ordner}/phase1", "bezeichnung": f"Lerneffekt, {modell}", "kleinesModell": modell,
        "ohneEskalation": True, "schwellwerte": {modell: 1.0},
        "teil": "lerneffekt-1"})["id"]  # Teil hält den Lauf aus dem Pipeline-Vergleich heraus
    for dokument in abwarten(anfrage, lauf, warten)["dokumente"]:
        if dokument["ergebnis"] == "Prüffall":
            wahrheit = json.loads((daten / "phase1" / f"{dokument['dokument']}.json").read_text(encoding="utf-8"))
            anfrage("POST", f"/api/vorgaenge/{dokument['vorgangId']}/korrektur", {"rechnung": wahrheit["rechnung"]})
    anfrage("POST", f"/api/laeufe/{lauf}/dokumente", {"ordner": f"{ordner}/phase2"})
    return abwarten(anfrage, lauf, warten)


def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser(prog="lerneffekt", description=__doc__)
    parser.add_argument("--kern", required=True, help="Basis-URL des Kerns, etwa https://localhost:7xxx")
    parser.add_argument("--ordner", default="lerneffekt", help="Ordner relativ zum Datenpfad des Kerns (daten/)")
    parser.add_argument("--daten", type=Path, default=Path("../daten"))
    parser.add_argument("--modell", default="qwen3.5:4b")
    args = parser.parse_args(argv)
    stand = durchfuehren(http(args.kern), args.ordner, args.daten / args.ordner, args.modell)
    print(f"Lauf {stand['id']}")
    print(json.dumps(stand["kennzahlen"]["lerneffekt"], ensure_ascii=False, indent=2))

"""Prüft die USt-IdNr. eines Seeds im EU-Register VIES und trägt echte in vergeben.txt ein, bis keine mehr übrig ist."""

import argparse
import json
import time
import urllib.request
from collections.abc import Callable
from pathlib import Path

from testdaten import erzeugen

VIES = "https://ec.europa.eu/taxation_customs/vies/rest-api/ms/{land}/vat/{nummer}"


def abfragen(uid: str) -> str:
    """VALID, INVALID oder UNKLAR (VIES nach vier Versuchen ohne Antwort)."""
    land, nummer = ("AT", uid[2:]) if uid.startswith("ATU") else (uid[:2], uid[2:])
    for versuch in range(4):
        try:
            with urllib.request.urlopen(VIES.format(land=land, nummer=nummer), timeout=30) as antwort:
                if (ergebnis := json.load(antwort).get("userError")) in ("VALID", "INVALID"):
                    return ergebnis
        except OSError:
            pass
        time.sleep(3 * (versuch + 1))  # VIES drosselt schnelle Abfragen
    return "UNKLAR"


def pruefen(seed: int, abfrage: Callable[[str], str] = abfragen, datei: Path = erzeugen.VERGEBEN_DATEI) -> list[str]:
    """Neue Nummern ziehen den Rest der Daten mit; darum wiederholen, bis eine Runde keine echte Nummer mehr findet."""
    geprueft: dict[str, str] = {}
    echt: list[str] = []
    while True:
        g = erzeugen._grundlage(seed)
        neu = [f["ust_idnr"] for f in [*g.empfaenger.values(), *g.bekannt, *g.unbekannt] if f["ust_idnr"] not in geprueft]
        for uid in neu:
            geprueft[uid] = abfrage(uid)
        runde = [u for u in neu if geprueft[u] == "VALID"]
        if runde:
            with datei.open("a", encoding="utf-8") as f:
                f.writelines(u + "\n" for u in runde)
            erzeugen.VERGEBEN |= set(runde)
            echt += runde
        if unklar := [u for u, e in geprueft.items() if e == "UNKLAR"]:
            raise SystemExit(f"VIES hat nicht geantwortet für {', '.join(unklar)}; später noch einmal laufen lassen.")
        if not runde:
            return echt


def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser(prog="vies-pruefen", description=__doc__)
    parser.add_argument("--seed", type=int, default=42)
    args = parser.parse_args(argv)
    echt = pruefen(args.seed)
    print(f"{len(echt)} echte Nummern eingetragen: {', '.join(echt)}" if echt else "Keine echte Nummer gefunden.")

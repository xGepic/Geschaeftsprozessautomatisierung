"""Testdatengenerator: synthetische Eingangsrechnungen (DE/AT) als PDF mit Ground Truth und Stammdaten."""

import argparse
import json
from datetime import date
from pathlib import Path

from testdaten.erzeugen import Datensatz, erzeuge
from testdaten.regeln import FEHLERFAELLE, SelbstcheckFehler, selbstcheck

__all__ = ["Datensatz", "FEHLERFAELLE", "SelbstcheckFehler", "erzeuge", "main", "selbstcheck"]


def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser(prog="testdaten", description=__doc__)
    parser.add_argument("--seed", type=int, default=42)
    parser.add_argument("--anzahl", type=int, default=600)
    parser.add_argument("--kalibrierung", type=int, default=200, help="die ersten N Dokumente bilden den Kalibrierungsteil")
    parser.add_argument("--stichtag", type=date.fromisoformat, default=date(2026, 12, 15),
                        help="Bezugsdatum für Rechnungsdaten; fest, damit derselbe Seed dieselben Daten liefert")
    parser.add_argument("--ziel", type=Path, default=Path("../daten/testdaten"))
    args = parser.parse_args(argv)
    if not 0 <= args.kalibrierung <= args.anzahl:
        parser.error("--kalibrierung muss zwischen 0 und --anzahl liegen")

    from testdaten.rendern import pdfs_rendern  # Playwright und Augraphy nur laden, wenn gerendert wird
    from testdaten.scannen import pdf_scannen

    datensatz = erzeuge(args.seed, args.anzahl, args.stichtag, args.kalibrierung)
    (args.ziel / "dokumente").mkdir(parents=True, exist_ok=True)
    (args.ziel / "stammdaten.json").write_text(
        json.dumps(datensatz.stammdaten, ensure_ascii=False, indent=2), encoding="utf-8")
    pdfs_rendern(datensatz.dokumente, args.ziel / "dokumente")
    for nummer, dokument in enumerate(datensatz.dokumente):
        if dokument["form"] != "digital":
            pdf_scannen(args.ziel / "dokumente" / f"{dokument['id']}.pdf", dokument["form"].removeprefix("scan_"),
                        args.seed * 10_000 + nummer)
    for dokument in datensatz.dokumente:  # Ground Truth erst nach allen Scans: ein Abbruch hinterlässt keine halben Paare
        (args.ziel / "dokumente" / f"{dokument['id']}.json").write_text(
            json.dumps(dokument, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"{len(datensatz.dokumente)} Dokumente und Stammdaten nach {args.ziel} geschrieben, Selbstcheck bestanden.")

"""Testdatengenerator: synthetische Eingangsrechnungen (DE/AT) als PDF mit Ground Truth und Stammdaten."""

import argparse
import json
from datetime import date
from pathlib import Path

from testdaten.erzeugen import Datensatz, erzeuge, erzeuge_lerneffekt
from testdaten.regeln import FEHLERFAELLE, SelbstcheckFehler, selbstcheck

__all__ = ["Datensatz", "FEHLERFAELLE", "SelbstcheckFehler", "erzeuge", "erzeuge_lerneffekt", "main", "selbstcheck"]


def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser(prog="testdaten", description=__doc__)
    parser.add_argument("--seed", type=int, default=42)
    parser.add_argument("--anzahl", type=int, default=600)
    parser.add_argument("--kalibrierung", type=int, default=200, help="die ersten N Dokumente bilden den Kalibrierungsteil")
    parser.add_argument("--stichtag", type=date.fromisoformat, default=date(2026, 12, 15),
                        help="Bezugsdatum für Rechnungsdaten; fest, damit derselbe Seed dieselben Daten liefert")
    parser.add_argument("--ziel", type=Path, default=Path("../daten/testdaten"))
    parser.add_argument("--lerneffekt", type=int, metavar="LIEFERANTEN",
                        help="statt des Hauptdatensatzes den Lerneffekt-Datensatz (Ordner phase1, phase2) erzeugen")
    parser.add_argument("--je-phase", type=int, default=3, help="Rechnungen je Lieferant und Phase (mit --lerneffekt)")
    args = parser.parse_args(argv)
    if not 0 <= args.kalibrierung <= args.anzahl:
        parser.error("--kalibrierung muss zwischen 0 und --anzahl liegen")

    from testdaten.rendern import pdfs_rendern  # Playwright und Augraphy nur laden, wenn gerendert wird
    from testdaten.scannen import pdf_scannen

    if args.lerneffekt:
        datensatz, erste = erzeuge_lerneffekt(args.seed, args.stichtag, args.lerneffekt, args.je_phase)
        args.ziel.mkdir(parents=True, exist_ok=True)
        (args.ziel / "stammdaten.json").write_text(
            json.dumps(datensatz.stammdaten, ensure_ascii=False, indent=2), encoding="utf-8")
        for ordner, dokumente in (("phase1", datensatz.dokumente[:erste]), ("phase2", datensatz.dokumente[erste:])):
            (args.ziel / ordner).mkdir(exist_ok=True)
            pdfs_rendern(dokumente, args.ziel / ordner)
            for dokument in dokumente:
                (args.ziel / ordner / f"{dokument['id']}.json").write_text(
                    json.dumps(dokument, ensure_ascii=False, indent=2), encoding="utf-8")
        print(f"Lerneffekt: {erste} + {len(datensatz.dokumente) - erste} Dokumente nach {args.ziel} geschrieben.")
        return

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

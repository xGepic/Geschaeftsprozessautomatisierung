import copy
from collections import Counter
import json
from datetime import date
from pathlib import Path

import jsonschema
import numpy as np
import pypdfium2
import pytest
from PIL import Image, ImageChops, ImageDraw

from testdaten.scannen import scannen
from testdaten import FEHLERFAELLE, Datensatz, SelbstcheckFehler, erzeuge, main, selbstcheck

SCHEMA = json.loads((Path(__file__).parents[2] / "schema" / "rechnung.schema.json").read_text(encoding="utf-8"))
STICHTAG = date(2026, 12, 15)


@pytest.fixture(scope="module")
def datensatz():
    return erzeuge(seed=42, anzahl=200, stichtag=STICHTAG)


def iban_gueltig(iban: str) -> bool:
    """Prüfziffer nach ISO 13616 (mod 97), unabhängig vom Generator nachgerechnet."""
    umgestellt = iban[4:] + iban[:4]
    return int("".join(str(int(z, 36)) for z in umgestellt)) % 97 == 1


def schluessel(dokument: dict) -> tuple[str, str]:
    kopf = dokument["rechnung"]["kopfdaten"]
    return kopf["lieferant"]["name"], kopf["rechnungsnummer"]


def quersumme(zahl: int) -> int:
    return zahl // 10 + zahl % 10


def ust_idnr_gueltig(uid: str) -> bool:
    """Prüfziffer DE (ISO 7064 MOD 11,10) bzw. AT (BMF-Verfahren), unabhängig vom Generator nachgerechnet."""
    if uid.startswith("DE") and len(uid) == 11 and uid[2:].isdigit():
        produkt = 10
        for z in uid[2:10]:
            summe = (int(z) + produkt) % 10 or 10
            produkt = 2 * summe % 11
        return (11 - produkt) % 10 == int(uid[10])
    if uid.startswith("ATU") and len(uid) == 11 and uid[3:].isdigit():
        z = [int(c) for c in uid[3:]]
        s = z[0] + quersumme(2 * z[1]) + z[2] + quersumme(2 * z[3]) + z[4] + quersumme(2 * z[5]) + z[6]
        return (96 - s) % 10 == z[7]
    return False


def test_pruefziffer_der_ust_idnr_ist_richtig():
    assert ust_idnr_gueltig("ATU13585627") and not ust_idnr_gueltig("ATU13585628")


def test_ust_idnrn_von_lieferanten_und_empfaengern_haben_gueltige_pruefziffern(datensatz):
    uids = {l["ustIdnr"] for l in datensatz.stammdaten["lieferanten"]}
    uids |= {d["rechnung"]["kopfdaten"]["empfaenger"]["uid"] for d in datensatz.dokumente}

    assert {u for u in uids if not ust_idnr_gueltig(u)} == set()


def test_mahnungen_mahnen_nur_rechnungen(datensatz):
    typ = {schluessel(d): d["rechnung"]["dokumenttyp"] for d in datensatz.dokumente
           if d["erwartet"]["ergebnis"] == "Dunkelverarbeitung"}
    for d in datensatz.dokumente:
        if d["rechnung"]["dokumenttyp"] == "Mahnung" and d["erwartet"]["gemahnte_rechnung_gebucht"]:
            assert typ[schluessel(d)] == "Rechnung", d["id"]


def test_gleicher_seed_liefert_dieselbe_ground_truth_und_dieselben_stammdaten(datensatz):
    nochmal = erzeuge(seed=42, anzahl=200, stichtag=STICHTAG)
    anderer = erzeuge(seed=43, anzahl=200, stichtag=STICHTAG)

    assert nochmal.stammdaten == datensatz.stammdaten
    assert nochmal.dokumente == datensatz.dokumente
    assert anderer.dokumente != datensatz.dokumente


def test_stammdaten_haben_40_lieferanten_und_200_bestellungen_im_format_des_erp_mocks(datensatz):
    lieferanten, bestellungen = datensatz.stammdaten["lieferanten"], datensatz.stammdaten["bestellungen"]

    assert len(lieferanten) == 40 and len(bestellungen) == 200
    assert set(lieferanten[0]) == {"id", "name", "ustIdnr", "iban"}
    assert set(bestellungen[0]) == {"nummer", "lieferantId", "betrag"}
    ids = {l["id"] for l in lieferanten}
    assert len(ids) == 40 and {b["lieferantId"] for b in bestellungen} <= ids
    assert all(iban_gueltig(l["iban"]) for l in lieferanten)
    assert {l["ustIdnr"][:2] for l in lieferanten} == {"DE", "AT"}


def test_alle_dokumenttypen_und_fehlerfaelle_kommen_vor(datensatz):
    typen = {d["rechnung"]["dokumenttyp"] for d in datensatz.dokumente}
    fehler = {d["fehlerfall"] for d in datensatz.dokumente} - {None}

    assert typen == {"Rechnung", "Gutschrift", "Mahnung", "Sonstiges"}
    assert fehler == set(FEHLERFAELLE) == {
        "summe", "lieferant_unbekannt", "iban_abweichend", "pflichtangabe_fehlt",
        "bestellabweichung", "dublette", "bestellnummer_fehlt",
    }
    assert 0.12 < sum(d["fehlerfall"] is not None for d in datensatz.dokumente) / 200 < 0.28


def test_ground_truth_folgt_dem_rechnungsschema(datensatz):
    for dokument in datensatz.dokumente:
        jsonschema.validate(dokument["rechnung"], SCHEMA, format_checker=jsonschema.FormatChecker())


def test_erwartetes_ergebnis_passt_zu_dokumenttyp_und_fehlerfall(datensatz):
    for d in datensatz.dokumente:
        typ, erwartet = d["rechnung"]["dokumenttyp"], d["erwartet"]
        if typ in ("Mahnung", "Sonstiges") or d["fehlerfall"]:
            assert erwartet["ergebnis"] == "Prüffall", d["id"]
        else:
            assert erwartet == {"ergebnis": "Dunkelverarbeitung", "verstoesse": []}, d["id"]
    iban = next(d for d in datensatz.dokumente if d["fehlerfall"] == "iban_abweichend")
    assert iban["erwartet"]["verstoesse"] == ["iban_abweichend"]
    assert iban["erwartet"]["betrugsverdacht"] is True
    dublette = next(d for d in datensatz.dokumente if d["fehlerfall"] == "dublette")
    original = next(d for d in datensatz.dokumente if d["id"] == dublette["erwartet"]["dublette_von"])
    for feld in ("lieferant", "rechnungsnummer"):
        assert dublette["rechnung"]["kopfdaten"][feld] == original["rechnung"]["kopfdaten"][feld]


def test_selbstcheck_erkennt_falsche_summe_ohne_absicht(datensatz):
    kaputt = copy.deepcopy(datensatz)
    sauber = next(d for d in kaputt.dokumente if d["fehlerfall"] is None and d["rechnung"]["dokumenttyp"] == "Rechnung")
    sauber["rechnung"]["kopfdaten"]["bruttobetrag"] += 1

    with pytest.raises(SelbstcheckFehler, match=sauber["id"]):
        selbstcheck(kaputt)


def test_selbstcheck_erkennt_erwartung_die_nicht_zum_fehlerfall_passt(datensatz):
    kaputt = copy.deepcopy(datensatz)
    iban = next(d for d in kaputt.dokumente if d["fehlerfall"] == "iban_abweichend")
    lieferant = next(l for l in kaputt.stammdaten["lieferanten"] if l["name"] == iban["rechnung"]["kopfdaten"]["lieferant"]["name"])
    iban["rechnung"]["kopfdaten"]["iban"] = lieferant["iban"]  # Fehler nicht mehr eingebaut

    with pytest.raises(SelbstcheckFehler, match=iban["id"]):
        selbstcheck(kaputt)


def test_kommandozeile_rendert_digitale_pdfs_mit_den_werten_der_ground_truth_und_scans_ohne_textschicht(tmp_path):
    main(["--seed", "7", "--anzahl", "8", "--kalibrierung", "0", "--stichtag", "2026-12-15", "--ziel", str(tmp_path)])

    stammdaten = json.loads((tmp_path / "stammdaten.json").read_text(encoding="utf-8"))
    assert len(stammdaten["lieferanten"]) == 40
    gts = sorted((tmp_path / "dokumente").glob("*.json"))
    assert len(gts) == 8
    for gt_datei in gts:
        gt = json.loads(gt_datei.read_text(encoding="utf-8"))
        text = "".join(seite.get_textpage().get_text_range() for seite in pypdfium2.PdfDocument(gt_datei.with_suffix(".pdf")))
        if gt["form"] != "digital":
            assert text.strip() == "", gt["id"]  # Scan: nur Bild, keine Textschicht
            continue
        kopf = gt["rechnung"]["kopfdaten"]
        assert kopf["lieferant"]["name"] in text, gt["id"]
        if kopf["rechnungsnummer"]:
            assert kopf["rechnungsnummer"] in text, gt["id"]
        if kopf["bruttobetrag"] is not None:
            assert f"{kopf['bruttobetrag']:,.2f}".replace(",", "X").replace(".", ",").replace("X", ".") in text, gt["id"]


@pytest.fixture(scope="module")
def festgelegter_datensatz():
    return erzeuge(seed=42, anzahl=600, stichtag=STICHTAG, kalibrierung=200).dokumente


def test_datensatz_hat_kalibrierungs_und_testteil_mit_festen_anteilen(festgelegter_datensatz):
    dokumente = festgelegter_datensatz

    assert [d["teil"] for d in dokumente] == ["kalibrierung"] * 200 + ["test"] * 400
    for teil, faktor in (("kalibrierung", 1), ("test", 2)):
        auswahl = [d for d in dokumente if d["teil"] == teil]
        typen = Counter(d["rechnung"]["dokumenttyp"] for d in auswahl)
        formen = Counter(d["form"] for d in auswahl)
        assert typen == {"Rechnung": 160 * faktor, "Gutschrift": 16 * faktor, "Mahnung": 14 * faktor, "Sonstiges": 10 * faktor}
        assert formen == {"digital": 120 * faktor, "scan_leicht": 40 * faktor, "scan_stark": 40 * faktor}
    assert 0.15 < sum(d["fehlerfall"] is not None for d in dokumente) / 600 < 0.25


def test_verweise_bleiben_innerhalb_eines_teils(festgelegter_datensatz):
    dokumente = festgelegter_datensatz
    teil = {d["id"]: d["teil"] for d in dokumente}
    gebuchte = [d for d in dokumente if d["erwartet"]["ergebnis"] == "Dunkelverarbeitung"]

    for d in dokumente:
        if "dublette_von" in d["erwartet"]:
            assert teil[d["erwartet"]["dublette_von"]] == d["teil"], d["id"]
        if d["erwartet"].get("gemahnte_rechnung_gebucht"):
            assert any(schluessel(g) == schluessel(d) and g["teil"] == d["teil"] for g in gebuchte), d["id"]


@pytest.fixture(scope="module")
def seite():
    bild = Image.new("L", (1654, 2339), 255)  # A4 bei 200 dpi
    zeichnen = ImageDraw.Draw(bild)
    for zeile in range(40):
        zeichnen.text((150, 150 + zeile * 50), f"Position {zeile}: Kopierpapier A4 500 Blatt 12,50 EUR", fill=0)
    return bild


def abweichung(a: Image.Image, b: Image.Image) -> float:
    return float(np.asarray(ImageChops.difference(a, b)).mean())


def test_scan_ist_reproduzierbar_und_staerker_verfremdet_je_stufe(seite):
    leicht, stark = scannen(seite, "leicht", 1), scannen(seite, "stark", 1)

    assert scannen(seite, "stark", 1).tobytes() == stark.tobytes()
    assert scannen(seite, "stark", 2).tobytes() != stark.tobytes()
    assert leicht.size == stark.size == seite.size and leicht.mode == stark.mode == "L"
    assert 0 < abweichung(seite, leicht) < abweichung(seite, stark)


def test_lerneffekt_kommandozeile_schreibt_zwei_phasen_derselben_schwierigen_lieferanten(tmp_path):
    main(["--seed", "42", "--stichtag", "2026-12-15", "--ziel", str(tmp_path), "--lerneffekt", "2", "--je-phase", "2"])

    assert json.loads((tmp_path / "stammdaten.json").read_text(encoding="utf-8")) == erzeuge(42, 0, STICHTAG).stammdaten
    phasen = [[json.loads(p.read_text(encoding="utf-8")) for p in sorted((tmp_path / f"phase{n}").glob("*.json"))]
              for n in (1, 2)]
    assert [len(p) for p in phasen] == [4, 4]
    lieferanten = [{gt["rechnung"]["kopfdaten"]["lieferant"]["name"] for gt in p} for p in phasen]
    assert len(lieferanten[0]) == 2 and lieferanten[0] == lieferanten[1]
    alle = phasen[0] + phasen[1]
    assert len({gt["id"] for gt in alle}) == 8 and {gt["vorlage"] for gt in alle} == {"schwierig"}
    assert {gt["erwartet"]["ergebnis"] for gt in alle} == {"Dunkelverarbeitung"}
    selbstcheck(Datensatz(json.loads((tmp_path / "stammdaten.json").read_text(encoding="utf-8")), alle))
    for gt in alle:
        jsonschema.validate(gt["rechnung"], SCHEMA)
        text = "".join(s.get_textpage().get_text_range() for s in pypdfium2.PdfDocument(tmp_path / f"phase{1 + (gt in phasen[1])}" / f"{gt['id']}.pdf"))
        kopf = gt["rechnung"]["kopfdaten"]
        assert kopf["rechnungsnummer"] in text and kopf["bestellnummer"] in text, gt["id"]

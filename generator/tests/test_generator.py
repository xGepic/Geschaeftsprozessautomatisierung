import copy
import json
from datetime import date
from pathlib import Path

import jsonschema
import pypdfium2
import pytest

from testdaten import FEHLERFAELLE, SelbstcheckFehler, erzeuge, main, selbstcheck

SCHEMA = json.loads((Path(__file__).parents[2] / "schema" / "rechnung.schema.json").read_text(encoding="utf-8"))
STICHTAG = date(2026, 12, 15)


@pytest.fixture(scope="module")
def datensatz():
    return erzeuge(seed=42, anzahl=200, stichtag=STICHTAG)


def iban_gueltig(iban: str) -> bool:
    """Prüfziffer nach ISO 13616 (mod 97), unabhängig vom Generator nachgerechnet."""
    umgestellt = iban[4:] + iban[:4]
    return int("".join(str(int(z, 36)) for z in umgestellt)) % 97 == 1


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
    typ = {d["id"]: d["rechnung"]["dokumenttyp"] for d in datensatz.dokumente}
    nummer = {d["rechnung"]["kopfdaten"]["rechnungsnummer"]: d["id"] for d in datensatz.dokumente
              if d["rechnung"]["dokumenttyp"] in ("Rechnung", "Gutschrift") and d["fehlerfall"] != "dublette"}
    for d in datensatz.dokumente:
        if d["rechnung"]["dokumenttyp"] == "Mahnung" and d["erwartet"]["gemahnte_rechnung_gebucht"]:
            assert typ[nummer[d["rechnung"]["kopfdaten"]["rechnungsnummer"]]] == "Rechnung", d["id"]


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


def test_kommandozeile_rendert_pdfs_mit_den_werten_der_ground_truth(tmp_path):
    main(["--seed", "7", "--anzahl", "8", "--stichtag", "2026-12-15", "--ziel", str(tmp_path)])

    stammdaten = json.loads((tmp_path / "stammdaten.json").read_text(encoding="utf-8"))
    assert len(stammdaten["lieferanten"]) == 40
    gts = sorted((tmp_path / "dokumente").glob("*.json"))
    assert len(gts) == 8
    for gt_datei in gts:
        gt = json.loads(gt_datei.read_text(encoding="utf-8"))
        text = "".join(seite.get_textpage().get_text_range() for seite in pypdfium2.PdfDocument(gt_datei.with_suffix(".pdf")))
        kopf = gt["rechnung"]["kopfdaten"]
        assert kopf["lieferant"]["name"] in text, gt["id"]
        if kopf["rechnungsnummer"]:
            assert kopf["rechnungsnummer"] in text, gt["id"]
        if kopf["bruttobetrag"] is not None:
            assert f"{kopf['bruttobetrag']:,.2f}".replace(",", "X").replace(".", ",").replace("X", ".") in text, gt["id"]

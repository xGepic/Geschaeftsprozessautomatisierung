"""Erzeugt Stammdaten und Dokumente mit Ground Truth, deterministisch aus einem Seed."""

import copy
import random
from dataclasses import dataclass
from datetime import date, timedelta
from decimal import Decimal

from faker import Faker

from testdaten.regeln import BUCHBAR, FEHLERFAELLE, buchungsschluessel, d, runden, selbstcheck, verstoesse

TYPEN = {"Rechnung": 80, "Gutschrift": 8, "Mahnung": 7, "Sonstiges": 5}
FORMEN = {"digital": 60, "scan_leicht": 20, "scan_stark": 20}
FEHLERQUOTE = 0.23  # nur auf Rechnung/Gutschrift (88 %), ergibt ca. 20 % aller Dokumente
STEUERSAETZE = {"DE": [19, 19, 19, 7], "AT": [20, 20, 20, 10, 13]}
ARTIKEL = [  # Beschreibung, Einheit, Preisspanne netto
    ("Kopierpapier A4, 500 Blatt", "Pkg", (3, 8)), ("Toner schwarz", "Stk", (40, 120)),
    ("Bürostuhl ergonomisch", "Stk", (180, 650)), ("Schreibtischleuchte LED", "Stk", (25, 90)),
    ("Wartung Klimaanlage", "Std", (65, 110)), ("Softwarelizenz Jahresabo", "Stk", (90, 900)),
    ("Reinigungsmittel 10 l", "Kan", (12, 35)), ("Montagearbeiten", "Std", (45, 85)),
    ("Kabelkanal 2 m", "Stk", (4, 15)), ("Schutzhandschuhe", "Paar", (2, 9)),
    ("Beratungsleistung", "Std", (90, 160)), ("Transportpalette", "Stk", (8, 25)),
    ("Druckerpapier A3", "Pkg", (9, 20)), ("Ersatzteilset Hydraulik", "Satz", (120, 480)),
    ("Kaffeebohnen 1 kg", "kg", (14, 28)), ("Netzwerkswitch 24 Port", "Stk", (150, 420)),
]
NUMMERN = ["RE-{jahr}-{n:04d}", "{n:06d}", "AR{jahr2}/{n}", "R{jahr}{n:05d}"]


@dataclass
class Datensatz:
    stammdaten: dict
    dokumente: list[dict]


@dataclass
class _Grundlage:
    zufall: random.Random
    fakers: dict[str, Faker]
    empfaenger: dict[str, dict]
    bekannt: list[dict]
    unbekannt: list[dict]
    bestellungen: list[dict]
    stammdaten: dict


def _geld(wert: Decimal) -> float:
    return float(runden(wert))


def _einzeilig(adresse: str) -> str:
    return ", ".join(adresse.splitlines())


def _firma(faker: Faker, vergeben: set[str], land: str) -> dict:
    while (name := faker.company()) in vergeben:
        pass
    vergeben.add(name)
    ust = faker.vat_id() if land == "DE" else _at_uid(faker)
    return {"name": name, "anschrift": _einzeilig(faker.address()), "ust_idnr": ust, "iban": faker.iban(), "land": land}


def _at_uid(faker: Faker) -> str:
    """Faker de_AT liefert keine gültige Prüfziffer; Verfahren des BMF."""
    z = [faker.random_digit() for _ in range(7)]
    s = sum(z[0::2]) + sum(2 * x // 10 + 2 * x % 10 for x in z[1::2])
    return "ATU" + "".join(map(str, z)) + str((96 - s) % 10)


def _positionen(zufall: random.Random, land: str) -> list[dict]:
    positionen = []
    for artikel, einheit, (von, bis) in zufall.sample(ARTIKEL, zufall.randint(1, 5)):
        menge = zufall.randint(1, 20)
        preis = Decimal(zufall.randint(von * 100, bis * 100)) / 100
        positionen.append({
            "beschreibung": artikel, "menge": float(menge), "einheit": einheit,
            "einzelpreis_netto": float(preis), "steuersatz": float(zufall.choice(STEUERSAETZE[land])),
            "betrag_netto": _geld(menge * preis),
        })
    return positionen


def _steuern(positionen: list[dict]) -> list[dict]:
    netto: dict[float, Decimal] = {}
    for p in positionen:
        netto[p["steuersatz"]] = netto.get(p["steuersatz"], Decimal(0)) + d(p["betrag_netto"])
    return [{"steuersatz": satz, "nettobetrag": _geld(n), "steuerbetrag": _geld(runden(n * d(satz) / 100))}
            for satz, n in sorted(netto.items(), reverse=True)]


def _verteilung(anzahl: int, anteile: dict[str, int], zufall: random.Random) -> list[str]:
    """Genau die Anteile (größte Reste), in zufälliger Reihenfolge."""
    gesamt = sum(anteile.values())
    mengen = {k: anzahl * v // gesamt for k, v in anteile.items()}
    for k in sorted(anteile, key=lambda k: anzahl * anteile[k] % gesamt, reverse=True)[:anzahl - sum(mengen.values())]:
        mengen[k] += 1
    liste = [k for k, m in mengen.items() for _ in range(m)]
    zufall.shuffle(liste)
    return liste


def _grundlage(seed: int) -> _Grundlage:
    """Zufallsquelle, Firmen und Stammdaten; derselbe Seed liefert dieselben Stammdaten wie im Hauptdatensatz."""
    zufall = random.Random(seed)
    fakers = {"DE": Faker("de_DE"), "AT": Faker("de_AT")}
    for faker in fakers.values():
        faker.seed_instance(seed)
    vergeben: set[str] = set()

    empfaenger = {land: _firma(f, vergeben, land) for land, f in fakers.items()}
    lieferanten = []
    for i in range(50):  # 40 in den Stammdaten, 10 dem Zielsystem unbekannt
        land = "DE" if i % 5 < 3 else "AT"
        firma = _firma(fakers[land], vergeben, land)
        firma |= {"id": f"L{i + 1:03d}", "vorlage": f"{land.lower()}-{i % 4 + 1}", "format": NUMMERN[i % 4], "zaehler": 0}
        lieferanten.append(firma)
    bekannt, unbekannt = lieferanten[:40], lieferanten[40:]

    bestellungen = []
    for i in range(200):
        lieferant = zufall.choice(bekannt)
        positionen = _positionen(zufall, lieferant["land"])
        betrag = sum((d(p["betrag_netto"]) for p in positionen), Decimal(0))
        bestellungen.append({"nummer": f"45{i + 1:06d}", "lieferant": lieferant, "positionen": positionen, "betrag": betrag})
    stammdaten = {
        "lieferanten": [{"id": l["id"], "name": l["name"], "ustIdnr": l["ust_idnr"], "iban": l["iban"]} for l in bekannt],
        "bestellungen": [{"nummer": b["nummer"], "lieferantId": b["lieferant"]["id"], "betrag": _geld(b["betrag"])}
                         for b in bestellungen],
    }
    return _Grundlage(zufall, fakers, empfaenger, bekannt, unbekannt, bestellungen, stammdaten)


def erzeuge(seed: int, anzahl: int, stichtag: date, kalibrierung: int = 0) -> Datensatz:
    """Stammdaten (40 Lieferanten, 200 Bestellungen) und `anzahl` Dokumente; besteht den Selbstcheck.

    Die ersten `kalibrierung` Dokumente bilden den Kalibrierungsteil, der Rest den Testteil. Jeder Teil hat die Anteile
    aus TYPEN und FORMEN und verweist nur auf eigene Dokumente: Er läuft gegen einen frischen ERP-Mock, in ID-Reihenfolge.
    """
    if not 0 <= kalibrierung <= anzahl:
        raise ValueError(f"Kalibrierungsteil ({kalibrierung}) muss zwischen 0 und der Anzahl ({anzahl}) liegen")
    g = _grundlage(seed)
    zufall, fakers, empfaenger, bekannt, unbekannt, bestellungen, stammdaten = (
        g.zufall, g.fakers, g.empfaenger, g.bekannt, g.unbekannt, g.bestellungen, g.stammdaten)
    plan = []
    for teil, n in (("kalibrierung", kalibrierung), ("test", anzahl - kalibrierung)):
        plan += [(teil, typ, form) for typ, form in zip(_verteilung(n, TYPEN, zufall), _verteilung(n, FORMEN, zufall))]

    dokumente: list[dict] = []
    gebucht: dict[tuple[str, str], dict] = {}
    for i, (teil, typ, form) in enumerate(plan):
        if i == kalibrierung:
            gebucht = {}
        fehler = None
        originale = [k for k in sorted(gebucht) if gebucht[k]["rechnung"]["dokumenttyp"] == typ]  # Dublette behält den Typ
        if typ in BUCHBAR and zufall.random() < FEHLERQUOTE:
            fehler = zufall.choice([f for f in FEHLERFAELLE if originale or f != "dublette"])
        if fehler == "pflichtangabe_fehlt":  # erst oberhalb der Kleinbetragsgrenze ist die USt-IdNr. Pflicht
            bestellung = zufall.choice([b for b in bestellungen if b["betrag"] > 500])
        else:
            bestellung = zufall.choice(bestellungen)

        dokument = {"id": f"doc-{i + 1:04d}", "seed": seed, "stichtag": stichtag.isoformat(), "teil": teil, "form": form,
                    "fehlerfall": fehler}
        if fehler == "dublette":
            original = gebucht[zufall.choice(originale)]
            dokument |= {k: original[k] for k in ("land", "vorlage")}
            dokument["rechnung"] = copy.deepcopy(original["rechnung"])
            extra = {"dublette_von": original["id"]}
        elif typ == "Mahnung":
            dokument |= _mahnung(zufall, gebucht, bekannt, empfaenger, stichtag)
            extra = {"gemahnte_rechnung_gebucht": dokument.pop("gemahnt") is not None}
        elif typ == "Sonstiges":
            dokument |= _lieferschein(zufall, bestellung, empfaenger, stichtag)
            extra = {}
        else:
            lieferant = zufall.choice(unbekannt) if fehler == "lieferant_unbekannt" else bestellung["lieferant"]
            dokument |= _rechnung(zufall, typ, fehler, lieferant, bestellung, empfaenger, fakers, stichtag)
            extra = {}

        verstoesse_ = verstoesse(dokument["rechnung"], dokument["land"], stammdaten, set(gebucht))
        pruefen = typ not in BUCHBAR or bool(verstoesse_)
        dokument["erwartet"] = {"ergebnis": "Prüffall" if pruefen else "Dunkelverarbeitung", "verstoesse": verstoesse_}
        if "iban_abweichend" in verstoesse_:
            dokument["erwartet"]["betrugsverdacht"] = True
        dokument["erwartet"] |= extra
        dokumente.append(dokument)
        if not pruefen:
            gebucht[buchungsschluessel(dokument, stammdaten)] = dokument  # type: ignore[index]

    datensatz = Datensatz(stammdaten, dokumente)
    selbstcheck(datensatz)
    return datensatz


def erzeuge_lerneffekt(seed: int, stichtag: date, lieferanten: int = 4, je_phase: int = 3) -> tuple[Datensatz, int]:
    """Lerneffekt-Datensatz (Ticket 21): fehlerfreie digitale Rechnungen von `lieferanten` Lieferanten mit absichtlich
    schwierigem Layout, je Lieferant `je_phase` in Phase 1 und danach `je_phase` in Phase 2. Stammdaten wie in
    `erzeuge` mit demselben Seed. Liefert den Datensatz und die Anzahl der Phase-1-Dokumente (die ersten)."""
    g = _grundlage(seed)
    zufall, fakers, empfaenger, bestellungen, stammdaten = g.zufall, g.fakers, g.empfaenger, g.bestellungen, g.stammdaten
    zufall.seed(f"lerneffekt-{seed}")  # eigener Strom: unabhängig davon, wie viele Zufallszahlen die Grundlage zieht
    je_lieferant: dict[str, list[dict]] = {}
    for b in bestellungen:
        je_lieferant.setdefault(b["lieferant"]["id"], []).append(b)
    gewaehlt = [je_lieferant[i] for i in sorted(je_lieferant)[:lieferanten]]
    dokumente: list[dict] = []
    gebucht: set[tuple[str, str]] = set()
    for phase in (1, 2):
        for _ in range(je_phase):
            for eigene in gewaehlt:
                bestellung = zufall.choice(eigene)
                dokument = {"id": f"lern-{len(dokumente) + 1:04d}", "seed": seed, "stichtag": stichtag.isoformat(),
                            "teil": f"lerneffekt-{phase}", "form": "digital", "fehlerfall": None}
                dokument |= _rechnung(zufall, "Rechnung", None, bestellung["lieferant"], bestellung, empfaenger, fakers,
                                      stichtag)
                dokument["vorlage"] = "schwierig"
                dokument["stoerer"] = {"kundennummer": f"KD{zufall.randint(10000, 99999)}",
                                       "auftragsnummer": f"AB{zufall.randint(100000, 999999)}",
                                       "lieferschein": f"LS-{zufall.randint(1000, 9999)}",
                                       "zeichen": zufall.choice(["MK", "TS", "AB", "JH"]) + "/" + zufall.choice(["vt", "bh", "ek"])}
                dokument["erwartet"] = {"ergebnis": "Dunkelverarbeitung",
                                        "verstoesse": verstoesse(dokument["rechnung"], dokument["land"], stammdaten, gebucht)}
                gebucht.add(buchungsschluessel(dokument, stammdaten))  # type: ignore[arg-type]
                dokumente.append(dokument)
    datensatz = Datensatz(stammdaten, dokumente)
    selbstcheck(datensatz)
    return datensatz, lieferanten * je_phase


def _kopf(lieferant: dict, empfaenger: dict) -> dict:
    e = empfaenger[lieferant["land"]]
    return {
        "lieferant": {"name": lieferant["name"], "anschrift": lieferant["anschrift"]},
        "ust_idnr": lieferant["ust_idnr"], "steuernummer": None,
        "empfaenger": {"name": e["name"], "anschrift": e["anschrift"], "uid": e["ust_idnr"]},
    }


def _rechnung(zufall, typ, fehler, lieferant, bestellung, empfaenger, fakers, stichtag) -> dict:
    datum = stichtag - timedelta(days=zufall.randint(1, 60))
    if zufall.random() < 0.2:
        von, bis = datum.replace(day=1) - timedelta(days=1), datum.replace(day=1) - timedelta(days=1)
        von = von.replace(day=1)
    else:
        von = bis = datum - timedelta(days=zufall.randint(0, 10))
    positionen = copy.deepcopy(bestellung["positionen"]) if fehler != "lieferant_unbekannt" else _positionen(zufall, lieferant["land"])
    if fehler == "bestellabweichung":  # Mehrkosten über der Toleranz von 2 % bzw. 5 €
        aufschlag = max(Decimal(6), runden(bestellung["betrag"] * Decimal("0.03")))
        positionen.append({"beschreibung": "Fracht und Verpackung", "menge": 1.0, "einheit": "psch",
                           "einzelpreis_netto": _geld(aufschlag), "steuersatz": positionen[0]["steuersatz"],
                           "betrag_netto": _geld(aufschlag)})
    steuern = _steuern(positionen)
    brutto = sum((d(s["nettobetrag"]) + d(s["steuerbetrag"]) for s in steuern), Decimal(0))
    if fehler == "summe":
        brutto += zufall.choice([Decimal(1), Decimal(10), Decimal(100), Decimal("-10")])

    lieferant["zaehler"] += 1
    nummer = lieferant["format"].format(jahr=datum.year, jahr2=datum.year % 100, n=lieferant["zaehler"] + 100)
    kopf = _kopf(lieferant, empfaenger) | {
        "rechnungsnummer": ("GS-" if typ == "Gutschrift" else "") + nummer,
        "rechnungsdatum": datum.isoformat(),
        "leistungszeitraum": {"von": von.isoformat(), "bis": bis.isoformat()},
        "bestellnummer": None if fehler == "bestellnummer_fehlt" else
        (f"45{zufall.randint(900000, 999999)}" if fehler == "lieferant_unbekannt" else bestellung["nummer"]),
        "waehrung": "EUR", "steuern": steuern, "bruttobetrag": _geld(brutto),
        "iban": fakers[lieferant["land"]].iban() if fehler == "iban_abweichend" else lieferant["iban"],
        "faelligkeitsdatum": (datum + timedelta(days=zufall.choice([14, 30]))).isoformat(),
    }
    if fehler == "pflichtangabe_fehlt":
        kopf["ust_idnr"] = None
    return {"land": lieferant["land"], "vorlage": lieferant["vorlage"],
            "rechnung": {"dokumenttyp": typ, "kopfdaten": kopf, "positionen": positionen}}


def _mahnung(zufall, gebucht, bekannt, empfaenger, stichtag) -> dict:
    rechnungen = [k for k in sorted(gebucht) if gebucht[k]["rechnung"]["dokumenttyp"] == "Rechnung"]
    gemahnt = gebucht[zufall.choice(rechnungen)] if rechnungen and zufall.random() < 0.5 else None
    if gemahnt:
        g = gemahnt["rechnung"]["kopfdaten"]
        lieferant = next(l for l in bekannt if l["name"] == g["lieferant"]["name"])
        nummer, datum, betrag = g["rechnungsnummer"], g["rechnungsdatum"], g["bruttobetrag"]
    else:  # gemahnte Rechnung ist nie eingegangen
        lieferant = zufall.choice(bekannt)
        datum = (stichtag - timedelta(days=zufall.randint(40, 90))).isoformat()
        nummer, betrag = f"RE-{zufall.randint(1000, 9999)}", float(zufall.randint(5000, 300000)) / 100
    kopf = _kopf(lieferant, empfaenger) | {
        "rechnungsnummer": nummer, "rechnungsdatum": datum, "leistungszeitraum": {"von": None, "bis": None},
        "bestellnummer": None, "waehrung": "EUR", "steuern": [], "bruttobetrag": betrag, "iban": lieferant["iban"],
        "faelligkeitsdatum": (stichtag + timedelta(days=10)).isoformat(),
    }
    return {"land": lieferant["land"], "vorlage": lieferant["vorlage"], "gemahnt": gemahnt,
            "rechnung": {"dokumenttyp": "Mahnung", "kopfdaten": kopf, "positionen": []}}


def _lieferschein(zufall, bestellung, empfaenger, stichtag) -> dict:
    lieferant = bestellung["lieferant"]
    kopf = _kopf(lieferant, empfaenger) | {
        "rechnungsnummer": None, "rechnungsdatum": None, "leistungszeitraum": {"von": None, "bis": None},
        "bestellnummer": bestellung["nummer"], "waehrung": None, "steuern": [], "bruttobetrag": None,
        "iban": lieferant["iban"], "faelligkeitsdatum": None,
    }
    positionen = [{"beschreibung": p["beschreibung"], "menge": p["menge"], "einheit": p["einheit"],
                   "einzelpreis_netto": None, "steuersatz": None, "betrag_netto": None} for p in bestellung["positionen"]]
    return {"land": lieferant["land"], "vorlage": lieferant["vorlage"],
            "lieferdatum": (stichtag - timedelta(days=zufall.randint(1, 30))).isoformat(),
            "rechnung": {"dokumenttyp": "Sonstiges", "kopfdaten": kopf, "positionen": positionen}}

"""Referenz der Prüfregeln, mit der der Generator erwartete Verstöße ableitet und sich selbst prüft.

Die Regeln selbst gehören in den .NET-Kern (ADR 0001). Diese Fassung dient nur dazu, die Ground Truth
konsistent zu halten; Abweichungen zwischen beiden zeigen sich im Evaluationslauf.
Bewusste Abweichung: Der Kern vergleicht Lieferantenname, USt-IdNr., IBAN und Bestellnummer ohne Leerraum und
Groß-/Kleinschreibung, diese Referenz exakt. Für die erzeugten Dokumente ist das gleichwertig.
"""

from decimal import ROUND_HALF_UP, Decimal

TOLERANZ = Decimal("0.02")
KLEINBETRAG = {"DE": Decimal(250), "AT": Decimal(400)}
UID_PFLICHT_AT_UEBER = Decimal(10000)

# Eingebauter Fehlerfall → Verstöße, die er (und nur er) auslösen muss
FEHLERFAELLE: dict[str, list[str]] = {
    "summe": ["summe"],
    "lieferant_unbekannt": ["lieferant_unbekannt"],
    "iban_abweichend": ["iban_abweichend"],
    "pflichtangabe_fehlt": ["pflichtangaben"],
    "bestellabweichung": ["bestellabweichung"],
    "dublette": ["dublette"],
    "bestellnummer_fehlt": ["bestellnummer_fehlt"],
}
BUCHBAR = ("Rechnung", "Gutschrift")


class SelbstcheckFehler(AssertionError):
    pass


def d(wert) -> Decimal:
    return Decimal(str(wert))


def runden(wert: Decimal) -> Decimal:
    return wert.quantize(Decimal("0.01"), ROUND_HALF_UP)


def summen_konsistent(rechnung: dict) -> bool:
    """Positionen ergeben den Nettobetrag, Steuer = Netto × Satz, Netto plus Steuer ergibt Brutto (je ±0,02)."""
    k = rechnung["kopfdaten"]
    netto = {}
    for p in rechnung["positionen"]:
        netto[p["steuersatz"]] = netto.get(p["steuersatz"], Decimal(0)) + d(p["betrag_netto"])
    if {s["steuersatz"]: d(s["nettobetrag"]) for s in k["steuern"]}.keys() != netto.keys():
        return False
    for s in k["steuern"]:
        if abs(d(s["nettobetrag"]) - netto[s["steuersatz"]]) > TOLERANZ:
            return False
        if abs(d(s["steuerbetrag"]) - runden(d(s["nettobetrag"]) * d(s["steuersatz"]) / 100)) > TOLERANZ:
            return False
    summe = sum((d(s["nettobetrag"]) + d(s["steuerbetrag"]) for s in k["steuern"]), Decimal(0))
    return abs(summe - d(k["bruttobetrag"])) <= TOLERANZ


def _pflichtangaben_vollstaendig(rechnung: dict, land: str) -> bool:
    k = rechnung["kopfdaten"]
    brutto = d(k["bruttobetrag"])
    pflicht = [k["lieferant"]["name"], k["lieferant"]["anschrift"], k["rechnungsdatum"], rechnung["positionen"], k["steuern"]]
    if brutto > KLEINBETRAG[land]:
        pflicht += [k["ust_idnr"] if land == "AT" else k["ust_idnr"] or k["steuernummer"], k["empfaenger"]["name"], k["empfaenger"]["anschrift"],
                    k["rechnungsnummer"], k["leistungszeitraum"]["von"]]
    if land == "AT" and brutto > UID_PFLICHT_AT_UEBER:
        pflicht.append(k["empfaenger"]["uid"])
    return all(pflicht)


def verstoesse(rechnung: dict, land: str, stammdaten: dict, gebucht: set[tuple[str, str]]) -> list[str]:
    """Erwartete Regelverstöße einer Rechnung oder Gutschrift; Mahnung und Sonstiges haben keine.
    Der Kern meldet für sie die Prüfgründe mahnung bzw. kein_rechnungsdokument; das sind keine Regelverstöße."""
    if rechnung["dokumenttyp"] not in BUCHBAR:
        return []
    k = rechnung["kopfdaten"]
    ergebnis = []
    if not summen_konsistent(rechnung):
        ergebnis.append("summe")
    if not _pflichtangaben_vollstaendig(rechnung, land):
        ergebnis.append("pflichtangaben")
    lieferant = next((l for l in stammdaten["lieferanten"] if l["name"] == k["lieferant"]["name"]), None)
    if lieferant is None:
        # Ohne bekannten Lieferanten lassen sich USt-IdNr., IBAN und Bestellung nicht abgleichen.
        return ergebnis + ["lieferant_unbekannt"]
    if k["ust_idnr"] and k["ust_idnr"] != lieferant["ustIdnr"]:
        ergebnis.append("ust_idnr_abweichend")
    if k["iban"] and k["iban"] != lieferant["iban"]:
        ergebnis.append("iban_abweichend")
    if not k["bestellnummer"]:
        ergebnis.append("bestellnummer_fehlt")
    else:
        bestellung = next((b for b in stammdaten["bestellungen"] if b["nummer"] == k["bestellnummer"]), None)
        netto = sum((d(s["nettobetrag"]) for s in k["steuern"]), Decimal(0))
        if (bestellung is None or bestellung["lieferantId"] != lieferant["id"]
                or abs(netto - d(bestellung["betrag"])) > min(d(bestellung["betrag"]) * Decimal("0.02"), Decimal(5))):
            ergebnis.append("bestellabweichung")
    if (lieferant["id"], k["rechnungsnummer"]) in gebucht:
        ergebnis.append("dublette")
    return ergebnis


def buchungsschluessel(dokument: dict, stammdaten: dict) -> tuple[str, str] | None:
    k = dokument["rechnung"]["kopfdaten"]
    lieferant = next((l for l in stammdaten["lieferanten"] if l["name"] == k["lieferant"]["name"]), None)
    return (lieferant["id"], k["rechnungsnummer"]) if lieferant else None


def selbstcheck(datensatz) -> None:
    """Prüft jedes Dokument: Summen konsistent (außer bei absichtlichem Summenfehler) und erwartete Verstöße
    genau die des eingebauten Fehlerfalls. Wirft SelbstcheckFehler mit der Dokument-ID."""
    gebucht: set[tuple[str, str]] = set()
    for dok in datensatz.dokumente:
        rechnung, fehler = dok["rechnung"], dok["fehlerfall"]
        buchbar = rechnung["dokumenttyp"] in BUCHBAR
        if buchbar and summen_konsistent(rechnung) == (fehler == "summe"):
            raise SelbstcheckFehler(f"{dok['id']}: Summen passen nicht zum Fehlerfall {fehler!r}")
        ist = verstoesse(rechnung, dok["land"], datensatz.stammdaten, gebucht)
        soll = FEHLERFAELLE[fehler] if fehler else []
        if ist != soll or dok["erwartet"]["verstoesse"] != ist:
            raise SelbstcheckFehler(f"{dok['id']}: Verstöße {ist}, erwartet {soll} (Fehlerfall {fehler!r})")
        if dok["erwartet"]["ergebnis"] == "Dunkelverarbeitung":
            gebucht.add(buchungsschluessel(dok, datensatz.stammdaten))  # type: ignore[arg-type]

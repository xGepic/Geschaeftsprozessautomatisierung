"""ZUGFeRD-Realitätscheck: lädt 25 gültige Hybrid-PDFs aus ZUGFeRD/corpus und zieht die Ground Truth aus dem CII-XML.

Die Auswahl und die Prüfung auf echte Firmendaten stehen in docs/zugferd-realitaetscheck.md.
"""

import argparse
import json
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET
from pathlib import Path

import pypdfium2

COMMIT = "031269e9c4f15dc1ce79da7e4b3f7dd5d294f059"  # ZUGFeRD/corpus, Stand 16.12.2026
QUELLE = f"https://raw.githubusercontent.com/ZUGFeRD/corpus/{COMMIT}/"
FX = "XML-Rechnung/FX/EN16931_"
EXTENDED = "ZUGFeRDv2/correct/symtrax/Beispiele/EXTENDED/zugferd_2p1_EXTENDED_"
AUSWAHL = [
    *(FX + name + ".pdf" for name in (
        "1_Teilrechnung", "2_Teilrechnung", "AbweichenderZahlungsempf", "Betriebskostenabrechnung", "Einfach",
        "ElektronischeAdresse", "Gutschrift", "Haftpflichtversicherung_Versicherungssteuer",
        "Innergemeinschaftliche_Lieferungen", "Kraftfahrversicherung_Bruttopreise", "Miete", "OEPNV", "Physiotherapeut",
        "Rabatte", "RechnungsUebertragung", "Rechnungskorrektur", "Reisekostenabrechnung", "SEPA_Prenotification",
        "Sachversicherung_berechneter_Steuersatz")),
    *(EXTENDED + name + ".pdf" for name in (
        "Fremdwaehrung", "InnergemeinschLieferungMehrereBestellungen", "Kostenrechnung", "Warenrechnung")),
    "ZUGFeRDv2/correct/symtrax/Beispiele/BASIC/zugferd_2p1_BASIC_Taxifahrt.pdf",
    "ZUGFeRDv2/correct/Mustangproject/MustangGnuaccountingBeispielRE-20201121_508.pdf",
]

NS = {"rsm": "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100",
      "ram": "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100",
      "udt": "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100"}
# shortcut: alle übrigen Typcodes gelten als Rechnung, stimmt für AUSWAHL; bei Mahnung/Sonstiges in der Auswahl erweitern
GUTSCHRIFT = {"381", "389"}
EINHEITEN = {"H87": "Stk", "C62": "Stk", "HUR": "Std", "KGM": "kg", "LTR": "l", "MTR": "m", "MTK": "m²", "DAY": "Tag",
             "KMT": "km", "MON": "Monat", "LS": "psch", "KWH": "kWh"}
# shortcut: unbekannte UN/ECE-Codes bleiben stehen, bei neuen Dateien in AUSWAHL die Einheiten der Ground Truth prüfen


def _text(element: ET.Element | None, pfad: str) -> str | None:
    gefunden = element.find(pfad, NS) if element is not None else None
    return " ".join(gefunden.text.split()) if gefunden is not None and gefunden.text else None


def _zahl(element: ET.Element | None, pfad: str) -> float | None:
    text = _text(element, pfad)
    return float(text) if text is not None else None


def _datum(element: ET.Element | None, pfad: str) -> str | None:
    text = _text(element, pfad + "/udt:DateTimeString")  # Format 102: JJJJMMTT
    return f"{text[:4]}-{text[4:6]}-{text[6:8]}" if text else None


def _partei(partei: ET.Element | None) -> dict:
    adresse = partei.find("ram:PostalTradeAddress", NS) if partei is not None else None
    ort = " ".join(filter(None, (_text(adresse, "ram:PostcodeCode"), _text(adresse, "ram:CityName"))))
    zeilen = [_text(adresse, f"ram:Line{n}") for n in ("One", "Two", "Three")] + [ort]
    return {"name": _text(partei, "ram:Name"), "anschrift": ", ".join(filter(None, zeilen)) or None,
            "uid": _text(partei, "ram:SpecifiedTaxRegistration/ram:ID[@schemeID='VA']"),
            "steuernummer": _text(partei, "ram:SpecifiedTaxRegistration/ram:ID[@schemeID='FC']")}


def _position(posten: ET.Element) -> dict:
    preis = posten.find("ram:SpecifiedLineTradeAgreement/ram:NetPriceProductTradePrice", NS)
    einzelpreis, basis = _zahl(preis, "ram:ChargeAmount"), _zahl(preis, "ram:BasisQuantity")
    menge = posten.find("ram:SpecifiedLineTradeDelivery/ram:BilledQuantity", NS)
    einheit = menge.get("unitCode") if menge is not None else None
    return {
        "beschreibung": _text(posten, "ram:SpecifiedTradeProduct/ram:Name"),
        "menge": float(menge.text) if menge is not None and menge.text else None,
        "einheit": EINHEITEN.get(einheit, einheit) if einheit else None,
        "einzelpreis_netto": round(einzelpreis / basis, 4) if einzelpreis is not None and basis else einzelpreis,
        "steuersatz": _zahl(posten, "ram:SpecifiedLineTradeSettlement/ram:ApplicableTradeTax/ram:RateApplicablePercent"),
        "betrag_netto": _zahl(posten, "ram:SpecifiedLineTradeSettlement/"
                                      "ram:SpecifiedTradeSettlementLineMonetarySummation/ram:LineTotalAmount"),
    }


def cii_auf_rechnung(xml: bytes) -> dict:
    """Bildet eine E-Rechnung in CII (ZUGFeRD 2.x / Factur-X) auf das Rechnungsschema ab."""
    wurzel = ET.fromstring(xml)
    if wurzel.tag != f"{{{NS['rsm']}}}CrossIndustryInvoice":
        raise ValueError(f"kein CII-XML: {wurzel.tag}")
    handel = wurzel.find("rsm:SupplyChainTradeTransaction", NS)
    vereinbarung = handel.find("ram:ApplicableHeaderTradeAgreement", NS) if handel is not None else None
    abrechnung = handel.find("ram:ApplicableHeaderTradeSettlement", NS) if handel is not None else None
    lieferant = _partei(vereinbarung.find("ram:SellerTradeParty", NS) if vereinbarung is not None else None)
    empfaenger = _partei(vereinbarung.find("ram:BuyerTradeParty", NS) if vereinbarung is not None else None)

    von = _datum(abrechnung, "ram:BillingSpecifiedPeriod/ram:StartDateTime")
    bis = _datum(abrechnung, "ram:BillingSpecifiedPeriod/ram:EndDateTime")
    if von is None and bis is None:  # Leistungsdatum statt Zeitraum
        von = bis = _datum(handel, "ram:ApplicableHeaderTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime")
    iban = _text(abrechnung, "ram:SpecifiedTradeSettlementPaymentMeans/ram:PayeePartyCreditorFinancialAccount/ram:IBANID")
    steuern = [{"steuersatz": _zahl(s, "ram:RateApplicablePercent") or 0.0,
                "nettobetrag": _zahl(s, "ram:BasisAmount"), "steuerbetrag": _zahl(s, "ram:CalculatedAmount")}
               for s in (abrechnung.findall("ram:ApplicableTradeTax", NS) if abrechnung is not None else [])]
    typ = _text(wurzel, "rsm:ExchangedDocument/ram:TypeCode")

    return {
        "dokumenttyp": "Gutschrift" if typ in GUTSCHRIFT else "Rechnung",
        "kopfdaten": {
            "lieferant": {"name": lieferant["name"], "anschrift": lieferant["anschrift"]},
            "ust_idnr": lieferant["uid"], "steuernummer": lieferant["steuernummer"],
            "empfaenger": {"name": empfaenger["name"], "anschrift": empfaenger["anschrift"], "uid": empfaenger["uid"]},
            "rechnungsnummer": _text(wurzel, "rsm:ExchangedDocument/ram:ID"),
            "rechnungsdatum": _datum(wurzel, "rsm:ExchangedDocument/ram:IssueDateTime"),
            "leistungszeitraum": {"von": von, "bis": bis},
            "bestellnummer": _text(vereinbarung, "ram:BuyerOrderReferencedDocument/ram:IssuerAssignedID"),
            "waehrung": _text(abrechnung, "ram:InvoiceCurrencyCode"),
            "steuern": steuern,
            "bruttobetrag": _zahl(abrechnung, "ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:GrandTotalAmount"),
            "iban": iban.replace(" ", "") if iban else None,
            "faelligkeitsdatum": _datum(abrechnung, "ram:SpecifiedTradePaymentTerms/ram:DueDateDateTime"),
        },
        "positionen": [_position(p) for p in (handel.findall("ram:IncludedSupplyChainTradeLineItem", NS)
                                               if handel is not None else [])],
    }


def eingebettetes_xml(pdf: bytes) -> tuple[str, bytes]:
    """Name und Inhalt der eingebetteten Rechnungs-XML eines Hybrid-PDFs."""
    dokument = pypdfium2.PdfDocument(pdf)
    try:
        for i in range(dokument.count_attachments()):
            anhang = dokument.get_attachment(i)
            if anhang.get_name().lower() in ("factur-x.xml", "zugferd-invoice.xml", "xrechnung.xml"):
                return anhang.get_name(), bytes(anhang.get_data())
    finally:
        dokument.close()
    raise ValueError("kein eingebettetes Rechnungs-XML")


def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser(prog="zugferd-laden", description=__doc__)
    parser.add_argument("--ziel", type=Path, default=Path("../daten/zugferd"))
    args = parser.parse_args(argv)

    args.ziel.mkdir(parents=True, exist_ok=True)
    for nummer, pfad in enumerate(AUSWAHL, start=1):
        kennung = f"zf-{nummer:02d}"
        url = QUELLE + urllib.parse.quote(pfad)
        with urllib.request.urlopen(url, timeout=60) as antwort:
            pdf = antwort.read()
        name, xml = eingebettetes_xml(pdf)
        wurzel = ET.fromstring(xml)
        ground_truth = {
            "id": kennung, "quelle": {"repo": "ZUGFeRD/corpus", "commit": COMMIT, "pfad": pfad, "xml": name},
            "profil": _text(wurzel, "rsm:ExchangedDocumentContext/ram:GuidelineSpecifiedDocumentContextParameter/ram:ID"),
            "rechnung": cii_auf_rechnung(xml),
        }
        (args.ziel / f"{kennung}.pdf").write_bytes(pdf)
        (args.ziel / f"{kennung}.json").write_text(json.dumps(ground_truth, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"{len(AUSWAHL)} ZUGFeRD-PDFs mit Ground Truth nach {args.ziel} geschrieben.")

using System.Globalization;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using System.Xml.XPath;

namespace Eingangsrechnungen.Kern.ERechnung;

/// <summary>Schlankes XPath-Mapping von CII und UBL auf schema/rechnung.schema.json (SPEC: eigenes Mapping statt archivierter Bibliothek).</summary>
/// <remarks>CII wie generator/src/testdaten/zugferd.py, damit Fast-Path und Ground Truth des Realitätschecks gleich lesen.</remarks>
internal static class Abbildung
{
    public const string CiiNs = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    public const string UblRechnungNs = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    public const string UblGutschriftNs = "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2";
    public const string EbInterfaceBasis = "http://www.ebinterface.at/schema/";
    // Präfix im XPath je Version; die Felder des Mappings sind in 6.0 und 6.1 gleich.
    private static readonly Dictionary<string, string> EbInterfacePraefix = new()
    {
        [EbInterfaceBasis + "6p0/"] = "eb60", [EbInterfaceBasis + "6p1/"] = "eb61",
    };
    public static IEnumerable<string> EbInterfaceVersionen => EbInterfacePraefix.Keys;

    private static readonly XmlNamespaceManager Ns = Namensraeume();

    private static XmlNamespaceManager Namensraeume()
    {
        var ns = new XmlNamespaceManager(new NameTable());
        ns.AddNamespace("rsm", CiiNs);
        ns.AddNamespace("ram", "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100");
        ns.AddNamespace("udt", "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100");
        ns.AddNamespace("inv", UblRechnungNs);
        ns.AddNamespace("cn", UblGutschriftNs);
        ns.AddNamespace("cac", "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2");
        ns.AddNamespace("cbc", "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2");
        foreach (var (uri, praefix) in EbInterfacePraefix) ns.AddNamespace(praefix, uri);
        return ns;
    }

    // UNTDID 1001: 381 Gutschrift (Rechnungskorrektur), 389 Gutschrift im Gutschriftsverfahren. Alles andere gilt als Rechnung.
    private static readonly string[] Gutschrift = ["381", "389"];

    // shortcut: wie im Generator nur die häufigen UN/ECE-Einheiten; unbekannte Codes bleiben stehen, bei Bedarf ergänzen.
    private static readonly Dictionary<string, string> Einheiten = new()
    {
        ["H87"] = "Stk", ["C62"] = "Stk", ["HUR"] = "Std", ["KGM"] = "kg", ["LTR"] = "l", ["MTR"] = "m", ["MTK"] = "m²",
        ["DAY"] = "Tag", ["KMT"] = "km", ["MON"] = "Monat", ["LS"] = "psch", ["KWH"] = "kWh",
    };

    /// <summary>Eine Rechnung ohne Werte, für ein nicht lesbares XML: Der Sachbearbeiter trägt alles aus dem Original ein.</summary>
    public static JsonObject Leer() => Cii(new XElement("leer"));

    public static string? CiiProfil(XElement wurzel) =>
        Text(wurzel, "rsm:ExchangedDocumentContext/ram:GuidelineSpecifiedDocumentContextParameter/ram:ID");

    public static string? UblProfil(XElement wurzel) => Text(wurzel, "cbc:CustomizationID");

    public static JsonObject Cii(XElement wurzel)
    {
        var handel = Element(wurzel, "rsm:SupplyChainTradeTransaction");
        var vereinbarung = Element(handel, "ram:ApplicableHeaderTradeAgreement");
        var abrechnung = Element(handel, "ram:ApplicableHeaderTradeSettlement");
        var lieferant = Element(vereinbarung, "ram:SellerTradeParty");
        var empfaenger = Element(vereinbarung, "ram:BuyerTradeParty");
        var von = CiiDatum(abrechnung, "ram:BillingSpecifiedPeriod/ram:StartDateTime");
        var bis = CiiDatum(abrechnung, "ram:BillingSpecifiedPeriod/ram:EndDateTime");
        if (von is null && bis is null)  // Leistungsdatum statt Zeitraum
            von = bis = CiiDatum(handel, "ram:ApplicableHeaderTradeDelivery/ram:ActualDeliverySupplyChainEvent/ram:OccurrenceDateTime");

        return Rechnung(
            dokumenttyp: Text(wurzel, "rsm:ExchangedDocument/ram:TypeCode"),
            lieferant: CiiPartei(lieferant),
            ustIdnr: Kennung(Text(lieferant, "ram:SpecifiedTaxRegistration/ram:ID[@schemeID='VA']")),
            steuernummer: Text(lieferant, "ram:SpecifiedTaxRegistration/ram:ID[@schemeID='FC']"),
            empfaenger: CiiPartei(empfaenger),
            empfaengerUid: Kennung(Text(empfaenger, "ram:SpecifiedTaxRegistration/ram:ID[@schemeID='VA']")),
            rechnungsnummer: Text(wurzel, "rsm:ExchangedDocument/ram:ID"),
            rechnungsdatum: CiiDatum(wurzel, "rsm:ExchangedDocument/ram:IssueDateTime"),
            von: von, bis: bis,
            bestellnummer: Text(vereinbarung, "ram:BuyerOrderReferencedDocument/ram:IssuerAssignedID"),
            waehrung: Text(abrechnung, "ram:InvoiceCurrencyCode"),
            steuern: Alle(abrechnung, "ram:ApplicableTradeTax").Select(s =>
                Steuerzeile(Zahl(s, "ram:RateApplicablePercent"), Zahl(s, "ram:BasisAmount"), Zahl(s, "ram:CalculatedAmount"))),
            brutto: Zahl(abrechnung, "ram:SpecifiedTradeSettlementHeaderMonetarySummation/ram:GrandTotalAmount"),
            iban: Kennung(Text(abrechnung, "ram:SpecifiedTradeSettlementPaymentMeans/ram:PayeePartyCreditorFinancialAccount/ram:IBANID")),
            faellig: CiiDatum(abrechnung, "ram:SpecifiedTradePaymentTerms/ram:DueDateDateTime"),
            positionen: Alle(handel, "ram:IncludedSupplyChainTradeLineItem").Select(p =>
            {
                var preis = Element(p, "ram:SpecifiedLineTradeAgreement/ram:NetPriceProductTradePrice");
                var menge = Element(p, "ram:SpecifiedLineTradeDelivery/ram:BilledQuantity");
                return Position(
                    Text(p, "ram:SpecifiedTradeProduct/ram:Name"), Zahl(menge), menge?.Attribute("unitCode")?.Value,
                    Zahl(preis, "ram:ChargeAmount"), Zahl(preis, "ram:BasisQuantity"),
                    Zahl(p, "ram:SpecifiedLineTradeSettlement/ram:ApplicableTradeTax/ram:RateApplicablePercent"),
                    Zahl(p, "ram:SpecifiedLineTradeSettlement/ram:SpecifiedTradeSettlementLineMonetarySummation/ram:LineTotalAmount"));
            }));
    }

    public static JsonObject Ubl(XElement wurzel)
    {
        var gutschrift = wurzel.Name.NamespaceName == UblGutschriftNs;
        var lieferant = Element(wurzel, "cac:AccountingSupplierParty/cac:Party");
        var empfaenger = Element(wurzel, "cac:AccountingCustomerParty/cac:Party");
        var von = Text(wurzel, "cac:InvoicePeriod/cbc:StartDate");
        var bis = Text(wurzel, "cac:InvoicePeriod/cbc:EndDate");
        if (von is null && bis is null)
            von = bis = Text(wurzel, "cac:Delivery/cbc:ActualDeliveryDate");
        // Ein zweites TaxTotal ohne Aufschlüsselung trägt nur die Steuer in Buchungswährung.
        var steuern = Element(wurzel, "cac:TaxTotal[cac:TaxSubtotal]");

        return Rechnung(
            dokumenttyp: gutschrift ? "381" : Text(wurzel, "cbc:InvoiceTypeCode"),
            lieferant: UblPartei(lieferant),
            ustIdnr: Kennung(Text(lieferant, "cac:PartyTaxScheme[cac:TaxScheme/cbc:ID='VAT']/cbc:CompanyID")),
            steuernummer: Text(lieferant, "cac:PartyTaxScheme[cac:TaxScheme/cbc:ID!='VAT']/cbc:CompanyID"),
            empfaenger: UblPartei(empfaenger),
            empfaengerUid: Kennung(Text(empfaenger, "cac:PartyTaxScheme[cac:TaxScheme/cbc:ID='VAT']/cbc:CompanyID")),
            rechnungsnummer: Text(wurzel, "cbc:ID"),
            rechnungsdatum: Text(wurzel, "cbc:IssueDate"),
            von: von, bis: bis,
            bestellnummer: Text(wurzel, "cac:OrderReference/cbc:ID"),
            waehrung: Text(wurzel, "cbc:DocumentCurrencyCode"),
            steuern: Alle(steuern, "cac:TaxSubtotal").Select(s =>
                Steuerzeile(Zahl(s, "cac:TaxCategory/cbc:Percent"), Zahl(s, "cbc:TaxableAmount"), Zahl(s, "cbc:TaxAmount"))),
            brutto: Zahl(wurzel, "cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount"),
            iban: Kennung(Text(wurzel, "cac:PaymentMeans/cac:PayeeFinancialAccount/cbc:ID")),
            faellig: Text(wurzel, "cbc:DueDate") ?? Text(wurzel, "cac:PaymentMeans/cbc:PaymentDueDate"),
            positionen: Alle(wurzel, gutschrift ? "cac:CreditNoteLine" : "cac:InvoiceLine").Select(p =>
            {
                var menge = Element(p, gutschrift ? "cbc:CreditedQuantity" : "cbc:InvoicedQuantity");
                return Position(
                    Text(p, "cac:Item/cbc:Name"), Zahl(menge), menge?.Attribute("unitCode")?.Value,
                    Zahl(p, "cac:Price/cbc:PriceAmount"), Zahl(p, "cac:Price/cbc:BaseQuantity"),
                    Zahl(p, "cac:Item/cac:ClassifiedTaxCategory/cbc:Percent"), Zahl(p, "cbc:LineExtensionAmount"));
            }));
    }

    // ebInterface-Dokumenttypen, die eine Gutschrift sind; alle übrigen (Invoice, FinalSettlement …) gelten als Rechnung.
    private static readonly string[] EbInterfaceGutschrift = ["CreditMemo", "SelfBilling", "SubsequentCredit"];

    public static JsonObject EbInterface(XElement wurzel)
    {
        var e = EbInterfacePraefix[wurzel.Name.NamespaceName];
        string P(string pfad) => pfad.Replace("eb:", e + ":");
        var lieferant = Element(wurzel, P("eb:Biller"));
        var empfaenger = Element(wurzel, P("eb:InvoiceRecipient"));
        var lieferung = Element(wurzel, P("eb:Delivery"));
        var von = Text(lieferung, P("eb:Date")) ?? Text(lieferung, P("eb:Period/eb:FromDate"));
        var bis = Text(lieferung, P("eb:Date")) ?? Text(lieferung, P("eb:Period/eb:ToDate"));

        return Rechnung(
            // UNTDID-Code wie bei CII und UBL, damit Rechnung() eine Regel für alle Formate hat.
            dokumenttyp: EbInterfaceGutschrift.Contains(wurzel.Attribute("DocumentType")?.Value) ? "381" : "380",
            lieferant: EbInterfacePartei(lieferant, P),
            ustIdnr: EbInterfaceUid(Text(lieferant, P("eb:VATIdentificationNumber"))),
            steuernummer: null,  // ebInterface führt nur die UID
            empfaenger: EbInterfacePartei(empfaenger, P),
            empfaengerUid: EbInterfaceUid(Text(empfaenger, P("eb:VATIdentificationNumber"))),
            rechnungsnummer: Text(wurzel, P("eb:InvoiceNumber")),
            rechnungsdatum: Text(wurzel, P("eb:InvoiceDate")),
            von: von, bis: bis,
            bestellnummer: Text(empfaenger, P("eb:OrderReference/eb:OrderID")),
            waehrung: wurzel.Attribute("InvoiceCurrency")?.Value,
            // Ohne TaxAmount ist die Steuer 0 (befreit oder nicht steuerbar).
            steuern: Alle(wurzel, P("eb:Tax/eb:TaxItem")).Select(s =>
                Steuerzeile(Zahl(s, P("eb:TaxPercent")), Zahl(s, P("eb:TaxableAmount")), Zahl(s, P("eb:TaxAmount")) ?? 0)),
            brutto: Zahl(wurzel, P("eb:TotalGrossAmount")),
            iban: Kennung(Text(wurzel, P("eb:PaymentMethod/eb:UniversalBankTransaction/eb:BeneficiaryAccount/eb:IBAN"))),
            faellig: Text(wurzel, P("eb:PaymentConditions/eb:DueDate")),
            positionen: Alle(wurzel, P("eb:Details/eb:ItemList/eb:ListLineItem")).Select(p =>
            {
                var menge = Element(p, P("eb:Quantity"));
                var preis = Element(p, P("eb:UnitPrice"));
                return Position(
                    Text(p, P("eb:Description")), Zahl(menge), menge?.Attribute("Unit")?.Value,
                    Zahl(preis), decimal.TryParse(preis?.Attribute("BaseQuantity")?.Value, CultureInfo.InvariantCulture, out var basis) ? basis : null,
                    Zahl(p, P("eb:TaxItem/eb:TaxPercent")), Zahl(p, P("eb:LineItemAmount")));
            }));
    }

    private static (string? Name, string? Anschrift) EbInterfacePartei(XElement? partei, Func<string, string> p)
    {
        var adresse = Element(partei, p("eb:Address"));
        return (Text(adresse, p("eb:Name")), Anschrift([Text(adresse, p("eb:Street"))], Text(adresse, p("eb:ZIP")), Text(adresse, p("eb:Town"))));
    }

    private static (string? Name, string? Anschrift) CiiPartei(XElement? partei)
    {
        var adresse = Element(partei, "ram:PostalTradeAddress");
        return (Text(partei, "ram:Name"), Anschrift(
            [Text(adresse, "ram:LineOne"), Text(adresse, "ram:LineTwo"), Text(adresse, "ram:LineThree")],
            Text(adresse, "ram:PostcodeCode"), Text(adresse, "ram:CityName")));
    }

    private static (string? Name, string? Anschrift) UblPartei(XElement? partei)
    {
        var adresse = Element(partei, "cac:PostalAddress");
        return (Text(partei, "cac:PartyLegalEntity/cbc:RegistrationName") ?? Text(partei, "cac:PartyName/cbc:Name"), Anschrift(
            [Text(adresse, "cbc:StreetName"), Text(adresse, "cbc:AdditionalStreetName"), Text(adresse, "cac:AddressLine/cbc:Line")],
            Text(adresse, "cbc:PostalZone"), Text(adresse, "cbc:CityName")));
    }

    private static string? Anschrift(string?[] zeilen, string? plz, string? ort)
    {
        var teile = zeilen.Append(string.Join(" ", new[] { plz, ort }.OfType<string>())).Where(t => !string.IsNullOrEmpty(t));
        return string.Join(", ", teile) is { Length: > 0 } anschrift ? anschrift : null;
    }

    private static JsonObject Rechnung(
        string? dokumenttyp, (string? Name, string? Anschrift) lieferant, string? ustIdnr, string? steuernummer,
        (string? Name, string? Anschrift) empfaenger, string? empfaengerUid, string? rechnungsnummer, string? rechnungsdatum,
        string? von, string? bis, string? bestellnummer, string? waehrung, IEnumerable<JsonObject> steuern, decimal? brutto,
        string? iban, string? faellig, IEnumerable<JsonObject> positionen) => new()
    {
        ["dokumenttyp"] = Gutschrift.Contains(dokumenttyp) ? "Gutschrift" : "Rechnung",
        ["kopfdaten"] = new JsonObject
        {
            ["lieferant"] = new JsonObject { ["name"] = lieferant.Name, ["anschrift"] = lieferant.Anschrift },
            ["ust_idnr"] = ustIdnr,
            ["steuernummer"] = steuernummer,
            ["empfaenger"] = new JsonObject { ["name"] = empfaenger.Name, ["anschrift"] = empfaenger.Anschrift, ["uid"] = empfaengerUid },
            ["rechnungsnummer"] = rechnungsnummer,
            ["rechnungsdatum"] = rechnungsdatum,
            ["leistungszeitraum"] = new JsonObject { ["von"] = von, ["bis"] = bis },
            ["bestellnummer"] = bestellnummer,
            ["waehrung"] = waehrung,
            ["steuern"] = new JsonArray([.. steuern]),
            ["bruttobetrag"] = brutto,
            ["iban"] = iban,
            ["faelligkeitsdatum"] = faellig,
        },
        ["positionen"] = new JsonArray([.. positionen]),
    };

    // Ein fehlender Steuersatz ist in CII und UBL 0 % (Kategorie Z, E, AE …), wie im Generator.
    private static JsonObject Steuerzeile(decimal? satz, decimal? netto, decimal? steuer) =>
        new() { ["steuersatz"] = satz ?? 0, ["nettobetrag"] = netto, ["steuerbetrag"] = steuer };

    private static JsonObject Position(string? beschreibung, decimal? menge, string? einheit, decimal? preis, decimal? basismenge,
        decimal? satz, decimal? netto) => new()
    {
        ["beschreibung"] = beschreibung,
        ["menge"] = menge,
        ["einheit"] = einheit is null ? null : Einheiten.GetValueOrDefault(einheit, einheit),
        // Der Preis gilt für die Basismenge (z. B. je 100 Stück); das Schema kennt nur den Preis je Einheit.
        ["einzelpreis_netto"] = preis is { } p && basismenge is { } b and not 0 ? Math.Round(p / b, 4) : preis,
        ["steuersatz"] = satz,
        ["betrag_netto"] = netto,
    };

    private static XElement? Element(XNode? knoten, string pfad) => knoten?.XPathSelectElement(pfad, Ns);

    private static IEnumerable<XElement> Alle(XNode? knoten, string pfad) => knoten?.XPathSelectElements(pfad, Ns) ?? [];

    private static string? Text(XNode? knoten, string pfad) => Wert(Element(knoten, pfad));

    private static string? Wert(XElement? element) =>
        element is null ? null : string.Join(" ", element.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) is { Length: > 0 } t ? t : null;

    private static decimal? Zahl(XNode? knoten, string pfad) => Zahl(Element(knoten, pfad));

    private static decimal? Zahl(XElement? element) =>
        decimal.TryParse(Wert(element), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var zahl)
            ? zahl : null;

    /// <summary>CII-Datum im Format 102 (JJJJMMTT) als JJJJ-MM-TT.</summary>
    private static string? CiiDatum(XNode? knoten, string pfad) =>
        Text(knoten, pfad + "/udt:DateTimeString") is { Length: 8 } d ? $"{d[..4]}-{d[4..6]}-{d[6..]}" : null;

    /// <summary>USt-IdNr. und IBAN ohne Leerzeichen, wie die Formatregeln sie erwarten.</summary>
    private static string? Kennung(string? wert) => wert?.Replace(" ", "");

    /// <summary>ebInterface verlangt die UID und schreibt "00000000", wenn es keine gibt.</summary>
    private static string? EbInterfaceUid(string? wert) => Kennung(wert) is "00000000" ? null : Kennung(wert);
}

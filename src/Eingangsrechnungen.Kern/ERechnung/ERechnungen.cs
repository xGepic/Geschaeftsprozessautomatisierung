using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Eingangsrechnungen.Kern.Pruefung;
using UglyToad.PdfPig;

namespace Eingangsrechnungen.Kern.ERechnung;

/// <summary>Eine erkannte E-Rechnung, ohne Modell aus dem XML gelesen.</summary>
/// <param name="Format">CII, UBL oder unbekannt.</param>
/// <param name="Profil">CustomizationID (UBL) bzw. GuidelineSpecifiedDocumentContextParameter/ID (CII).</param>
/// <param name="Teilprofil">MINIMUM oder BASIC WL in einem PDF: keine vollständige E-Rechnung, die Positionen fehlen.</param>
/// <param name="Rechnung">Nach schema/rechnung.schema.json gemappt; bei nicht lesbarem XML ohne Werte.</param>
/// <param name="Fehler">Formatfehler (XSD, unbekanntes Profil, nicht lesbares XML); jeder macht den Vorgang zum Prüffall.</param>
public sealed record ERechnung(string Format, string? Profil, bool Teilprofil, JsonObject Rechnung, List<string> Fehler)
{
    /// <summary>Im Format der Antwort des Extraktionsdienstes, damit der Vorgang beide Wege gleich speichert. Confidence 1 je Feld.</summary>
    public string Antwort(TimeSpan laufzeit) => new JsonObject
    {
        ["rechnung"] = Rechnung.DeepClone(),
        ["wahrscheinlichkeiten"] = new JsonObject(Rechnungsschema.Blaetter(Rechnung).Select(b => KeyValuePair.Create(b.Key, (JsonNode?)1.0))),
        ["pipeline"] = Vorgaenge.Vorgang.FastPath,
        ["modell"] = null,
        ["format"] = Format,
        ["profil"] = Profil,
        ["xml_fehler"] = new JsonArray([.. Fehler.Select(f => JsonValue.Create(f))]),
        ["laufzeit_s"] = Math.Round(laufzeit.TotalSeconds, 3),
    }.ToJsonString();
}

/// <summary>E-Rechnungs-Fast-Path: erkennt XRechnung (UBL, CII) und ZUGFeRD/Factur-X und liest sie aus dem XML (SPEC: E-Rechnungs-Fast-Path).</summary>
public static class ERechnungen
{
    private static readonly string[] EingebetteteNamen = ["factur-x.xml", "zugferd-invoice.xml", "xrechnung.xml"];  // ZUGFeRD-invoice.xml: Vergleich ohne Groß-/Kleinschreibung

    // Präfixe, damit XRechnung 4.0 und ZUGFeRD 2.6 nicht brechen; das reine EN16931-Profil genau.
    private const string En16931 = "urn:cen.eu:en16931:2017";
    private static readonly string[] Vollprofile =
    [
        En16931 + "#compliant#urn:xeinkauf.de:kosit:xrechnung_",
        En16931 + "#compliant#urn:factur-x.eu:1p0:basic", En16931 + "#conformant#urn:factur-x.eu:1p0:extended",
        En16931 + "#compliant#urn:zugferd.de:2p0:basic", En16931 + "#conformant#urn:zugferd.de:2p0:extended",
        En16931 + "#compliant#urn:fdc:peppol.eu:2017:poacc:billing:",
    ];
    private static readonly string[] Teilprofile =
        ["urn:factur-x.eu:1p0:minimum", "urn:factur-x.eu:1p0:basicwl", "urn:zugferd.de:2p0:minimum", "urn:zugferd.de:2p0:basicwl"];

    private static readonly XmlReaderSettings OhneDtd = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

    /// <summary>Liest ein Dokument als E-Rechnung; null, wenn es keine ist (kein XML, PDF ohne eingebettete Rechnung).</summary>
    /// <remarks>Erkannt wird am Inhalt, nicht am Dateinamen oder Inhaltstyp.</remarks>
    public static ERechnung? Lesen(byte[] inhalt)
    {
        if (inhalt.AsSpan().StartsWith("%PDF"u8))
            return Eingebettet(inhalt) is { } xml ? AusXml(xml, ausPdf: true) : null;
        return SiehtNachXmlAus(inhalt) ? AusXml(inhalt, ausPdf: false) : null;
    }

    /// <summary>Wie <see cref="Lesen"/>, als Antwort im Format des Extraktionsdienstes; null, wenn der normale Auslesepfad gilt.</summary>
    public static string? FastPath(byte[] inhalt)
    {
        var uhr = Stopwatch.StartNew();
        // shortcut: MINIMUM und BASIC WL im PDF laufen vorerst ganz über den Auslesepfad; Ticket 15 übernimmt deren Kopfdaten aus dem XML.
        return Lesen(inhalt) is { Teilprofil: false } eRechnung ? eRechnung.Antwort(uhr.Elapsed) : null;
    }

    private static bool SiehtNachXmlAus(byte[] inhalt)
    {
        var rest = inhalt.AsSpan();
        if (rest.StartsWith("\uFEFF"u8)) rest = rest[3..];
        var start = rest.IndexOfAnyExcept(" \t\r\n"u8);
        return start >= 0 && rest[start] == (byte)'<';
    }

    private static byte[]? Eingebettet(byte[] pdf)
    {
        try
        {
            using var dokument = PdfDocument.Open(pdf);
            return dokument.Advanced.TryGetEmbeddedFiles(out var dateien)
                ? dateien.FirstOrDefault(d => EingebetteteNamen.Contains(d.Name, StringComparer.OrdinalIgnoreCase))?.Bytes.ToArray()
                : null;
        }
        catch (Exception)
        {
            return null;  // PdfPig wirft bei kaputten PDFs verschiedenste Ausnahmen; dann liest der normale Pfad das Dokument
        }
    }

    private static ERechnung AusXml(byte[] xml, bool ausPdf)
    {
        XDocument dokument;
        try
        {
            using var leser = XmlReader.Create(new MemoryStream(xml), OhneDtd);
            dokument = XDocument.Load(leser, LoadOptions.SetLineInfo);
        }
        catch (Exception ausnahme) when (ausnahme is XmlException or ArgumentException)  // ArgumentException: unbekanntes encoding
        {
            // shortcut: Der Sachbearbeiter trägt alle Felder selbst ein, auch wenn das PDF lesbar wäre; bei Häufung das PDF über den Auslesepfad lesen und den Formatfehler trotzdem melden.
            return new("unbekannt", null, false, Abbildung.Leer(), [$"Das XML ist nicht lesbar: {ausnahme.Message}"]);
        }

        var wurzel = dokument.Root!;
        var cii = wurzel.Name == XName.Get("CrossIndustryInvoice", Abbildung.CiiNs);
        if (!cii && wurzel.Name.NamespaceName is not (Abbildung.UblRechnungNs or Abbildung.UblGutschriftNs))
            // Auch ZUGFeRD 1.0 (CrossIndustryDocument): eine unbekannte Version.
            return new("unbekannt", null, false, Abbildung.Leer(), [$"Unbekanntes XML-Format (Wurzelelement {wurzel.Name}); erkannt werden XRechnung, ZUGFeRD 2.x und Factur-X."]);
        var (format, profil, rechnung) = cii
            ? ("CII", Abbildung.CiiProfil(wurzel), Abbildung.Cii(wurzel))
            : ("UBL", Abbildung.UblProfil(wurzel), Abbildung.Ubl(wurzel));

        var teilprofil = profil is not null && Teilprofile.Any(p => profil.StartsWith(p, StringComparison.Ordinal));
        var fehler = new List<string>();
        if (teilprofil && !ausPdf)
            fehler.Add($"Das Profil {profil} (MINIMUM oder BASIC WL) ist keine vollständige E-Rechnung, und es gibt kein PDF dazu.");
        else if (!teilprofil && profil != En16931 && !Vollprofile.Any(p => profil?.StartsWith(p, StringComparison.Ordinal) == true))
            fehler.Add($"Unbekanntes Profil oder unbekannte Version: {profil ?? "(keine Kennung)"}.");
        dokument.Validate(Schemas.Value, (_, e) =>
        {
            if (fehler.Count < 10) fehler.Add($"XML-Schema, Zeile {e.Exception?.LineNumber}: {e.Message}");
        });
        return new(format, profil, teilprofil && ausPdf, rechnung, fehler);
    }

    /// <summary>XSD von UN/CEFACT CII D16B und OASIS UBL 2.1; liegen im Ausgabeverzeichnis unter ERechnung/xsd.</summary>
    private static readonly Lazy<XmlSchemaSet> Schemas = new(() =>
    {
        var basis = Path.Combine(AppContext.BaseDirectory, "ERechnung", "xsd");
        var schemas = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };  // nur für die import-Verweise zwischen den mitgelieferten XSD
        // Das XML-DSig-Schema von OASIS definiert Entities in einer internen DTD; der Import verbietet DTDs, also vorab laden.
        // Nur für diese mitgelieferte Datei, eingehende Rechnungen bleiben ohne DTD (OhneDtd).
        using (var dsig = XmlReader.Create(Path.Combine(basis, "ubl", "common", "UBL-xmldsig-core-schema-2.1.xsd"),
                   new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null }))
            schemas.Add(XmlSchema.Read(dsig, null)!);
        schemas.Add(null, Path.Combine(basis, "cii", "CrossIndustryInvoice_100pD16B.xsd"));
        schemas.Add(null, Path.Combine(basis, "ubl", "maindoc", "UBL-Invoice-2.1.xsd"));
        schemas.Add(null, Path.Combine(basis, "ubl", "maindoc", "UBL-CreditNote-2.1.xsd"));
        schemas.Compile();
        return schemas;
    });
}

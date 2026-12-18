using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Eingangsrechnungen.Kern.Pruefung;
using UglyToad.PdfPig;

namespace Eingangsrechnungen.Kern.ERechnung;

/// <summary>Eine erkannte E-Rechnung, ohne Modell aus dem XML gelesen.</summary>
/// <param name="Format">CII, UBL, ebInterface oder unbekannt.</param>
/// <param name="Profil">CustomizationID (UBL), GuidelineSpecifiedDocumentContextParameter/ID (CII) bzw. Namespace (ebInterface).</param>
/// <param name="Teilprofil">MINIMUM oder BASIC WL in einem PDF: keine vollständige E-Rechnung, die Positionen fehlen.</param>
/// <param name="Rechnung">Nach schema/rechnung.schema.json gemappt; bei nicht lesbarem XML ohne Werte.</param>
/// <param name="Fehler">Formatfehler (XSD, unbekanntes Profil, nicht lesbares XML); jeder macht den Vorgang zum Prüffall.</param>
public sealed record ERechnung(string Format, string? Profil, bool Teilprofil, JsonObject Rechnung, List<string> Fehler)
{
    /// <summary>Im Format der Antwort des Extraktionsdienstes, damit der Vorgang beide Wege gleich speichert. Wahrscheinlichkeit 1 je Feld (gespeichert, entscheidet nichts).</summary>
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

/// <summary>E-Rechnungs-Fast-Path: erkennt XRechnung (UBL, CII), ZUGFeRD/Factur-X und ebInterface 6.x und liest sie aus dem XML (SPEC: E-Rechnungs-Fast-Path).</summary>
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
    /// <remarks>MINIMUM und BASIC WL im PDF gehen über den Auslesepfad; dort ergänzt <see cref="MitKopfdaten"/> die Kopfdaten aus dem XML.</remarks>
    public static string? FastPath(byte[] inhalt)
    {
        var uhr = Stopwatch.StartNew();
        return Lesen(inhalt) is { Teilprofil: false } eRechnung ? eRechnung.Antwort(uhr.Elapsed) : null;
    }

    /// <summary>Teilprofil MINIMUM oder BASIC WL: Kopfdaten und Steuerzeilen aus dem XML, die Positionen aus dem Auslesepfad (SPEC: Profile MINIMUM und BASIC WL).</summary>
    /// <param name="antwort">Antwort des Extraktionsdienstes zum selben PDF.</param>
    /// <returns>Die Antwort mit den Werten des XML (Wahrscheinlichkeit 1) dort, wo das XML einen Wert hat.</returns>
    public static string MitKopfdaten(string antwort, ERechnung teilprofil)
    {
        var ergebnis = JsonNode.Parse(antwort)!.AsObject();
        var rechnung = ergebnis["rechnung"]!.AsObject();
        var wahrscheinlichkeiten = ergebnis["wahrscheinlichkeiten"] as JsonObject ?? [];
        var xml = teilprofil.Rechnung;
        rechnung["dokumenttyp"] = xml["dokumenttyp"]!.DeepClone();
        wahrscheinlichkeiten["/dokumenttyp"] = 1.0;
        // MINIMUM hat keine Steuerzeilen; BASIC WL hat sie, dann ersetzen sie die ausgelesenen ganz.
        if (xml["kopfdaten"]!["steuern"] is JsonArray { Count: > 0 } steuern)
        {
            foreach (var zeiger in wahrscheinlichkeiten.Select(w => w.Key).Where(z => z.StartsWith("/kopfdaten/steuern/")).ToList())
                wahrscheinlichkeiten.Remove(zeiger);
            if (rechnung["kopfdaten"] is JsonObject kopf) kopf["steuern"] = steuern.DeepClone();
        }
        var ausXml = new JsonArray();
        foreach (var (zeiger, wert) in Rechnungsschema.Blaetter(xml["kopfdaten"], "/kopfdaten").Where(b => b.Value is not null))
        {
            var teile = zeiger.Split('/', StringSplitOptions.RemoveEmptyEntries);
            // Fehlt ein Elternobjekt in der Antwort, bleibt der ausgelesene Stand; die Schemaprüfung meldet ihn.
            if (teile[..^1].Aggregate((JsonNode?)rechnung, (k, t) => k is JsonArray a ? a.ElementAtOrDefault(int.Parse(t)) : k?[t]) is not JsonObject eltern)
                continue;
            eltern[teile[^1]] = wert!.DeepClone();
            wahrscheinlichkeiten[zeiger] = 1.0;
            ausXml.Add(zeiger);
        }
        ergebnis["aus_xml"] = ausXml;  // diese Felder gleicht der Bildabgleich nicht ab: Das XML ist maßgeblich
        ergebnis["wahrscheinlichkeiten"] = wahrscheinlichkeiten;
        ergebnis["format"] = teilprofil.Format;
        ergebnis["profil"] = teilprofil.Profil;
        ergebnis["xml_fehler"] = new JsonArray([.. teilprofil.Fehler.Select(f => JsonValue.Create(f))]);
        return ergebnis.ToJsonString();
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
        var ns = wurzel.Name.NamespaceName;
        var fehler = new List<string>();
        var teilprofil = false;
        string format, profil;
        JsonObject rechnung;
        if (wurzel.Name == XName.Get("CrossIndustryInvoice", Abbildung.CiiNs) || ns is Abbildung.UblRechnungNs or Abbildung.UblGutschriftNs)
        {
            var cii = ns == Abbildung.CiiNs;
            (format, profil, rechnung) = cii
                ? ("CII", Abbildung.CiiProfil(wurzel) ?? "", Abbildung.Cii(wurzel))
                : ("UBL", Abbildung.UblProfil(wurzel) ?? "", Abbildung.Ubl(wurzel));
            teilprofil = Teilprofile.Any(p => profil.StartsWith(p, StringComparison.Ordinal));
            if (teilprofil && !ausPdf)
                fehler.Add($"Das Profil {profil} (MINIMUM oder BASIC WL) ist keine vollständige E-Rechnung, und es gibt kein PDF dazu.");
            else if (!teilprofil && profil != En16931 && !Vollprofile.Any(p => profil.StartsWith(p, StringComparison.Ordinal)))
                fehler.Add($"Unbekanntes Profil oder unbekannte Version: {(profil.Length > 0 ? profil : "(keine Kennung)")}.");
        }
        else if (wurzel.Name.LocalName == "Invoice" && ns.StartsWith(Abbildung.EbInterfaceBasis, StringComparison.Ordinal))
        {
            // ebInterface kennt keine Profile; die Version steht im Namespace (6p0, 6p1).
            (format, profil) = ("ebInterface", ns);
            if (Abbildung.EbInterfaceVersionen.Contains(ns))
                rechnung = Abbildung.EbInterface(wurzel);
            else
                return new(format, profil, false, Abbildung.Leer(), [$"Unbekannte ebInterface-Version: {ns}; erkannt werden 6.0 und 6.1."]);
        }
        else
            // Auch ZUGFeRD 1.0 (CrossIndustryDocument): eine unbekannte Version.
            return new("unbekannt", null, false, Abbildung.Leer(),
                [$"Unbekanntes XML-Format (Wurzelelement {wurzel.Name}); erkannt werden XRechnung, ZUGFeRD 2.x, Factur-X und ebInterface 6.x."]);

        dokument.Validate(Schemas.Value, (_, e) =>
        {
            if (fehler.Count < 10) fehler.Add($"XML-Schema, Zeile {e.Exception?.LineNumber}: {e.Message}");
        });
        return new(format, profil is "" ? null : profil, teilprofil && ausPdf, rechnung, fehler);
    }

    /// <summary>XSD von UN/CEFACT CII D16B, OASIS UBL 2.1 und ebInterface 6.0/6.1; liegen im Ausgabeverzeichnis unter ERechnung/xsd.</summary>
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
        schemas.Add(null, Path.Combine(basis, "ebinterface", "ebinterface-6.0.xsd"));
        schemas.Add(null, Path.Combine(basis, "ebinterface", "ebinterface-6.1.xsd"));
        schemas.Compile();
        return schemas;
    });
}

using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>E-Rechnungs-Fast-Path mit Dateien aus der KoSIT-Testsuite und aus ZUGFeRD/corpus (Herkunft: ERechnungen/HERKUNFT.md).</summary>
[Collection(nameof(SqlServer))]
public sealed partial class FastPathTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    private static byte[] Datei(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "ERechnungen", name));

    private static byte[] Abgewandelt(string name, Func<string, string> aendern) =>
        Encoding.UTF8.GetBytes(aendern(Encoding.UTF8.GetString(Datei(name))));

    /// <summary>Reicht ein Dokument ein und wartet auf das Ende des Routings; der Vorgang samt gemappter Rechnung.</summary>
    private async Task<JsonObject> VerarbeitenAsync(string name, byte[] inhalt)
    {
        var id = (string)(await _system.EinreichenAsync((name, inhalt))).Single()!["id"]!;
        return await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");
    }

    private static List<string> Gruende(JsonObject vorgang) =>
        [.. (vorgang["pruefgruende"]?.AsArray() ?? []).Select(g => (string)g!["kennung"]!)];

    private static string Grund(JsonObject vorgang, string kennung) =>
        (string)vorgang["pruefgruende"]!.AsArray().Single(g => (string)g!["kennung"]! == kennung)!["meldung"]!;

    private static IEnumerable<string> Arten(JsonObject vorgang) => vorgang["ereignisse"]!.AsArray().Select(e => (string)e!["art"]!);

    [Fact]
    public async Task XRechnung_in_UBL_und_CII_wird_ohne_Modell_gleich_ausgelesen()
    {
        var ubl = await VerarbeitenAsync("ubl.xml", Datei("kosit-01.01a-ubl.xml"));
        var cii = await VerarbeitenAsync("cii.xml", Datei("kosit-01.01a-cii.xml"));

        Assert.Empty(_system.Extraktion.Anfragen);  // der Python-Dienst bleibt außen vor
        Assert.All([ubl, cii], v => Assert.Equal("fastpath", (string)v["pipeline"]!));
        Assert.DoesNotContain("Eskaliert", Arten(ubl));
        // Beide Dateien beschreiben dieselbe Rechnung (KoSIT-Fall 01.01a); Werte aus dem XML gegengelesen.
        var rechnung = ubl["rechnung"]!;
        Assert.True(JsonNode.DeepEquals(rechnung, cii["rechnung"]), $"UBL {rechnung}\nCII {cii["rechnung"]}");
        Assert.Equal("123456XX", (string)rechnung["kopfdaten"]!["rechnungsnummer"]!);
        Assert.Equal("2016-04-04", (string)rechnung["kopfdaten"]!["rechnungsdatum"]!);
        Assert.Equal("DE123456789", (string)rechnung["kopfdaten"]!["ust_idnr"]!);
        Assert.Equal("DE79000000001234567890", (string)rechnung["kopfdaten"]!["iban"]!);
        Assert.Equal(336.90m, (decimal)rechnung["kopfdaten"]!["bruttobetrag"]!);
        Assert.Equal(22.04m, (decimal)rechnung["kopfdaten"]!["steuern"]![0]!["steuerbetrag"]!);
        Assert.Equal(["Zeitschrift [...]", "Porto + Versandkosten"],
            rechnung["positionen"]!.AsArray().Select(p => (string)p!["beschreibung"]!));
    }

    [Fact]
    public async Task ZUGFeRD_PDF_wird_aus_dem_eingebetteten_XML_gelesen_und_durchlaeuft_dieselben_Regeln()
    {
        var stammdaten = Aufbau.Stammdaten.DeepClone().AsObject();
        stammdaten["lieferanten"]!.AsArray().Add(new JsonObject
        {
            ["id"] = "L004", ["name"] = "Bei Spiel GmbH", ["ustIdnr"] = "DE136695976", ["iban"] = "DE88200800000970375700",
        });
        (await _system.Erp.PutAsJsonAsync("/stammdaten", stammdaten)).EnsureSuccessStatusCode();

        var vorgang = await VerarbeitenAsync("rechnung.pdf", Datei("zugferd-mustang-508.pdf"));

        Assert.Empty(_system.Extraktion.Anfragen);
        var kopf = vorgang["rechnung"]!["kopfdaten"]!;
        Assert.Equal("RE-20201121/508", (string)kopf["rechnungsnummer"]!);
        Assert.Equal(571.04m, (decimal)kopf["bruttobetrag"]!);
        Assert.Equal(3, vorgang["rechnung"]!["positionen"]!.AsArray().Count);
        // Die Rechnung ist von 2020 und nennt keine Bestellnummer: Das melden dieselben Regeln wie bei jeder Rechnung,
        // ohne Eskalation. Summen, Steuersätze, Pflichtangaben und Formate sind in Ordnung.
        Assert.Equal(["datum_plausibel", "bestellnummer_fehlt"], Gruende(vorgang));
        Assert.DoesNotContain("Eskaliert", Arten(vorgang));
    }

    [Fact]
    public async Task Nicht_lesbares_XML_im_PDF_wird_ein_Prueffall()
    {
        // ZUGFeRD/corpus, absichtlich fehlerhaft: encoding="UTF-8-W/O-BOM"
        var vorgang = await VerarbeitenAsync("rechnung.pdf", Datei("zugferd-ungueltiges-xml.pdf"));

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Contains("e_rechnung_ungueltig", Gruende(vorgang));
        Assert.Empty(_system.Extraktion.Anfragen);
    }

    [Fact]
    public async Task Ein_Verstoss_gegen_das_XML_Schema_wird_ein_Prueffall()
    {
        var kaputt = Abgewandelt("kosit-01.01a-cii.xml", x => x.Replace("<ram:TypeCode>380</ram:TypeCode>", "<ram:TypeCode>380</ram:TypeCode><ram:Unbekannt/>"));

        var vorgang = await VerarbeitenAsync("cii.xml", kaputt);

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Contains("XML-Schema", Grund(vorgang, "e_rechnung_ungueltig"));
    }

    [Theory]
    [InlineData("urn:example:rechnung:9.0")]
    [InlineData("urn:cen.eu:en16931:2017#compliant#urn:example:cius_1.0")]  // EN 16931, aber eine unbekannte Ausprägung
    public async Task Ein_unbekanntes_Profil_wird_ein_Prueffall(string profil)
    {
        var neu = Abgewandelt("kosit-01.01a-ubl.xml", x => x.Replace("urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", profil));

        var vorgang = await VerarbeitenAsync("ubl.xml", neu);

        Assert.Contains(profil, Grund(vorgang, "e_rechnung_ungueltig"));
    }

    [Fact]
    public async Task Eine_neuere_XRechnung_Version_wird_erkannt()
    {
        var neu = Abgewandelt("kosit-01.01a-ubl.xml", x => x.Replace("kosit:xrechnung_3.0", "kosit:xrechnung_4.0"));

        var vorgang = await VerarbeitenAsync("ubl.xml", neu);

        Assert.DoesNotContain("e_rechnung_ungueltig", Gruende(vorgang));
    }

    [Fact]
    public async Task MINIMUM_ohne_PDF_ist_keine_vollstaendige_E_Rechnung()
    {
        var minimum = Abgewandelt("kosit-01.01a-cii.xml", x => x.Replace("urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", "urn:factur-x.eu:1p0:minimum"));

        var vorgang = await VerarbeitenAsync("cii.xml", minimum);

        Assert.Contains("MINIMUM", Grund(vorgang, "e_rechnung_ungueltig"));
        Assert.Empty(_system.Extraktion.Anfragen);
    }

    [Fact]
    public async Task Eine_E_Rechnung_nur_mit_Summen_je_Steuersatz_wird_akzeptiert()
    {
        var ohnePositionen = Abgewandelt("kosit-01.01a-cii.xml", x => Positionen().Replace(x, ""));

        var vorgang = await VerarbeitenAsync("cii.xml", ohnePositionen);

        Assert.Empty(vorgang["rechnung"]!["positionen"]!.AsArray());
        Assert.DoesNotContain("summe", Gruende(vorgang));
        Assert.DoesNotContain("e_rechnung_ungueltig", Gruende(vorgang));  // CII erlaubt eine Rechnung ohne Positionen
        // KoSIT 01.01a nennt kein Leistungsdatum; das bleibt eine fehlende Pflichtangabe, die Positionen nicht.
        Assert.DoesNotContain("Positionen", Grund(vorgang, "pflichtangaben"));
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"<ram:IncludedSupplyChainTradeLineItem>.*?</ram:IncludedSupplyChainTradeLineItem>\s*",
        System.Text.RegularExpressions.RegexOptions.Singleline)]
    private static partial System.Text.RegularExpressions.Regex Positionen();
}

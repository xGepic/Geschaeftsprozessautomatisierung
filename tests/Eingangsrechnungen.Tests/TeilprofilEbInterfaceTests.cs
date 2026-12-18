using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Fast-Path für ebInterface, Teilprofile MINIMUM und BASIC WL, XML-Ansicht (Herkunft der Dateien: ERechnungen/HERKUNFT.md).</summary>
[Collection(nameof(SqlServer))]
public sealed class TeilprofilEbInterfaceTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    private static byte[] Datei(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "ERechnungen", name));

    private async Task<JsonObject> VerarbeitenAsync(string name, byte[] inhalt)
    {
        var id = (string)(await _system.EinreichenAsync((name, inhalt))).Single()!["id"]!;
        return await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");
    }

    private static List<string> Gruende(JsonObject vorgang) =>
        [.. (vorgang["pruefgruende"]?.AsArray() ?? []).Select(g => (string)g!["kennung"]!)];

    [Fact]
    public async Task EbInterface_6p1_wird_ohne_Modell_ausgelesen()
    {
        var vorgang = await VerarbeitenAsync("rechnung.xml", Datei("ebinterface-6p1-dokumentation.xml"));

        Assert.Empty(_system.Extraktion.Anfragen);
        Assert.Equal("fastpath", (string)vorgang["pipeline"]!);
        Assert.DoesNotContain("e_rechnung_ungueltig", Gruende(vorgang));
        var rechnung = vorgang["rechnung"]!;
        var kopf = rechnung["kopfdaten"]!;
        Assert.Equal("993433000298", (string)kopf["rechnungsnummer"]!);
        Assert.Equal("2018-01-12", (string)kopf["rechnungsdatum"]!);
        Assert.Equal("Schrauben Willi", (string)kopf["lieferant"]!["name"]!);
        Assert.Equal("Lassallestraße 5, 1020 Wien", (string)kopf["lieferant"]!["anschrift"]!);
        Assert.Equal("ATU51507409", (string)kopf["ust_idnr"]!);
        Assert.Equal("ATU18708634", (string)kopf["empfaenger"]!["uid"]!);
        Assert.Equal("ID3456", (string)kopf["bestellnummer"]!);
        Assert.Equal("2017-12-28", (string)kopf["leistungszeitraum"]!["von"]!);
        Assert.Equal([20m, 10m, 0m, 0m], kopf["steuern"]!.AsArray().Select(s => (decimal)s!["steuersatz"]!));
        Assert.Equal(0m, (decimal)kopf["steuern"]![2]!["steuerbetrag"]!);  // nicht steuerbar: ohne TaxAmount
        var erste = rechnung["positionen"]![0]!;
        Assert.Equal("Schraubenzieher", (string)erste["beschreibung"]!);
        Assert.Equal(100m, (decimal)erste["menge"]!);
        Assert.Equal("Stk", (string)erste["einheit"]!);
        Assert.Equal(1020m, (decimal)erste["betrag_netto"]!);
        Assert.Equal(6, rechnung["positionen"]!.AsArray().Count);
    }

    [Fact]
    public async Task EbInterface_Platzhalter_UID_gilt_als_fehlend()
    {
        // ebInterface schreibt "00000000", wenn der Empfänger keine UID hat.
        var xml = Encoding.UTF8.GetString(Datei("ebinterface-6p1-dokumentation.xml")).Replace("ATU18708634", "00000000");
        var vorgang = await VerarbeitenAsync("rechnung.xml", Encoding.UTF8.GetBytes(xml));

        Assert.Null(vorgang["rechnung"]!["kopfdaten"]!["empfaenger"]!["uid"]);
    }

    [Fact]
    public async Task EbInterface_mit_Schemaverstoss_oder_unbekannter_Version_wird_ein_Prueffall()
    {
        // ph-ebinterface, absichtlich fehlerhaft: Dem stornierten Beleg fehlt die Rechnungsnummer.
        var ungueltig = await VerarbeitenAsync("ungueltig.xml", Datei("ebinterface-6p1-ungueltig.xml"));
        var neu = await VerarbeitenAsync("neu.xml", Encoding.UTF8.GetBytes(
            Encoding.UTF8.GetString(Datei("ebinterface-6p1-dokumentation.xml")).Replace("schema/6p1/", "schema/7p0/")));

        Assert.Contains("e_rechnung_ungueltig", Gruende(ungueltig));
        Assert.Contains("e_rechnung_ungueltig", Gruende(neu));
        Assert.Contains("7p0", (string)neu["pruefgruende"]!.AsArray().Single(g => (string)g!["kennung"]! == "e_rechnung_ungueltig")!["meldung"]!);
        Assert.Empty(_system.Extraktion.Anfragen);
    }

    [Fact]
    public async Task MINIMUM_Kopfdaten_aus_dem_XML_Positionen_aus_dem_Auslesepfad()
    {
        var vorgang = await VerarbeitenAsync("rechnung.pdf", Datei("zugferd-minimum.pdf"));

        Assert.Single(_system.Extraktion.Anfragen);  // die Positionen liest der Extraktionsdienst
        var rechnung = vorgang["rechnung"]!;
        var kopf = rechnung["kopfdaten"]!;
        Assert.Equal("471102", (string)kopf["rechnungsnummer"]!);              // aus dem XML
        Assert.Equal("Lieferant GmbH", (string)kopf["lieferant"]!["name"]!);
        Assert.Equal(235.62m, (decimal)kopf["bruttobetrag"]!);
        Assert.Equal("DE89370400440532013000", (string)kopf["iban"]!);          // fehlt in MINIMUM: ausgelesen
        Assert.Equal(19m, (decimal)kopf["steuern"]![0]!["steuersatz"]!);        // MINIMUM hat keine Steuerzeilen
        Assert.Equal("Kopierpapier A4", (string)rechnung["positionen"]![0]!["beschreibung"]!);
        var ausgelesen = vorgang["ereignisse"]!.AsArray().First(e => (string)e!["art"]! == "Ausgelesen")!["daten"]!;
        Assert.Equal("urn:factur-x.eu:1p0:minimum", (string)ausgelesen["profil"]!);
        Assert.Equal("docling", (string)vorgang["pipeline"]!);
    }

    [Fact]
    public async Task BASIC_WL_uebernimmt_auch_die_Steuerzeilen_aus_dem_XML()
    {
        var vorgang = await VerarbeitenAsync("rechnung.pdf", Datei("zugferd-basicwl.pdf"));

        var kopf = vorgang["rechnung"]!["kopfdaten"]!;
        Assert.Equal([20m, 5.5m], kopf["steuern"]!.AsArray().Select(s => (decimal)s!["steuersatz"]!));
        Assert.Equal("FR2012421242124212421242124", (string)kopf["iban"]!);
        Assert.Equal("PO445", (string)kopf["bestellnummer"]!);
        Assert.Equal("Kopierpapier A4", (string)vorgang["rechnung"]!["positionen"]![0]!["beschreibung"]!);
    }

    [Fact]
    public async Task Eine_reine_XML_Rechnung_ist_in_der_Detailansicht_lesbar()
    {
        var vorgang = await VerarbeitenAsync("rechnung.xml", Datei("kosit-01.01a-cii.xml"));
        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);

        var detail = WebUtility.HtmlDecode(await _system.Kern.GetStringAsync($"/pruefung/{vorgang["id"]}"));

        Assert.Contains("E-Rechnung (XML)", detail);
        Assert.Matches(@"<dt>Rechnungsnummer</dt>\s*<dd>123456XX</dd>", detail);
        Assert.Contains("Porto + Versandkosten", detail);
        Assert.DoesNotContain("lässt sich nicht anzeigen", detail);
    }
}

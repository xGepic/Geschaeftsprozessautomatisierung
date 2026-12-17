using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Fachliche Prüfregeln: Stammdatenabgleich gegen den ERP-Mock, jede Regel mit und ohne Verstoß.</summary>
[Collection(nameof(SqlServer))]
public sealed class PruefregelTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    private async Task<JsonObject> VerarbeitenAsync(Action<JsonObject> aendern, string inhalt = "rechnung")
    {
        _system.Extraktion.Aendern = aendern;
        var id = (string)(await _system.EinreichenAsync(("rechnung.pdf", Aufbau.Pdf(inhalt)))).Single()!["id"]!;
        return await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");
    }

    private static List<string> Kennungen(JsonObject vorgang) =>
        vorgang["pruefgruende"]!.AsArray().Select(g => (string)g!["kennung"]!).ToList();

    [Fact]
    public async Task Unbekannter_Lieferant_wird_zum_Prueffall_mit_Grund_am_Lieferantenfeld()
    {
        var vorgang = await VerarbeitenAsync(r => r["kopfdaten"]!["lieferant"]!["name"] = "Unbekannte Handels AG");

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        var grund = Assert.Single(vorgang["pruefgruende"]!.AsArray())!;
        Assert.Equal("lieferant_unbekannt", (string)grund["kennung"]!);
        Assert.Equal("fachlich", (string)grund["art"]!);
        Assert.Equal(["/kopfdaten/lieferant/name"], grund["felder"]!.AsArray().Select(f => (string)f!));
        Assert.Contains("Unbekannte Handels AG", (string)grund["meldung"]!);
        var inListe = Assert.Single((await _system.Kern.GetFromJsonAsync<JsonArray>("/api/vorgaenge"))!)!;
        Assert.Equal("lieferant_unbekannt", (string)inListe["pruefgruende"]![0]!["kennung"]!);
    }

    [Fact]
    public async Task Abweichende_IBAN_wird_zum_Prueffall_mit_Betrugsverdacht()
    {
        var vorgang = await VerarbeitenAsync(r => r["kopfdaten"]!["iban"] = "DE02100100100006820101");

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Equal(["iban_abweichend"], Kennungen(vorgang));
        Assert.True((bool)vorgang["betrugsverdacht"]!);
    }

    [Fact]
    public async Task Bereits_gebuchte_Rechnungsnummer_desselben_Lieferanten_ist_eine_Dublette_neben_weiteren_Gruenden()
    {
        await VerarbeitenAsync(_ => { }, "original");

        var vorgang = await VerarbeitenAsync(r => r["kopfdaten"]!["iban"] = "DE02100100100006820101", "zweitscan");

        Assert.Equal(["iban_abweichend", "dublette"], Kennungen(vorgang));
        Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
    }

    [Fact]
    public async Task Anders_geschriebener_Lieferantenname_verhindert_die_Dublette_nicht()
    {
        await VerarbeitenAsync(_ => { }, "original");

        var vorgang = await VerarbeitenAsync(r => r["kopfdaten"]!["lieferant"]!["name"] = "MUSTER  Bürobedarf GmbH", "zweitscan");

        Assert.Equal(["dublette"], Kennungen(vorgang));
        Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
    }

    [Fact]
    public async Task Gleiche_Rechnungsnummer_eines_anderen_Lieferanten_ist_keine_Dublette()
    {
        await VerarbeitenAsync(_ => { }, "lieferant 1");

        var vorgang = await VerarbeitenAsync(r =>
        {
            var kopf = r["kopfdaten"]!;
            kopf["lieferant"]!["name"] = "Andere Handels GmbH";
            kopf["ust_idnr"] = "DE136695976";
            kopf["iban"] = "DE02120300000000202051";
            kopf["bestellnummer"] = "B-9000";
        }, "lieferant 2");

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Equal(2, (await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!.Count);
    }

    public static TheoryData<string, decimal, bool> Bestellabgleich => new()
    {
        // Bestellnummer, Nettobetrag der Rechnung, gebucht? Stammdaten: B-7781 = 100 €, B-1000 = 1.000 € (L001), B-9000 gehört L002
        { "B-7781", 102.00m, true },   // 2 % von 100 € sind kleiner als 5 €
        { "B-7781", 102.01m, false },
        { "B-1000", 1005.00m, true },  // 5 € sind kleiner als 2 % von 1.000 €
        { "B-1000", 1005.01m, false },
        { "B-0000", 100m, false },     // Bestellung existiert nicht
        { "B-9000", 100m, false },     // Bestellung gehört einem anderen Lieferanten
    };

    [Theory]
    [MemberData(nameof(Bestellabgleich))]
    public async Task Bestellabgleich_erlaubt_hoechstens_2_Prozent_oder_5_Euro_Abweichung(string bestellnummer, decimal netto, bool gebucht)
    {
        var vorgang = await VerarbeitenAsync(r =>
        {
            r["kopfdaten"]!["bestellnummer"] = bestellnummer;
            SetzeNetto(r, netto);
        });

        if (gebucht)
            Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        else
            Assert.Equal(["bestellabweichung"], Kennungen(vorgang));
    }

    /// <summary>Setzt den Nettobetrag stimmig: eine Position, Steuer 19 %, Brutto.</summary>
    private static void SetzeNetto(JsonObject rechnung, decimal netto)
    {
        var steuer = Math.Round(netto * 0.19m, 2, MidpointRounding.AwayFromZero);
        var kopf = rechnung["kopfdaten"]!;
        kopf["steuern"]![0]!["nettobetrag"] = netto;
        kopf["steuern"]![0]!["steuerbetrag"] = steuer;
        kopf["bruttobetrag"] = netto + steuer;
        rechnung["positionen"]![0]!["menge"] = 1;
        rechnung["positionen"]![0]!["einzelpreis_netto"] = netto;
        rechnung["positionen"]![0]!["betrag_netto"] = netto;
    }

    public static TheoryData<string, string, string> Verstoesse => new()
    {
        // Feld (JSON-Pointer), ausgelesener Wert als JSON, erwartete Kennung
        { "/kopfdaten/ust_idnr", "\"DE999999999\"", "ust_idnr_abweichend" },
        { "/kopfdaten/bestellnummer", "null", "bestellnummer_fehlt" },
    };

    [Theory]
    [MemberData(nameof(Verstoesse))]
    public async Task Fachlicher_Verstoss_wird_zum_Prueffall_mit_genau_diesem_Grund(string feld, string wert, string kennung)
    {
        var vorgang = await VerarbeitenAsync(r => Setzen(r, feld, wert));

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Equal([kennung], Kennungen(vorgang));
        Assert.Empty((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
    }

    private static void Setzen(JsonObject rechnung, string zeiger, string json)
    {
        var teile = zeiger.Trim('/').Split('/');
        var knoten = teile[..^1].Aggregate((JsonNode)rechnung, (k, t) => int.TryParse(t, out var i) ? k[i]! : k[t]!);
        knoten[teile[^1]] = JsonNode.Parse(json);
    }
}

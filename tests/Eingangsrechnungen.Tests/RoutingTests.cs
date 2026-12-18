using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Routing nach ADR 0003: ein Modell liest einmal aus; ohne Verstoß Dunkelverarbeitung, mit Verstoß Prüffall.</summary>
[Collection(nameof(SqlServer))]
public sealed class RoutingTests(SqlServer sql) : IAsyncLifetime
{
    private const string Modell = "qwen3.6:27b";
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    private async Task<JsonObject> VerarbeitenAsync()
    {
        var id = (string)(await _system.EinreichenAsync(("rechnung.pdf", Aufbau.Pdf("rechnung")))).Single()!["id"]!;
        return await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");
    }

    private IEnumerable<string> Modelle => _system.Extraktion.Anfragen.Select(a => a.Modell);

    private static IEnumerable<string> Arten(JsonObject vorgang) =>
        vorgang["ereignisse"]!.AsArray().Select(e => (string)e!["art"]!);

    private static IEnumerable<string> Kennungen(JsonObject vorgang) =>
        vorgang["pruefgruende"]!.AsArray().Select(g => (string)g!["kennung"]!);

    private static JsonNode Pruefung(JsonObject vorgang) =>
        vorgang["ereignisse"]!.AsArray().Single(e => (string)e!["art"]! == Kern.Vorgaenge.Vorgang.GeprueftEreignis)!["daten"]!;

    [Fact]
    public async Task Vorgang_ohne_Verstoss_wird_gebucht()
    {
        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Equal(["Eingegangen", "Ausgelesen", "Geprüft", "Abgeglichen", "Gebucht"], Arten(vorgang));
        Assert.Equal("Bildabgleich", (string)Pruefung(vorgang)["entscheidung"]!);
        Assert.Equal(Modell, (string)Pruefung(vorgang)["modell"]!);
        Assert.Equal([Modell], Modelle);
        Assert.Equal("docling", (string)vorgang["pipeline"]!);
    }

    [Fact]
    public async Task Eine_niedrige_Modell_Wahrscheinlichkeit_entscheidet_nichts()
    {
        _system.Extraktion.Wahrscheinlichkeit = _ => 0.1;

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Equal([Modell], Modelle);
    }

    [Fact]
    public async Task Auslesebedingter_Verstoss_wird_ohne_zweites_Auslesen_Prueffall()
    {
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["bruttobetrag"] = 191.0;  // Zahlendreher: Summe stimmt nicht

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Equal(["summe"], Kennungen(vorgang));
        Assert.Equal("Prüffall", (string)Pruefung(vorgang)["entscheidung"]!);
        Assert.Equal([Modell], Modelle);
        Assert.Empty((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
    }

    [Fact]
    public async Task Fachlicher_Verstoss_wird_Prueffall()
    {
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["lieferant"]!["name"] = "Unbekannte Handels GmbH";

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Contains("lieferant_unbekannt", Kennungen(vorgang));
        Assert.Equal([Modell], Modelle);
    }

    [Fact]
    public async Task Eine_Mahnung_wird_Prueffall()
    {
        _system.Extraktion.Aendern = r =>
        {
            r["dokumenttyp"] = "Mahnung";
            r["positionen"] = new JsonArray();
            r["kopfdaten"]!["steuern"] = new JsonArray();
            r["kopfdaten"]!["bestellnummer"] = null;
        };

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Equal(["mahnung"], Kennungen(vorgang));
    }
}

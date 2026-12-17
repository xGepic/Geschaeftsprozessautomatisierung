using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Confidence und Routing: Dunkelverarbeitung, Eskalation an das große Modell, Prüffall.</summary>
[Collection(nameof(SqlServer))]
public sealed class RoutingTests(SqlServer sql) : IAsyncLifetime
{
    private const string Klein = "qwen3.5:4b";
    private const string Gross = "qwen3.6:27b";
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

    private static JsonObject Gruende(JsonObject vorgang, string kennung) =>
        vorgang["pruefgruende"]!.AsArray().Single(g => (string)g!["kennung"]! == kennung)!.AsObject();

    /// <summary>Die erste Routing-Entscheidung, also die mit dem kleinen Modell.</summary>
    private static JsonNode ErstePruefung(JsonObject vorgang) =>
        vorgang["ereignisse"]!.AsArray().First(e => (string)e!["art"]! == Kern.Vorgaenge.Vorgang.GeprueftEreignis)!["daten"]!;

    [Fact]
    public async Task Sicherer_Vorgang_ohne_Verstoss_wird_ohne_Eskalation_gebucht()
    {
        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Equal(["Eingegangen", "Ausgelesen", "Geprüft", "Gebucht"], Arten(vorgang));
        Assert.Equal("Dunkelverarbeitung", (string)ErstePruefung(vorgang)["entscheidung"]!);
        Assert.Equal([Klein], Modelle);
    }

    [Fact]
    public async Task Unsicheres_kritisches_Feld_wird_eskaliert_und_nach_sicherem_zweiten_Auslesen_gebucht()
    {
        _system.Extraktion.Wahrscheinlichkeit = (modell, zeiger) => modell == Klein && zeiger == "/kopfdaten/iban" ? 0.4 : 0.99;

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Equal(["Eingegangen", "Ausgelesen", "Geprüft", "Eskaliert", "Geprüft", "Gebucht"], Arten(vorgang));
        Assert.Equal([Klein, Gross], Modelle);
        var pruefung = ErstePruefung(vorgang);
        Assert.Equal("Eskalation", (string)pruefung["entscheidung"]!);
        Assert.Equal(0.4, (double)pruefung["confidence"]!);
        Assert.Equal(0.4, (double)pruefung["unsicher"]!["/kopfdaten/iban"]!);
        Assert.Single(pruefung["unsicher"]!.AsObject());
    }

    [Fact]
    public async Task Auslesebedingter_Verstoss_wird_eskaliert_und_mit_dem_Ergebnis_des_grossen_Modells_gebucht()
    {
        _system.Extraktion.AendernJeModell[Klein] = r => r["kopfdaten"]!["bruttobetrag"] = 191.0;  // Zahlendreher: Summe stimmt nicht

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Equal([Klein, Gross], Modelle);
        var buchung = Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!)!;
        Assert.Equal(119.0m, (decimal)buchung["bruttobetrag"]!);
    }

    [Fact]
    public async Task Bleibt_der_Vorgang_nach_der_Eskalation_unsicher_wird_er_Prueffall()
    {
        _system.Extraktion.Wahrscheinlichkeit = (_, zeiger) => zeiger == "/kopfdaten/rechnungsnummer" ? 0.3 : 0.99;

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Equal([Klein, Gross], Modelle);
        Assert.Equal(["unsicher"], Kennungen(vorgang));
        Assert.Equal(["/kopfdaten/rechnungsnummer"], Gruende(vorgang, "unsicher")["felder"]!.AsArray().Select(f => (string)f!));
    }

    [Fact]
    public async Task Gescheiterte_Formatpruefung_macht_das_Feld_unsicher()
    {
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["iban"] = "DE89370400440532013001";  // Prüfziffer falsch, Modell sicher

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Equal([Klein, Gross], Modelle);
        Assert.Equal(["iban_format"], Kennungen(vorgang));  // die IBAN steht schon dort, „unsicher“ wiederholt sie nicht
        Assert.Equal(0.0, (double)ErstePruefung(vorgang)["unsicher"]!["/kopfdaten/iban"]!);  // Formatfehler setzt die Confidence auf 0
    }

    [Fact]
    public async Task Fachlicher_Verstoss_wird_ohne_Eskalation_sofort_Prueffall()
    {
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["lieferant"]!["name"] = "Unbekannte Handels GmbH";
        _system.Extraktion.Wahrscheinlichkeit = (_, zeiger) => zeiger == "/kopfdaten/iban" ? 0.3 : 0.99;

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Equal([Klein], Modelle);
        Assert.Contains("lieferant_unbekannt", Kennungen(vorgang));
    }

    [Fact]
    public async Task Unsichere_Rechnungsnummer_einer_Mahnung_wird_vor_dem_Hinweis_eskaliert()
    {
        _system.Extraktion.Aendern = r =>
        {
            r["dokumenttyp"] = "Mahnung";
            r["positionen"] = new JsonArray();
            r["kopfdaten"]!["steuern"] = new JsonArray();
            r["kopfdaten"]!["bestellnummer"] = null;
        };
        _system.Extraktion.Wahrscheinlichkeit = (modell, zeiger) => modell == Klein && zeiger == "/kopfdaten/rechnungsnummer" ? 0.3 : 0.99;

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Equal([Klein, Gross], Modelle);
        Assert.Equal(["mahnung"], Kennungen(vorgang));
    }
}

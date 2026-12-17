using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>ERP-Ausfälle: Hangfire wiederholt die Buchung, die Idempotenz hält sie bei genau einer Buchung je Vorgang.</summary>
[Collection(nameof(SqlServer))]
public sealed class ErpAusfallTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    private async Task<string> EinreichenAsync() =>
        (string)(await _system.EinreichenAsync(("rechnung.pdf", Aufbau.Pdf("rechnung")))).Single()!["id"]!;

    private async Task<JsonArray> BuchungenAsync() => (await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!;

    [Theory]
    [InlineData("Stoerung:Fehlerquote", 0)]      // 5xx, bevor das ERP etwas tut
    [InlineData("Stoerung:AntwortVerloren", 1)]  // gebucht, aber die Antwort geht verloren
    public async Task Dauerhafter_Ausfall_endet_in_Fehlgeschlagen_und_der_Neustart_bucht_genau_einmal(string stoerung, int buchungenImAusfall)
    {
        _system.ErpEinstellen(stoerung, "1");
        var id = await EinreichenAsync();

        Assert.Equal("Fehlgeschlagen", (string)(await _system.WarteAufAsync(id, "Fehlgeschlagen", "Gebucht", "Prüffall"))["zustand"]!);
        _system.ErpEinstellen(stoerung, "0");
        Assert.Equal(buchungenImAusfall, (await BuchungenAsync()).Count);

        await _system.FehlgeschlageneJobsNeuStartenAsync();  // wie „Requeue“ im Hangfire-Dashboard

        var vorgang = await _system.WarteAufAsync(id, "Gebucht", "Prüffall");
        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        var buchung = Assert.Single(await BuchungenAsync())!;
        Assert.Equal(id, (string)buchung["idempotenzKey"]!);
        Assert.Equal((string)buchung["buchungsnummer"]!, (string)vorgang["buchungsnummer"]!);
    }

    [Fact]
    public async Task Verlorene_Antwort_wird_automatisch_wiederholt_und_liefert_dieselbe_Buchung()
    {
        _system.ErpEinstellen("Stoerung:AntwortVerloren", "1");
        var id = await EinreichenAsync();
        await _system.WarteAufGeplanteWiederholungAsync();  // erst nach Pollys Wiederholung im selben Job
        Assert.Single(await BuchungenAsync());  // gebucht, Antwort verloren
        _system.ErpEinstellen("Stoerung:AntwortVerloren", "0");

        var vorgang = await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Equal((string)Assert.Single(await BuchungenAsync())!["buchungsnummer"]!, (string)vorgang["buchungsnummer"]!);
    }

    [Fact]
    public async Task Stammdatenimport_ist_von_Stoerungen_ausgenommen()
    {
        _system.ErpEinstellen("Stoerung:Fehlerquote", "1");

        (await _system.Erp.PutAsJsonAsync("/stammdaten", Aufbau.Stammdaten)).EnsureSuccessStatusCode();
    }
}

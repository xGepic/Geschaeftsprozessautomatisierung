using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Pipeline-Wahl: Der Kern schickt die eingestellte Pipeline, der Dienst meldet die genutzte zurück.</summary>
[Collection(nameof(SqlServer))]
public sealed class PipelineTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    [Fact]
    public async Task Voreinstellung_auto_und_die_genutzte_Pipeline_steht_am_Vorgang()
    {
        _system.Extraktion.GenutztePipeline = "ocr";

        var id = (string)(await _system.EinreichenAsync(("rechnung.pdf", Aufbau.Pdf("rechnung")))).Single()!["id"]!;
        await _system.WarteAufAsync(id, "Gebucht", "Prüffall");

        Assert.Equal("auto", Assert.Single(_system.Extraktion.Anfragen).Pipeline);
        var vorgang = await _system.Kern.GetFromJsonAsync<JsonObject>($"/api/vorgaenge/{id}");
        Assert.Equal("ocr", (string)vorgang!["pipeline"]!);
    }

    [Theory]
    [InlineData("ocr")]
    [InlineData("vision")]
    public async Task Eingestellte_Pipeline_geht_an_den_Extraktionsdienst(string pipeline)
    {
        _system.KernEinstellen("Extraktion:Pipeline", pipeline);

        var id = (string)(await _system.EinreichenAsync(("rechnung.pdf", Aufbau.Pdf("rechnung")))).Single()!["id"]!;
        await _system.WarteAufAsync(id, "Gebucht", "Prüffall");

        Assert.Equal(pipeline, Assert.Single(_system.Extraktion.Anfragen).Pipeline);
    }
}

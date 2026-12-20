using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Die Vorführfälle liegen nach dem Start als offene Prüffälle vor und lassen sich weder freigeben noch ablehnen.</summary>
[Collection(nameof(SqlServer))]
public sealed class VorfuehrungTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql) { Vorfuehrung = true };

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    [Fact]
    public async Task Vorfuehrfaelle_bleiben_offen()
    {
        var vorgaenge = (await _system.Kern.GetFromJsonAsync<JsonArray>("/api/vorgaenge"))!;
        Assert.Equal(["vorfuehrung-fehlerfrei.pdf", "vorfuehrung-summenfehler.pdf"], vorgaenge.Select(v => (string)v!["dateiname"]!).Order());
        Assert.All(vorgaenge, v => Assert.Equal("Prüffall", (string)v!["zustand"]!));
        var fehler = vorgaenge.Single(v => (string)v!["dateiname"]! == "vorfuehrung-summenfehler.pdf")!;
        Assert.Equal("summe", (string)fehler["pruefgruende"]![0]!["kennung"]!);
        var id = (string)fehler["id"]!;

        Assert.Equal(HttpStatusCode.Conflict, (await _system.Kern.PostAsync($"/api/vorgaenge/{id}/freigabe", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{id}/ablehnung", new { begruendung = "Test" })).StatusCode);
        Assert.Equal("Prüffall", (string)(await _system.Kern.GetFromJsonAsync<JsonObject>($"/api/vorgaenge/{id}"))!["zustand"]!);
        Assert.Contains("Vorführfall", await _system.Kern.GetStringAsync($"/pruefung/{id}"));
    }
}

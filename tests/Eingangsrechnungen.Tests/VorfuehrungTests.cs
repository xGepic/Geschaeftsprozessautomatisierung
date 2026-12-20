using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Eingangsrechnungen.Tests;

/// <summary>Die Vorführfälle liegen nach dem Start als offene Prüffälle auf eigener Seite vor und lassen sich weder freigeben noch ablehnen.</summary>
[Collection(nameof(SqlServer))]
public sealed class VorfuehrungTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql) { Vorfuehrung = true };

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    [Fact]
    public async Task Vorfuehrfaelle_bleiben_offen()
    {
        Assert.Empty((await _system.Kern.GetFromJsonAsync<JsonArray>("/api/vorgaenge"))!);  // eigene Seite, nicht unter Vorgänge
        var seite = await _system.Kern.GetStringAsync("/vorfuehrung");
        Assert.Contains("vorfuehrung-fehlerfrei.pdf", seite);
        Assert.Contains("Netto plus Steuer ergibt 405,62", seite);
        var ids = Regex.Matches(seite, "/pruefung/([0-9a-f-]{36})").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(2, ids.Count);
        var id = ids[1];  // nach Dateiname sortiert: summenfehler an zweiter Stelle

        Assert.Equal(HttpStatusCode.Conflict, (await _system.Kern.PostAsync($"/api/vorgaenge/{id}/freigabe", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{id}/ablehnung", new { begruendung = "Test" })).StatusCode);
        Assert.Equal("Prüffall", (string)(await _system.Kern.GetFromJsonAsync<JsonObject>($"/api/vorgaenge/{id}"))!["zustand"]!);
        Assert.Contains("Vorführfall", await _system.Kern.GetStringAsync($"/pruefung/{id}"));
    }
}

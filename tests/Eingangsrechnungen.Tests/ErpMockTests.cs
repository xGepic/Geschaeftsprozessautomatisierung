using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Buchungs-API des ERP-Mocks: Idempotenz per Header und Dubletten-Konflikt.</summary>
[Collection(nameof(SqlServer))]
public sealed class ErpMockTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    private Task<HttpResponseMessage> BuchenAsync(string? key, string rechnungsnummer)
    {
        var anfrage = new HttpRequestMessage(HttpMethod.Post, "/buchungen")
        {
            Content = JsonContent.Create(ExtraktionsAttrappe.Rechnung(rechnungsnummer)),
        };
        if (key is not null) anfrage.Headers.Add("Idempotency-Key", key);
        return _system.Erp.SendAsync(anfrage);
    }

    [Fact]
    public async Task Wiederholte_Buchung_mit_bekanntem_Key_liefert_die_bestehende_Buchung()
    {
        var erste = await BuchenAsync("vorgang-1", "RE-7");
        var wiederholt = await BuchenAsync("vorgang-1", "RE-7");

        Assert.Equal(HttpStatusCode.Created, erste.StatusCode);
        Assert.Equal(HttpStatusCode.OK, wiederholt.StatusCode);
        var nummer = (string)(await erste.Content.ReadFromJsonAsync<JsonObject>())!["buchungsnummer"]!;
        Assert.Equal(nummer, (string)(await wiederholt.Content.ReadFromJsonAsync<JsonObject>())!["buchungsnummer"]!);
        Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
    }

    [Fact]
    public async Task Dieselbe_Rechnung_unter_anderem_Key_ergibt_409()
    {
        await BuchenAsync("vorgang-1", "RE-7");

        var andere = await BuchenAsync("vorgang-2", "RE-7");

        Assert.Equal(HttpStatusCode.Conflict, andere.StatusCode);
        Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
    }

    [Fact]
    public async Task Buchung_ohne_Idempotency_Key_wird_abgelehnt()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await BuchenAsync(null, "RE-7")).StatusCode);
    }

    [Fact]
    public async Task Gleichzeitige_Wiederholungen_buchen_genau_einmal()
    {
        var antworten = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => BuchenAsync("vorgang-1", "RE-7")));

        Assert.All(antworten, a => Assert.True(a.IsSuccessStatusCode, a.StatusCode.ToString()));
        Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
    }
}

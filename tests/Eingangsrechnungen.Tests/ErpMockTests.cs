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

    [Theory]
    [InlineData("Mahnung")]
    [InlineData("Sonstiges")]
    [InlineData(null)]
    public async Task Nur_Rechnung_und_Gutschrift_sind_buchbar(string? dokumenttyp)
    {
        var rechnung = ExtraktionsAttrappe.Rechnung("RE-7");
        rechnung["dokumenttyp"] = dokumenttyp;
        var anfrage = new HttpRequestMessage(HttpMethod.Post, "/buchungen") { Content = JsonContent.Create(rechnung) };
        anfrage.Headers.Add("Idempotency-Key", "vorgang-1");

        Assert.Equal(HttpStatusCode.BadRequest, (await _system.Erp.SendAsync(anfrage)).StatusCode);
        Assert.Empty((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
    }

    [Fact]
    public async Task Gleichzeitige_Wiederholungen_buchen_genau_einmal()
    {
        var antworten = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => BuchenAsync("vorgang-1", "RE-7")));

        Assert.All(antworten, a => Assert.True(a.IsSuccessStatusCode, a.StatusCode.ToString()));
        Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
    }

    [Fact]
    public async Task Stammdatenimport_ersetzt_Lieferanten_und_Bestellungen()
    {
        var neu = JsonNode.Parse("""
            { "lieferanten": [{ "id": "L100", "name": "Neu GmbH", "ustIdnr": "DE123456789", "iban": "DE89370400440532013000" }],
              "bestellungen": [{ "nummer": "4500000001", "lieferantId": "L100", "betrag": 12.34 }] }
            """);

        (await _system.Erp.PutAsJsonAsync("/stammdaten", neu)).EnsureSuccessStatusCode();

        var lieferant = Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/lieferanten"))!)!;
        Assert.Equal("Neu GmbH", (string)lieferant["name"]!);
        var bestellung = Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/bestellungen"))!)!;
        Assert.Equal(12.34m, (decimal)bestellung["betrag"]!);
    }

    [Fact]
    public async Task Stammdatenimport_mit_Bestellung_eines_unbekannten_Lieferanten_wird_abgewiesen_und_aendert_nichts()
    {
        var kaputt = JsonNode.Parse("""
            { "lieferanten": [], "bestellungen": [{ "nummer": "4500000001", "lieferantId": "L999", "betrag": 1 }] }
            """);

        var antwort = await _system.Erp.PutAsJsonAsync("/stammdaten", kaputt);

        Assert.Equal(HttpStatusCode.BadRequest, antwort.StatusCode);
        Assert.Equal(3, (await _system.Erp.GetFromJsonAsync<JsonArray>("/lieferanten"))!.Count);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Prüffall bearbeiten: Freigeben bucht, Ablehnen braucht eine Begründung, Mahnung und Sonstiges werden nie freigegeben.</summary>
[Collection(nameof(SqlServer))]
public sealed class PrueffallTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    private async Task<string> PrueffallAsync(Action<JsonObject> aendern)
    {
        _system.Extraktion.Aendern = aendern;
        var id = (string)(await _system.EinreichenAsync(("rechnung.pdf", Aufbau.Pdf("rechnung")))).Single()!["id"]!;
        Assert.Equal("Prüffall", (string)(await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen"))["zustand"]!);
        return id;
    }

    private static void UnbekannterLieferant(JsonObject r) => r["kopfdaten"]!["lieferant"]!["name"] = "Neue Lieferanten GmbH";

    private Task<HttpResponseMessage> FreigebenAsync(string id) => _system.Kern.PostAsync($"/api/vorgaenge/{id}/freigabe", null);

    private Task<HttpResponseMessage> AblehnenAsync(string id, string? begruendung) =>
        _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{id}/ablehnung", new { begruendung });

    private async Task<JsonArray> BuchungenAsync() => (await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!;

    private static IEnumerable<string> Arten(JsonObject vorgang) => vorgang["ereignisse"]!.AsArray().Select(e => (string)e!["art"]!);

    [Fact]
    public async Task Freigegebener_Prueffall_wird_gebucht()
    {
        var id = await PrueffallAsync(UnbekannterLieferant);

        (await FreigebenAsync(id)).EnsureSuccessStatusCode();
        var vorgang = await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Equal(["Prüffall", "Freigegeben", "Gebucht"], Arten(vorgang).TakeLast(3));
        Assert.Equal("Neue Lieferanten GmbH", (string)Assert.Single(await BuchungenAsync())!["lieferant"]!);
    }

    [Theory]
    [InlineData("Mahnung")]
    [InlineData("Sonstiges")]
    public async Task Mahnung_und_Sonstiges_lassen_sich_nicht_freigeben(string dokumenttyp)
    {
        var id = await PrueffallAsync(r => r["dokumenttyp"] = dokumenttyp);

        var antwort = await FreigebenAsync(id);

        Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
        Assert.Equal("Prüffall", (string)(await _system.Kern.GetFromJsonAsync<JsonObject>($"/api/vorgaenge/{id}"))!["zustand"]!);
        Assert.Empty(await BuchungenAsync());
    }

    [Fact]
    public async Task Nur_ein_Prueffall_laesst_sich_freigeben()
    {
        var id = (string)(await _system.EinreichenAsync(("rechnung.pdf", Aufbau.Pdf("rechnung")))).Single()!["id"]!;
        await _system.WarteAufAsync(id, "Gebucht");

        Assert.Equal(HttpStatusCode.Conflict, (await FreigebenAsync(id)).StatusCode);
        var unbekannt = await FreigebenAsync(Guid.NewGuid().ToString());
        Assert.True(unbekannt.StatusCode == HttpStatusCode.NotFound, await unbekannt.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ein_fehlgeschlagener_Vorgang_laesst_sich_nicht_an_den_Regeln_vorbei_freigeben()
    {
        _system.ErpEinstellen("Stoerung:Fehlerquote", "1");
        var id = (string)(await _system.EinreichenAsync(("rechnung.pdf", Aufbau.Pdf("rechnung")))).Single()!["id"]!;
        await _system.WarteAufAsync(id, "Fehlgeschlagen");
        _system.ErpEinstellen("Stoerung:Fehlerquote", "0");

        Assert.Equal(HttpStatusCode.Conflict, (await FreigebenAsync(id)).StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Ablehnen_verlangt_eine_Begruendung(string? begruendung)
    {
        var id = await PrueffallAsync(UnbekannterLieferant);

        Assert.Equal(HttpStatusCode.BadRequest, (await AblehnenAsync(id, begruendung)).StatusCode);
        Assert.Equal("Prüffall", (string)(await _system.Kern.GetFromJsonAsync<JsonObject>($"/api/vorgaenge/{id}"))!["zustand"]!);
    }

    [Fact]
    public async Task Abgelehnter_Prueffall_wird_nicht_gebucht_und_die_Begruendung_steht_im_Audit_Trail()
    {
        var id = await PrueffallAsync(r => r["dokumenttyp"] = "Mahnung");

        (await AblehnenAsync(id, "Mahnung erledigt, Rechnung ist bezahlt.")).EnsureSuccessStatusCode();

        var vorgang = (await _system.Kern.GetFromJsonAsync<JsonObject>($"/api/vorgaenge/{id}"))!;
        Assert.Equal("Abgelehnt", (string)vorgang["zustand"]!);
        var abgelehnt = vorgang["ereignisse"]!.AsArray().Last()!;
        Assert.Equal("Abgelehnt", (string)abgelehnt["art"]!);
        Assert.Equal("Mahnung erledigt, Rechnung ist bezahlt.", (string)abgelehnt["daten"]!["begruendung"]!);
        Assert.Empty(await BuchungenAsync());
    }

    [Fact]
    public async Task Pruefoberflaeche_zeigt_Liste_Detail_Original_und_Audit_Trail()
    {
        var id = await PrueffallAsync(r => r["kopfdaten"]!["iban"] = "DE02120300000000202051");  // IBAN eines anderen Lieferanten

        var liste = WebUtility.HtmlDecode(await _system.Kern.GetStringAsync("/pruefung"));
        Assert.Contains("rechnung.pdf", liste);
        Assert.Contains($"/pruefung/{id}", liste);

        var detail = WebUtility.HtmlDecode(await _system.Kern.GetStringAsync($"/pruefung/{id}"));
        Assert.Contains("Betrugsverdacht", detail);
        Assert.Contains("DE02120300000000202051", detail);
        Assert.Contains("verstoss", detail);  // das Feld ist rot markiert
        Assert.Contains($"/api/vorgaenge/{id}/original", detail);

        var original = await _system.Kern.GetAsync($"/api/vorgaenge/{id}/original");
        Assert.Equal("application/pdf", original.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Aufbau.Pdf("rechnung"), await original.Content.ReadAsByteArrayAsync());

        var audit = WebUtility.HtmlDecode(await _system.Kern.GetStringAsync($"/vorgaenge/{id}"));
        Assert.Contains("Eingegangen", audit);
        Assert.Contains("Prüffall", audit);
    }
}

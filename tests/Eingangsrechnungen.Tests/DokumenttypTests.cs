using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Dokumenttypen: Rechnung und Gutschrift werden gebucht, Mahnung und Sonstiges werden immer Prüffall.</summary>
[Collection(nameof(SqlServer))]
public sealed class DokumenttypTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    private async Task<JsonObject> VerarbeitenAsync(Action<JsonObject> aendern, string inhalt)
    {
        _system.Extraktion.Aendern = aendern;
        var id = (string)(await _system.EinreichenAsync(("dokument.pdf", Aufbau.Pdf(inhalt)))).Single()!["id"]!;
        return await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");
    }

    private async Task<JsonArray> BuchungenAsync() => (await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!;

    /// <summary>Mahnung wie vom Generator: ohne Positionen und Steuerzeilen, Rechnungsnummer der gemahnten Rechnung.</summary>
    private static void Mahnung(JsonObject rechnung, string? gemahnteNummer)
    {
        rechnung["dokumenttyp"] = "Mahnung";
        rechnung["positionen"] = new JsonArray();
        rechnung["kopfdaten"]!["steuern"] = new JsonArray();
        rechnung["kopfdaten"]!["bestellnummer"] = null;
        rechnung["kopfdaten"]!["rechnungsnummer"] = gemahnteNummer;
    }

    [Theory]
    [InlineData("Rechnung")]
    [InlineData("Gutschrift")]
    public async Task Rechnung_und_Gutschrift_werden_mit_ihrem_Dokumenttyp_gebucht(string typ)
    {
        var vorgang = await VerarbeitenAsync(r => r["dokumenttyp"] = typ, typ);

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        var buchung = Assert.Single(await BuchungenAsync())!;
        Assert.Equal(typ, (string)buchung["dokumenttyp"]!);
    }

    [Fact]
    public async Task Mahnung_zu_gebuchter_Rechnung_wird_Prueffall_mit_Hinweis_gebucht()
    {
        await VerarbeitenAsync(r => r["kopfdaten"]!["rechnungsnummer"] = "RE-1001", "rechnung");

        // Lieferantenname anders ausgelesen als bei der Rechnung: der Abgleich findet sie trotzdem.
        var vorgang = await VerarbeitenAsync(r =>
        {
            Mahnung(r, "RE-1001");
            r["kopfdaten"]!["lieferant"]!["name"] = "MUSTER  Bürobedarf GmbH";
        }, "mahnung");

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        var grund = Assert.Single(vorgang["pruefgruende"]!.AsArray())!;
        Assert.Equal("mahnung", (string)grund["kennung"]!);
        Assert.Contains("bereits gebucht", (string)grund["meldung"]!);
        Assert.Single(await BuchungenAsync());
    }

    [Fact]
    public async Task Mahnung_zu_nicht_gebuchter_Rechnung_wird_Prueffall_mit_Hinweis_nicht_gebucht()
    {
        var vorgang = await VerarbeitenAsync(r => Mahnung(r, "RE-4711"), "mahnung");

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        var grund = Assert.Single(vorgang["pruefgruende"]!.AsArray())!;
        Assert.Equal("mahnung", (string)grund["kennung"]!);
        Assert.Contains("nicht gebucht", (string)grund["meldung"]!);
        Assert.Empty(await BuchungenAsync());
        Assert.Empty(_system.Extraktion.Abschreibanfragen);
    }

    [Fact]
    public async Task Mahnung_ohne_Rechnungsnummer_wird_Prueffall_mit_Hinweis_nicht_feststellbar()
    {
        var vorgang = await VerarbeitenAsync(r => Mahnung(r, null), "mahnung");

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        var grund = Assert.Single(vorgang["pruefgruende"]!.AsArray())!;
        Assert.Equal("mahnung", (string)grund["kennung"]!);
        Assert.Contains("nicht feststellen", (string)grund["meldung"]!);
    }

    [Fact]
    public async Task Sonstiges_wird_Prueffall_kein_Rechnungsdokument()
    {
        var vorgang = await VerarbeitenAsync(r =>
        {
            r["dokumenttyp"] = "Sonstiges";
            r["kopfdaten"]!["bruttobetrag"] = null;  // Lieferschein: ohne Beträge
        }, "lieferschein");

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        var grund = Assert.Single(vorgang["pruefgruende"]!.AsArray())!;
        Assert.Equal("kein_rechnungsdokument", (string)grund["kennung"]!);
        Assert.Contains("kein Rechnungsdokument", (string)grund["meldung"]!);
        Assert.Empty(_system.Extraktion.Abschreibanfragen);
        Assert.Empty(await BuchungenAsync());
    }
}

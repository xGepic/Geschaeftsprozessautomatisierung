using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

[Collection(nameof(SqlServer))]
public sealed class VorgangTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    [Fact]
    public async Task Hochgeladene_Eingangsrechnung_wird_ausgelesen_und_mit_Vorgangs_Id_als_Idempotenz_Key_gebucht()
    {
        var pdf = Aufbau.Pdf("rechnung 1");

        var eingereicht = await _system.EinreichenAsync(("rechnung.pdf", pdf));

        var id = (string)eingereicht.Single()!["id"]!;
        var vorgang = await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");
        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Null(vorgang["pruefgruende"]);
        Assert.False((bool)vorgang["betrugsverdacht"]!);
        Assert.Equal(["Eingegangen", "Ausgelesen", "Gebucht"], vorgang["ereignisse"]!.AsArray().Select(e => (string)e!["art"]!));

        var anfrage = Assert.Single(_system.Extraktion.Anfragen);
        Assert.Equal("/auslesen", anfrage.Pfad);
        Assert.Equal("vision", anfrage.Pipeline);
        Assert.Equal("qwen3.5:4b", anfrage.Modell);
        Assert.Equal(pdf, anfrage.Dokument);

        var buchung = Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
        Assert.Equal(id, (string)buchung!["idempotenzKey"]!);
        Assert.Equal("RE-1", (string)buchung["rechnungsnummer"]!);
        Assert.Equal((string)buchung["buchungsnummer"]!, (string)vorgang["buchungsnummer"]!);
    }

    [Fact]
    public async Task Dieselbe_Datei_erneut_hochgeladen_verweist_auf_den_bestehenden_Vorgang()
    {
        var pdf = Aufbau.Pdf("rechnung 2");
        var erster = (string)(await _system.EinreichenAsync(("a.pdf", pdf))).Single()!["id"]!;
        await _system.WarteAufAsync(erster, "Gebucht");

        var zweiter = (await _system.EinreichenAsync(("kopie.pdf", pdf))).Single()!;

        Assert.Equal(erster, (string)zweiter["id"]!);
        Assert.True((bool)zweiter["bestehend"]!);
        Assert.Single(_system.Extraktion.Anfragen);
        Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
        Assert.Single((await _system.Kern.GetFromJsonAsync<JsonArray>("/api/vorgaenge"))!);
    }

    [Fact]
    public async Task Im_Zielsystem_bereits_gebuchte_Eingangsrechnung_wird_zum_Prueffall()
    {
        // Zwei verschiedene Dateien (z. B. zweiter Scan), aber dieselbe Rechnung desselben Lieferanten
        var erster = (string)(await _system.EinreichenAsync(("original.pdf", Aufbau.Pdf("scan 1")))).Single()!["id"]!;
        await _system.WarteAufAsync(erster, "Gebucht");

        var zweiter = (string)(await _system.EinreichenAsync(("zweitscan.pdf", Aufbau.Pdf("scan 2")))).Single()!["id"]!;
        var vorgang = await _system.WarteAufAsync(zweiter, "Gebucht", "Prüffall");

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Contains("bereits gebucht", (string)vorgang["pruefgruende"]![0]!["meldung"]!);
        Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
    }

    [Fact]
    public async Task Mehrere_Dateien_in_einem_Upload_ergeben_je_einen_Vorgang()
    {
        _system.Extraktion.Rechnungsnummer = dokument => System.Text.Encoding.UTF8.GetString(dokument);

        var eingereicht = await _system.EinreichenAsync(("1.pdf", Aufbau.Pdf("A")), ("2.pdf", Aufbau.Pdf("B")));

        Assert.Equal(2, eingereicht.Count);
        foreach (var v in eingereicht)
            await _system.WarteAufAsync((string)v!["id"]!, "Gebucht");
        Assert.Equal(2, (await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!.Count);
    }
}

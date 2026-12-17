using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Prüffall korrigieren: Die Regeln laufen erneut, gebucht wird die Korrektur, der Audit-Trail hält alte und neue Werte.</summary>
[Collection(nameof(SqlServer))]
public sealed class KorrekturTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    /// <summary>Bruttobetrag 118 statt 119 verletzt die Summenregel; auch das große Modell liest so.</summary>
    private async Task<string> FalscheSummeAsync()
    {
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["bruttobetrag"] = 118.0;
        var id = (string)(await _system.EinreichenAsync(("rechnung.pdf", Aufbau.Pdf("rechnung")))).Single()!["id"]!;
        Assert.Equal("Prüffall", (string)(await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen"))["zustand"]!);
        return id;
    }

    private static JsonObject MitBrutto(decimal brutto)
    {
        var rechnung = ExtraktionsAttrappe.Rechnung("RE-1");
        rechnung["kopfdaten"]!["bruttobetrag"] = brutto;
        return rechnung;
    }

    private async Task<JsonArray> VerstoesseAsync(string id, JsonObject rechnung)
    {
        var antwort = await _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{id}/korrektur/pruefung", new { rechnung });
        Assert.True(antwort.IsSuccessStatusCode, await antwort.Content.ReadAsStringAsync());
        return (await antwort.Content.ReadFromJsonAsync<JsonObject>())!["verstoesse"]!.AsArray();
    }

    private Task<HttpResponseMessage> KorrigierenAsync(string id, JsonObject rechnung, double? bearbeitungszeitSekunden = null) =>
        _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{id}/korrektur", new { rechnung, bearbeitungszeitSekunden });

    private async Task<JsonObject> VorgangAsync(string id) => (await _system.Kern.GetFromJsonAsync<JsonObject>($"/api/vorgaenge/{id}"))!;

    [Fact]
    public async Task Die_Regeln_laufen_auf_der_Korrektur_erneut()
    {
        var id = await FalscheSummeAsync();

        Assert.Empty(await VerstoesseAsync(id, MitBrutto(119)));
        Assert.Equal(["summe"], (await VerstoesseAsync(id, MitBrutto(117))).Select(v => (string)v!["kennung"]!));
        Assert.Equal("Prüffall", (string)(await VorgangAsync(id))["zustand"]!);  // die Vorschau ändert nichts
    }

    [Fact]
    public async Task Gebucht_wird_die_Korrektur_und_der_Audit_Trail_haelt_alten_und_neuen_Wert()
    {
        var id = await FalscheSummeAsync();

        (await KorrigierenAsync(id, MitBrutto(119), bearbeitungszeitSekunden: 42.5)).EnsureSuccessStatusCode();
        var vorgang = await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        var buchung = Assert.Single((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!)!;
        Assert.Equal(119m, (decimal)buchung["bruttobetrag"]!);
        var ereignisse = vorgang["ereignisse"]!.AsArray();
        var korrigiert = ereignisse.Single(e => (string)e!["art"]! == "Korrigiert")!["daten"]!;
        var aenderung = Assert.Single(korrigiert["aenderungen"]!.AsArray())!;
        Assert.Equal("/kopfdaten/bruttobetrag", (string)aenderung["feld"]!);
        Assert.Equal(118m, (decimal)aenderung["vorher"]!);
        Assert.Equal(119m, (decimal)aenderung["nachher"]!);
        Assert.Empty(korrigiert["verstoesse"]!.AsArray());
        Assert.Equal(42.5, (double)ereignisse.Single(e => (string)e!["art"]! == "Freigegeben")!["daten"]!["bearbeitungszeit_s"]!);
    }

    [Fact]
    public async Task Bleibt_nach_der_Korrektur_ein_Verstoss_steht_er_im_Audit_Trail_und_gebucht_wird_trotzdem()
    {
        var id = await FalscheSummeAsync();

        (await KorrigierenAsync(id, MitBrutto(117))).EnsureSuccessStatusCode();
        var vorgang = await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        var korrigiert = vorgang["ereignisse"]!.AsArray().Single(e => (string)e!["art"]! == "Korrigiert")!["daten"]!;
        Assert.Equal(["summe"], korrigiert["verstoesse"]!.AsArray().Select(v => (string)v!));
        Assert.Equal("vision", (string)korrigiert["pipeline"]!);
    }

    [Fact]
    public async Task Eine_Korrektur_ausserhalb_des_Rechnungsschemas_wird_abgewiesen()
    {
        var id = await FalscheSummeAsync();
        var kaputt = MitBrutto(119);
        kaputt["kopfdaten"]!["bruttobetrag"] = "hundertneunzehn";

        Assert.Equal(HttpStatusCode.BadRequest, (await KorrigierenAsync(id, kaputt)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await KorrigierenAsync(id, MitBrutto(119), bearbeitungszeitSekunden: -1)).StatusCode);
        Assert.Equal("Prüffall", (string)(await VorgangAsync(id))["zustand"]!);
    }

    [Fact]
    public async Task Ablehnen_speichert_die_Bearbeitungszeit()
    {
        var id = await FalscheSummeAsync();

        (await _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{id}/ablehnung",
            new { begruendung = "Lieferant schickt eine neue Rechnung.", bearbeitungszeitSekunden = 30 })).EnsureSuccessStatusCode();

        var abgelehnt = (await VorgangAsync(id))["ereignisse"]!.AsArray().Last()!["daten"]!;
        Assert.Equal(30, (double)abgelehnt["bearbeitungszeit_s"]!);
    }

    [Fact]
    public async Task Detailseite_markiert_unsichere_Felder_und_zeigt_im_OCR_Pfad_die_Seitenbilder()
    {
        _system.Extraktion.GenutztePipeline = "ocr";
        _system.Extraktion.Wahrscheinlichkeit = (_, zeiger) => zeiger == "/kopfdaten/iban" ? 0.5 : 0.99;
        var id = await FalscheSummeAsync();

        var detail = System.Net.WebUtility.HtmlDecode(await _system.Kern.GetStringAsync($"/pruefung/{id}"));

        Assert.Matches(@"class=""feld unsicher""[^>]*>\s*<label for=""feld-kopfdaten-iban""", detail);
        Assert.Contains(ExtraktionsAttrappe.Seitenbild, detail);
    }
}

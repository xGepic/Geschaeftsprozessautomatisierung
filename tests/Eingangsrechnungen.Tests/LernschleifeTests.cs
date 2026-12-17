using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Lernschleife: Korrekturen sind abfragbar, gehen als Few-Shot-Beispiele an den Extraktionsdienst und bilden das Korrektur-Testset.</summary>
[Collection(nameof(SqlServer))]
public sealed class LernschleifeTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        return _system.InitializeAsync();
    }

    public Task DisposeAsync() => _system.DisposeAsync();

    /// <summary>Bruttobetrag 118 statt 119: Prüffall; der Sachbearbeiter korrigiert auf 119.</summary>
    private async Task<string> KorrigiertAsync(string rechnungsnummer)
    {
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["bruttobetrag"] = 118.0;
        var id = await EinreichenAsync(rechnungsnummer, "Prüffall");
        _system.Extraktion.Aendern = _ => { };
        var korrektur = ExtraktionsAttrappe.Rechnung(rechnungsnummer);
        (await _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{id}/korrektur", new { rechnung = korrektur })).EnsureSuccessStatusCode();
        await _system.WarteAufAsync(id, "Gebucht", "Fehlgeschlagen");
        return id;
    }

    private async Task<string> EinreichenAsync(string rechnungsnummer, string erwartet)
    {
        var id = (string)(await _system.EinreichenAsync(($"{rechnungsnummer}.pdf", Aufbau.Pdf(rechnungsnummer)))).Single()!["id"]!;
        Assert.Equal(erwartet, (string)(await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen"))["zustand"]!);
        return id;
    }

    private List<ExtraktionsAttrappe.Anfrage> AnfragenZu(string rechnungsnummer) =>
        [.. _system.Extraktion.Anfragen.Where(a => Aufbau.Text(a.Dokument) == rechnungsnummer)];

    [Fact]
    public async Task Jede_Korrektur_ist_mit_Lieferant_alten_und_neuen_Werten_Pipeline_und_Modell_abfragbar()
    {
        var id = await KorrigiertAsync("RE-1");

        var korrektur = Assert.Single((await _system.Kern.GetFromJsonAsync<JsonArray>("/api/korrekturen"))!)!;

        Assert.Equal(id, (string)korrektur["vorgangId"]!);
        Assert.Equal("Muster Bürobedarf GmbH", (string)korrektur["lieferant"]!);
        Assert.Equal(118m, (decimal)korrektur["ausgelesen"]!["kopfdaten"]!["bruttobetrag"]!);
        Assert.Equal(119m, (decimal)korrektur["korrigiert"]!["kopfdaten"]!["bruttobetrag"]!);
        Assert.Equal("vision", (string)korrektur["pipeline"]!);
        Assert.Equal("qwen3.6:27b", (string)korrektur["modell"]!);  // die Summenregel hat eskaliert
        Assert.Equal("/kopfdaten/bruttobetrag", (string)korrektur["aenderungen"]![0]!["feld"]!);
    }

    [Fact]
    public async Task Die_naechste_Rechnung_desselben_Lieferanten_wird_mit_den_zwei_juengsten_Korrekturen_erneut_ausgelesen()
    {
        await KorrigiertAsync("RE-1");
        var zweite = await KorrigiertAsync("RE-2");
        var dritte = await KorrigiertAsync("RE-3");

        var id = await EinreichenAsync("RE-4", "Gebucht");

        // Vor dem ersten Auslesen ist der Lieferant unbekannt: ohne Beispiele. Danach mit den beiden jüngsten Korrekturen, die jüngste zuerst.
        var anfragen = AnfragenZu("RE-4");
        Assert.Equal(2, anfragen.Count);
        Assert.Empty(anfragen[0].Beispiele);
        var beispiele = anfragen[1].Beispiele;
        Assert.Equal(["RE-3", "RE-2"], beispiele.Select(b => (string)b!["felder"]!["kopfdaten"]!["rechnungsnummer"]!));
        Assert.All(beispiele, b => Assert.Equal(119m, (decimal)b!["felder"]!["kopfdaten"]!["bruttobetrag"]!));
        // Das Original geht mit, als Text oder Bild macht es der Dienst passend zur Pipeline.
        Assert.Equal("data:application/pdf;base64," + Convert.ToBase64String(Aufbau.Pdf("RE-3")), (string)beispiele[0]!["dokument"]!);
        var ausgelesen = (await _system.Kern.GetFromJsonAsync<JsonObject>($"/api/vorgaenge/{id}"))!["ereignisse"]!.AsArray()
            .Single(e => (string)e!["art"]! == "Ausgelesen")!["daten"]!;
        Assert.Equal([dritte, zweite], ausgelesen["beispiele"]!.AsArray().Select(b => (string)b!));
    }

    [Fact]
    public async Task Ohne_Korrekturen_des_Lieferanten_wird_nur_einmal_ohne_Beispiele_ausgelesen()
    {
        await KorrigiertAsync("RE-1");
        _system.Extraktion.Aendern = r =>
        {
            r["kopfdaten"]!["lieferant"]!["name"] = "Andere Handels GmbH";
            r["kopfdaten"]!["ust_idnr"] = "DE136695976";
            r["kopfdaten"]!["iban"] = "DE02120300000000202051";
            r["kopfdaten"]!["bestellnummer"] = "B-9000";
        };

        await EinreichenAsync("RE-9", "Gebucht");

        Assert.Empty(Assert.Single(AnfragenZu("RE-9")).Beispiele);
    }

    [Fact]
    public async Task Auch_die_Eskalation_bekommt_die_Beispiele()
    {
        await KorrigiertAsync("RE-1");
        _system.Extraktion.Wahrscheinlichkeit = (modell, _) => modell == "qwen3.5:4b" ? 0.5 : 0.99;

        await EinreichenAsync("RE-5", "Gebucht");

        Assert.Equal([("qwen3.5:4b", 0), ("qwen3.5:4b", 1), ("qwen3.6:27b", 1)],
            AnfragenZu("RE-5").Select(a => (a.Modell, a.Beispiele.Count)));
    }

    [Fact]
    public async Task Korrigierte_Vorgaenge_bilden_das_Korrektur_Testset_mit_den_korrigierten_Werten_als_Ground_Truth()
    {
        var id = await KorrigiertAsync("RE-1");
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["bruttobetrag"] = 118.0;  // das Modell liest wieder falsch

        var lauf = await _system.LaufAsync(new { korrekturen = true });

        var dokument = Assert.Single(lauf["dokumente"]!.AsArray())!;
        Assert.Equal(id, (string)dokument["dokument"]!);
        Assert.Contains("/kopfdaten/bruttobetrag", dokument["falscheFelder"]!.AsArray().Select(f => (string)f!));
        Assert.Equal(0.0, (double)lauf["kennzahlen"]!["felder"]!["/kopfdaten/bruttobetrag"]!["recall"]!);
        // Beispiele kommen nur aus Korrekturen desselben Laufs: Das eigene Dokument ist nie sein Beispiel.
        Assert.All(_system.Extraktion.Anfragen.Skip(2), a => Assert.Empty(a.Beispiele));
    }
}

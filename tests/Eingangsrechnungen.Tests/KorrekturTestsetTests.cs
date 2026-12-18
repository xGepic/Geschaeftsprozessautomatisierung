using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Korrekturen bilden das Korrektur-Testset; als Beispiele gehen sie an kein Modell (ADR 0003).</summary>
[Collection(nameof(SqlServer))]
public sealed class KorrekturTestsetTests(SqlServer sql) : IAsyncLifetime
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
        var id = (string)(await _system.EinreichenAsync(($"{rechnungsnummer}.pdf", Aufbau.Pdf(rechnungsnummer)))).Single()!["id"]!;
        Assert.Equal("Prüffall", (string)(await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen"))["zustand"]!);
        _system.Extraktion.Aendern = _ => { };
        var korrektur = ExtraktionsAttrappe.Rechnung(rechnungsnummer);
        (await _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{id}/korrektur", new { rechnung = korrektur })).EnsureSuccessStatusCode();
        await _system.WarteAufAsync(id, "Gebucht", "Fehlgeschlagen");
        return id;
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
    }
}

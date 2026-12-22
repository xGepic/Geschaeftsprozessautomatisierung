using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Dashboard: Vorher-Nachher auf Grundlage eines Evaluationslaufs und der gemessenen Prüfminuten.</summary>
[Collection(nameof(SqlServer))]
public sealed class DashboardTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    /// <summary>Ein Prüffall im Betrieb (Summe falsch), den der Sachbearbeiter in der gegebenen Zeit entscheidet.</summary>
    private async Task PrueffallBearbeitetAsync(string rechnungsnummer, double sekunden, bool freigeben)
    {
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["bruttobetrag"] = 118.0;
        var id = (string)(await _system.EinreichenAsync(($"{rechnungsnummer}.pdf", Aufbau.Pdf(rechnungsnummer)))).Single()!["id"]!;
        await _system.WarteAufAsync(id, "Prüffall");
        var antwort = freigeben
            ? await _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{id}/freigabe", new { bearbeitungszeitSekunden = sekunden })
            : await _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{id}/ablehnung", new { begruendung = "falsch", bearbeitungszeitSekunden = sekunden });
        antwort.EnsureSuccessStatusCode();
        _system.Extraktion.Aendern = _ => { };
    }

    [Fact]
    public async Task Ohne_Evaluationslauf_zeigt_das_Dashboard_einen_Hinweis_statt_abzustuerzen()
    {
        var seite = System.Net.WebUtility.HtmlDecode(await _system.Kern.GetStringAsync("/dashboard"));

        Assert.Contains("Noch kein Evaluationslauf", seite);
    }

    [Fact]
    public async Task Kosten_nachher_aus_Prueffallanteil_Pruefminuten_GPU_Sekunden_und_Tokens()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        await PrueffallBearbeitetAsync("B-1", 120, freigeben: true);
        await PrueffallBearbeitetAsync("B-2", 240, freigeben: false);
        _system.Extraktion.Aendern = r =>
        {
            if ((string)r["kopfdaten"]!["rechnungsnummer"]! == "RE-2") r["kopfdaten"]!["lieferant"]!["name"] = "Unbekannt GmbH";
        };
        var ordner = _system.Datensatz("dashboard",
            ("doc-0001", "RE-1", Aufbau.GroundTruth("doc-0001", "RE-1")),
            ("doc-0002", "RE-2", Aufbau.GroundTruth("doc-0002", "RE-2", "Prüffall", "lieferant_unbekannt")));
        var lauf = await _system.LaufAsync(new { ordner, bezeichnung = "Messlauf" });

        var seite = System.Net.WebUtility.HtmlDecode(await _system.Kern.GetStringAsync($"/dashboard?lauf={lauf["id"]}"));

        // Hälfte Prüffälle × 3 min (Mittel aus 2 und 4 min) × 45 €/h = 1,13 €, Spanne 2 min × 40 €/h bis 4 min × 60 €/h;
        // dazu Klärung 18 % × 20 min × 45 €/h = 2,70 €, Spanne 11 % × 15 min × 40 €/h bis 20 % × 45 min × 60 €/h.
        Assert.Contains("3,83 €", seite);
        Assert.Contains("1,77–11,00 €", seite);
        // Ø 14,6 GPU-Sekunden (7,1 Auslesen je Vorgang, 15 Bildabgleich nur bei RE-1) × 450 W × 0,30 €/kWh;
        // Cloud: 2.159 Eingabe- und 450 Ausgabetokens zum Listenpreis.
        Assert.Contains("0,0005 €", seite);
        Assert.Contains("0,0004 $", seite);
        Assert.Contains("2 selbst bearbeiteten Prüffällen", seite);
        Assert.Contains("US-Benchmark", seite);
        Assert.Contains("Ardent Partners", seite);
    }
}

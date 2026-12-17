using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Kalibrierung: Schwellwert je Modell mit höchstens 1 % falschen Feldern in der Dunkelverarbeitung bei höchster Automatisierungsquote.</summary>
[Collection(nameof(SqlServer))]
public sealed class KalibrierungTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    [Fact]
    public async Task Der_Schwellwert_ist_der_niedrigste_mit_hoechstens_einem_Prozent_falscher_Felder()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        // Confidence je Dokument; RE-5 hat einen fachlichen Verstoß und wird nie dunkel verarbeitet.
        var confidence = new Dictionary<string, double> { ["RE-1"] = 0.99, ["RE-2"] = 0.95, ["RE-3"] = 0.90, ["RE-4"] = 0.80, ["RE-5"] = 0.99 };
        _system.Extraktion.WahrscheinlichkeitJeDokument = (dokument, _, _) => confidence[Aufbau.Text(dokument)];
        _system.Extraktion.Aendern = r =>
        {
            if ((string)r["kopfdaten"]!["rechnungsnummer"]! == "RE-5") r["kopfdaten"]!["lieferant"]!["name"] = "Unbekannt GmbH";
        };
        // RE-3 (0,90) hat zwei falsche Felder, RE-4 (0,80) eines: Erst ohne beide bleibt die Dunkelverarbeitung unter 1 %.
        var dritte = Aufbau.GroundTruth("doc-0003", "RE-3");
        dritte["rechnung"]!["kopfdaten"]!["rechnungsdatum"] = "2026-11-01";
        dritte["rechnung"]!["kopfdaten"]!["faelligkeitsdatum"] = "2026-12-01";
        var vierte = Aufbau.GroundTruth("doc-0004", "RE-4");
        vierte["rechnung"]!["kopfdaten"]!["iban"] = "DE02120300000000202051";
        (string, string, JsonObject?)[] wahrheiten =
        [
            ("doc-0001", "RE-1", Aufbau.GroundTruth("doc-0001", "RE-1")), ("doc-0002", "RE-2", Aufbau.GroundTruth("doc-0002", "RE-2")),
            ("doc-0003", "RE-3", dritte), ("doc-0004", "RE-4", vierte),
            ("doc-0005", "RE-5", Aufbau.GroundTruth("doc-0005", "RE-5", "Prüffall", "lieferant_unbekannt")),
        ];
        foreach (var (_, _, wahrheit) in wahrheiten) wahrheit!["teil"] = "kalibrierung";
        var ordner = _system.Datensatz("kalibrierung", wahrheiten);
        var lauf = await _system.LaufAsync(new { ordner, ohneEskalation = true });
        var id = (string)lauf["id"]!;

        var antwort = await _system.Kern.PostAsync($"/api/laeufe/{id}/kalibrierung", null);

        Assert.True(antwort.IsSuccessStatusCode, await antwort.Content.ReadAsStringAsync());
        var kalibrierung = (await _system.Kern.GetFromJsonAsync<JsonObject>($"/api/laeufe/{id}"))!["kalibrierung"]!;
        Assert.Equal("qwen3.5:4b", (string)kalibrierung["modell"]!);
        Assert.Equal(0.9, (double)kalibrierung["schwellwert"]!);  // Dunkelverarbeitung nur über dem Schwellwert: 0,99 und 0,95
        Assert.Equal(0.4, (double)kalibrierung["automatisierungsquote"]!);
        Assert.Equal(0.0, (double)kalibrierung["feldfehlerquote"]!);
        Assert.Equal(0.01, (double)kalibrierung["ziel"]!);
    }

    [Fact]
    public async Task Ein_Lauf_auf_dem_Testteil_laesst_sich_nicht_kalibrieren()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        var ordner = _system.Datensatz("testteil", ("doc-0001", "RE-1", Aufbau.GroundTruth("doc-0001", "RE-1")));
        var id = (string)(await _system.LaufAsync(new { ordner, ohneEskalation = true }))["id"]!;

        var antwort = await _system.Kern.PostAsync($"/api/laeufe/{id}/kalibrierung", null);

        Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
    }

    [Fact]
    public async Task Ein_Lauf_mit_Eskalation_laesst_sich_nicht_kalibrieren()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        var ordner = _system.Datensatz("mit-eskalation", ("doc-0001", "RE-1", Aufbau.GroundTruth("doc-0001", "RE-1")));
        var id = (string)(await _system.LaufAsync(new { ordner }))["id"]!;

        var antwort = await _system.Kern.PostAsync($"/api/laeufe/{id}/kalibrierung", null);

        Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
    }
}

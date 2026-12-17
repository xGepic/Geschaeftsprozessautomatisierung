using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Lerneffekt: Precision und Recall je Lieferant vor und nach seiner ersten Korrektur, im selben Evaluationslauf.</summary>
[Collection(nameof(SqlServer))]
public sealed class LerneffektTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    [Fact]
    public async Task Nach_der_ersten_Korrektur_liest_das_Modell_die_Rechnungen_desselben_Lieferanten_richtig()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        // Das schwierige Layout: Ohne Beispiel liest das Modell den Bruttobetrag falsch, mit Beispiel richtig.
        _system.Extraktion.AendernJeAnfrage = (anfrage, r) =>
        {
            if (anfrage.Beispiele.Count == 0) r["kopfdaten"]!["bruttobetrag"] = 118.0;
        };
        var vorher = _system.Datensatz("lerneffekt-1",
            ("doc-0001", "RE-1", Aufbau.GroundTruth("doc-0001", "RE-1")), ("doc-0002", "RE-2", Aufbau.GroundTruth("doc-0002", "RE-2")));
        var nachher = _system.Datensatz("lerneffekt-2",
            ("doc-0003", "RE-3", Aufbau.GroundTruth("doc-0003", "RE-3")), ("doc-0004", "RE-4", Aufbau.GroundTruth("doc-0004", "RE-4")));
        var lauf = await _system.LaufAsync(new { ordner = vorher, ohneEskalation = true });
        var id = (string)lauf["id"]!;

        // Der Sachbearbeiter korrigiert den ersten Prüffall, danach kommen weitere Rechnungen in denselben Lauf.
        var erste = (string)lauf["dokumente"]!.AsArray().Single(d => (string)d!["dokument"]! == "doc-0001")!["vorgangId"]!;
        (await _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{erste}/korrektur", new { rechnung = ExtraktionsAttrappe.Rechnung("RE-1") })).EnsureSuccessStatusCode();
        (await _system.Kern.PostAsJsonAsync($"/api/laeufe/{id}/dokumente", new { ordner = nachher })).EnsureSuccessStatusCode();
        lauf = await _system.LaufAbwartenAsync(id);

        var lieferant = Assert.Single(lauf["kennzahlen"]!["lerneffekt"]!["lieferanten"]!.AsArray())!;
        Assert.Equal("Muster Bürobedarf GmbH", (string)lieferant["lieferant"]!);
        Assert.Equal(2, (int)lieferant["vorher"]!["dokumente"]!);
        Assert.Equal(2, (int)lieferant["nachher"]!["dokumente"]!);
        Assert.True((double)lieferant["vorher"]!["precision"]! < 1.0);
        Assert.Equal(1.0, (double)lieferant["nachher"]!["precision"]!);
        Assert.Equal(1.0, (double)lieferant["nachher"]!["recall"]!);
        Assert.Equal(1.0, (double)lauf["kennzahlen"]!["lerneffekt"]!["gesamt"]!["nachher"]!["precision"]!);
    }
}

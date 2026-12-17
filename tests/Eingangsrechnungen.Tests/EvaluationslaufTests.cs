using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Evaluationslauf: Batch-Import eines Ordners mit Ground Truth, Vergleich mit dem Ergebnis, Kennzahlen.</summary>
[Collection(nameof(SqlServer))]
public sealed class EvaluationslaufTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    [Fact]
    public async Task Ein_Lauf_vergleicht_jedes_Dokument_mit_der_Ground_Truth_und_berechnet_die_Kennzahlen()
    {
        // Die Attrappe liest die Rechnungsnummer aus dem Dokument, sonst alles wie ExtraktionsAttrappe.Rechnung.
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        var richtig = Aufbau.GroundTruth("doc-0001", "RE-1");
        // Anders geschrieben, aber nach der Vereinheitlichung gleich: Leerzeichen, Groß-/Kleinschreibung, Datum, Betrag.
        richtig["rechnung"]!["kopfdaten"]!["iban"] = "DE89 3704 0044 0532 0130 00";
        richtig["rechnung"]!["kopfdaten"]!["lieferant"]!["name"] = "MUSTER Bürobedarf  GmbH";
        richtig["rechnung"]!["kopfdaten"]!["rechnungsdatum"] = "30.11.2026";
        richtig["rechnung"]!["kopfdaten"]!["bruttobetrag"] = 119;
        var falsch = Aufbau.GroundTruth("doc-0002", "RE-2");
        falsch["rechnung"]!["kopfdaten"]!["rechnungsdatum"] = "2026-11-29";  // die Attrappe liest 2026-11-30
        var ordner = _system.Datensatz("probe", ("doc-0001", "RE-1", richtig), ("doc-0002", "RE-2", falsch));

        var lauf = await _system.LaufAsync(new { ordner, bezeichnung = "Probe" });

        Assert.Equal("Probe", (string)lauf["bezeichnung"]!);
        Assert.Equal("auto", (string)lauf["konfiguration"]!["pipeline"]!);
        Assert.Equal(0.609, (double)lauf["konfiguration"]!["schwellwerte"]!["qwen3.5:4b"]!);  // aus appsettings.json (Ticket 17)
        Assert.Equal(Aufbau.Stichtag, (string)lauf["konfiguration"]!["stichtag"]!);
        var k = lauf["kennzahlen"]!;
        Assert.Equal(2, (int)k["dokumente"]!);
        Assert.Equal(1.0, (double)k["automatisierungsquote"]!);
        Assert.Equal(2, (int)k["verteilung"]!["dunkelverarbeitung"]!);
        var datum = k["felder"]!["/kopfdaten/rechnungsdatum"]!;
        Assert.Equal(0.5, (double)datum["precision"]!);
        Assert.Equal(0.5, (double)datum["recall"]!);
        Assert.Equal(1.0, (double)k["felder"]!["/kopfdaten/iban"]!["precision"]!);
        Assert.Equal(1.0, (double)k["felder"]!["/kopfdaten/lieferant/name"]!["recall"]!);
        Assert.Equal(1.0, (double)k["felder"]!["/kopfdaten/bruttobetrag"]!["precision"]!);
        Assert.Equal(1.0, (double)k["positionen"]!["/positionen/*/menge"]!["recall"]!);
        // Fehlerquote nachher: einer von zwei gebuchten Vorgängen hat ein falsches Feld.
        Assert.Equal(0.5, (double)k["fehlerquote"]!["vorgaenge"]!);
        Assert.Equal(0.5, (double)k["fehlerquote"]!["proFeld"]!["/kopfdaten/rechnungsdatum"]!);
        Assert.Equal(1.0, (double)k["ergebnisRichtig"]!);
        Assert.Equal(2 * 7.3, (double)k["messung"]!["laufzeitS"]!, 3);
        Assert.Equal(2 * 2159, (int)k["messung"]!["eingabetokens"]!);
        Assert.Equal("digest-qwen3.5:4b", (string)k["modelle"]!["qwen3.5:4b"]!);
        Assert.Equal("2.159.1", (string)k["versionen"]!["docling"]!);
        var dokument = lauf["dokumente"]!.AsArray().Single(d => (string)d!["dokument"]! == "doc-0002")!;
        Assert.Equal(["/kopfdaten/rechnungsdatum"], dokument["falscheFelder"]!.AsArray().Select(f => (string)f!));
    }

    [Fact]
    public async Task Steuerzeilen_in_anderer_Reihenfolge_und_ein_Leistungsdatum_ohne_Ende_sind_richtig_ausgelesen()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        _system.Extraktion.Aendern = r =>
        {
            r["kopfdaten"]!["steuern"] = JsonNode.Parse("""[{ "steuersatz": 7, "nettobetrag": 10.0, "steuerbetrag": 0.7 }, { "steuersatz": 19, "nettobetrag": 100.0, "steuerbetrag": 19.0 }]""");
            r["kopfdaten"]!["leistungszeitraum"]!["bis"] = null;  // gedruckt ist nur „Leistungsdatum“
        };
        var wahr = Aufbau.GroundTruth("doc-0001", "RE-1");
        wahr["rechnung"]!["kopfdaten"]!["steuern"] = JsonNode.Parse("""[{ "steuersatz": 19, "nettobetrag": 100.0, "steuerbetrag": 19.0 }, { "steuersatz": 7, "nettobetrag": 10.0, "steuerbetrag": 0.7 }]""");
        var ordner = _system.Datensatz("reihenfolge", ("doc-0001", "RE-1", wahr));

        var lauf = await _system.LaufAsync(new { ordner });

        Assert.Empty(lauf["dokumente"]![0]!["falscheFelder"]!.AsArray());
    }

    [Fact]
    public async Task Erwartete_und_tatsaechliche_Verstoesse_werden_ohne_die_Kennungen_des_Kerns_verglichen()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        // Unbekannter Lieferant: Prüffall, wie erwartet.
        _system.Extraktion.Aendern = r =>
        {
            if ((string)r["kopfdaten"]!["rechnungsnummer"]! == "RE-2") r["kopfdaten"]!["lieferant"]!["name"] = "Unbekannt GmbH";
            if ((string)r["kopfdaten"]!["rechnungsnummer"]! == "RE-3") r["dokumenttyp"] = "Sonstiges";
        };
        var unbekannt = Aufbau.GroundTruth("doc-0002", "RE-2", "Prüffall", "lieferant_unbekannt");
        unbekannt["rechnung"]!["kopfdaten"]!["lieferant"]!["name"] = "Unbekannt GmbH";
        var sonstiges = Aufbau.GroundTruth("doc-0003", "RE-3", "Prüffall");
        sonstiges["rechnung"]!["dokumenttyp"] = "Sonstiges";
        var ordner = _system.Datensatz("verstoesse",
            ("doc-0001", "RE-1", Aufbau.GroundTruth("doc-0001", "RE-1", "Prüffall", "bestellabweichung")),  // erwartet, aber nicht eingetreten
            ("doc-0002", "RE-2", unbekannt),
            ("doc-0003", "RE-3", sonstiges));  // kein_rechnungsdokument steht nicht in der Ground Truth

        var lauf = await _system.LaufAsync(new { ordner });

        var dokumente = lauf["dokumente"]!.AsArray().ToDictionary(d => (string)d!["dokument"]!);
        Assert.False((bool)dokumente["doc-0001"]!["ergebnisRichtig"]!);
        Assert.True((bool)dokumente["doc-0002"]!["verstoesseRichtig"]!);
        Assert.True((bool)dokumente["doc-0003"]!["verstoesseRichtig"]!);
        Assert.Equal(2.0 / 3, (double)lauf["kennzahlen"]!["ergebnisRichtig"]!, 3);
        Assert.Equal(2, (int)lauf["kennzahlen"]!["verteilung"]!["prueffall"]!);
    }

    [Fact]
    public async Task Ein_Lauf_hat_eigene_Einstellungen_und_eigene_Dubletten_so_dass_sich_ein_Datensatz_wiederholen_laesst()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        var ordner = _system.Datensatz("wiederholt", ("doc-0001", "RE-1", Aufbau.GroundTruth("doc-0001", "RE-1")));

        var erster = await _system.LaufAsync(new { ordner });
        var zweiter = await _system.LaufAsync(new { ordner, pipeline = "ocr", kleinesModell = "qwen3.6:27b", ohneEskalation = true });

        // Dieselbe Datei ist im zweiten Lauf ein neuer Vorgang, und ihre Buchung im ersten Lauf ist dort keine Dublette.
        Assert.Equal(1.0, (double)zweiter["kennzahlen"]!["automatisierungsquote"]!);
        Assert.NotEqual((string)erster["dokumente"]![0]!["vorgangId"]!, (string)zweiter["dokumente"]![0]!["vorgangId"]!);
        Assert.Equal(("ocr", "qwen3.6:27b"), (_system.Extraktion.Anfragen[^1].Pipeline, _system.Extraktion.Anfragen[^1].Modell));
        Assert.Empty((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);  // der Betrieb (ohne Mandant) bleibt unberührt
        // Läufe erscheinen nicht unter den Vorgängen des Betriebs, aber in der Liste der Läufe.
        Assert.Empty((await _system.Kern.GetFromJsonAsync<JsonArray>("/api/vorgaenge"))!);
        Assert.Equal(2, (await _system.Kern.GetFromJsonAsync<JsonArray>("/api/laeufe"))!.Count);
        var ansicht = System.Net.WebUtility.HtmlDecode(await _system.Kern.GetStringAsync("/laeufe"));
        Assert.Contains("Zwei Läufe vergleichen", ansicht);
        Assert.Contains("ocr, qwen3.6:27b → keine Eskalation", ansicht);  // Konfiguration von Lauf B neben der von Lauf A
    }

    [Fact]
    public async Task Ein_Ordner_ausserhalb_des_Datenpfads_wird_abgewiesen()
    {
        var antwort = await _system.Kern.PostAsJsonAsync("/api/laeufe", new { ordner = "../.." });

        Assert.Equal(HttpStatusCode.BadRequest, antwort.StatusCode);
    }

    [Fact]
    public async Task Ein_Batch_Import_ohne_Evaluation_reicht_die_Dokumente_als_gewoehnliche_Vorgaenge_ein()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        var ordner = _system.Datensatz("batch", ("doc-0001", "RE-1", null), ("doc-0002", "RE-2", null));

        var antwort = await _system.Kern.PostAsJsonAsync("/api/vorgaenge/import", new { ordner });

        antwort.EnsureSuccessStatusCode();
        var vorgaenge = (await antwort.Content.ReadFromJsonAsync<JsonArray>())!;
        Assert.Equal(2, vorgaenge.Count);
        foreach (var v in vorgaenge)
            Assert.Equal("Gebucht", (string)(await _system.WarteAufAsync((string)v!["id"]!, "Gebucht", "Prüffall", "Fehlgeschlagen"))["zustand"]!);
    }
}

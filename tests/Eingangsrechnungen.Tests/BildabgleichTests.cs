using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Bildabgleich (ADR 0003): Das Prüfmodell schreibt das Dokument ab, der Kern sucht jedes kritische Feld darin.</summary>
[Collection(nameof(SqlServer))]
public sealed class BildabgleichTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    private async Task<JsonObject> VerarbeitenAsync()
    {
        var id = (string)(await _system.EinreichenAsync(("rechnung.pdf", Aufbau.Pdf("rechnung")))).Single()!["id"]!;
        return await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");
    }

    private static IEnumerable<string> Arten(JsonObject vorgang) => vorgang["ereignisse"]!.AsArray().Select(e => (string)e!["art"]!);

    private static JsonObject Abgleich(JsonObject vorgang) =>
        vorgang["ereignisse"]!.AsArray().Single(e => (string)e!["art"]! == "Abgeglichen")!["daten"]!.AsObject();

    private static Dictionary<string, bool> Bestaetigt(JsonObject vorgang) =>
        Abgleich(vorgang)["felder"]!.AsArray().ToDictionary(f => (string)f!["feld"]!, f => (bool)f!["bestaetigt"]!);

    private static List<(string Kennung, string Felder)> Gruende(JsonObject vorgang) =>
        [.. vorgang["pruefgruende"]!.AsArray().Select(g => ((string)g!["kennung"]!, string.Join(",", g["felder"]!.AsArray().Select(f => (string)f!))))];

    /// <summary>Das Dokument zeigt die Rechnung mit Rechnungsnummer RE-1, nur ein Teil anders gedruckt.</summary>
    private void DokumentZeigt(Action<JsonObject> aendern)
    {
        var gedruckt = ExtraktionsAttrappe.Rechnung("RE-1");
        aendern(gedruckt);
        _system.Extraktion.Abschrift = _ => ExtraktionsAttrappe.Gedruckt(gedruckt);
    }

    [Fact]
    public async Task Sind_alle_kritischen_Felder_im_Bild_bestaetigt_wird_gebucht()
    {
        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Equal(["Eingegangen", "Ausgelesen", "Geprüft", "Abgeglichen", "Gebucht"], Arten(vorgang));
        Assert.Equal("deepseek-ocr", Assert.Single(_system.Extraktion.Abschreibanfragen).Modell);
        // Beträge mit Tausenderpunkt und Komma, Datum mit Punkten, IBAN in Vierergruppen: alles bestätigt.
        Assert.Equal(
            new Dictionary<string, bool>
            {
                ["/kopfdaten/lieferant/name"] = true, ["/kopfdaten/ust_idnr"] = true, ["/kopfdaten/rechnungsnummer"] = true,
                ["/kopfdaten/rechnungsdatum"] = true, ["/kopfdaten/bruttobetrag"] = true, ["/kopfdaten/iban"] = true,
                ["/kopfdaten/bestellnummer"] = true, ["/kopfdaten/steuern/0/nettobetrag"] = true, ["/kopfdaten/steuern/0/steuerbetrag"] = true,
            },
            Bestaetigt(vorgang));
        var abgleich = Abgleich(vorgang);
        Assert.Equal("deepseek-ocr", (string)abgleich["modell"]!);
        var iban = abgleich["felder"]!.AsArray().Single(f => (string)f!["feld"]! == "/kopfdaten/iban")!;
        Assert.Equal("IBAN DE89 3704 0044 0532 0130 00", (string)iban["zeile"]!);
        Assert.Equal(1, (int)iban["fundstelle"]!["seite"]!);
    }

    [Fact]
    public async Task Ein_falsch_gelesener_Wert_wird_Prueffall_mit_dem_unbestaetigten_Feld()
    {
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["rechnungsnummer"] = "RE-7";  // gedruckt ist RE-1
        DokumentZeigt(_ => { });

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Equal([("nicht_im_bild_bestaetigt", "/kopfdaten/rechnungsnummer")], Gruende(vorgang));
        Assert.False(Bestaetigt(vorgang)["/kopfdaten/rechnungsnummer"]);
        Assert.Empty((await _system.Erp.GetFromJsonAsync<JsonArray>("/buchungen"))!);
    }

    [Fact]
    public async Task Die_Pruefoberflaeche_markiert_ein_unbestaetigtes_Feld_gelb_mit_Hinweis()
    {
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["rechnungsnummer"] = "RE-7";
        DokumentZeigt(_ => { });
        var id = (string)(await VerarbeitenAsync())["id"]!;

        var detail = System.Net.WebUtility.HtmlDecode(await _system.Kern.GetStringAsync($"/pruefung/{id}"));

        Assert.Matches("<div class=\"feld unsicher\">\\s*<label for=\"feld-kopfdaten-rechnungsnummer\"", detail);  // gelb, nicht rot
        Assert.Contains("Im Bild nicht bestätigt", detail);
        Assert.DoesNotContain("class=\"feld verstoss", detail);
    }

    [Fact]
    public async Task Ein_Wert_als_Teil_einer_laengeren_Zahl_ist_nicht_bestaetigt()
    {
        DokumentZeigt(r =>
        {
            r["kopfdaten"]!["rechnungsnummer"] = "RE-10";       // ausgelesen RE-1
            r["kopfdaten"]!["bestellnummer"] = "B-77810";      // ausgelesen B-7781
        });

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.Equal(
            [("nicht_im_bild_bestaetigt", "/kopfdaten/rechnungsnummer"), ("nicht_im_bild_bestaetigt", "/kopfdaten/bestellnummer")],
            Gruende(vorgang));
    }

    [Fact]
    public async Task Ein_Verstoss_wird_Prueffall_ohne_Bildabgleich()
    {
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["bruttobetrag"] = 191.0;  // Summe stimmt nicht

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        Assert.DoesNotContain("Abgeglichen", Arten(vorgang));
        Assert.Empty(_system.Extraktion.Abschreibanfragen);
    }

    [Fact]
    public async Task Nach_einer_Korrektur_laufen_nur_die_Pruefregeln_ohne_Bildabgleich()
    {
        _system.Extraktion.Aendern = r => r["kopfdaten"]!["rechnungsnummer"] = "RE-7";
        DokumentZeigt(_ => { });
        var id = (string)(await VerarbeitenAsync())["id"]!;
        var korrigiert = ExtraktionsAttrappe.Rechnung("RE-1");

        (await _system.Kern.PostAsJsonAsync($"/api/vorgaenge/{id}/korrektur", new { rechnung = korrigiert })).EnsureSuccessStatusCode();
        var vorgang = await _system.WarteAufAsync(id, "Gebucht", "Fehlgeschlagen");

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Single(_system.Extraktion.Abschreibanfragen);  // nur der erste Abgleich vor dem Prüffall
    }

    [Fact]
    public async Task Ein_gescheiterter_Abgleich_wird_von_Hangfire_wiederholt()
    {
        _system.Extraktion.AbschreibenScheitert = 1;

        var vorgang = await VerarbeitenAsync();

        Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
        Assert.Equal(2, _system.Extraktion.Abschreibanfragen.Count);
    }

    [Fact]
    public void Ein_Betrag_ohne_fuehrende_Ziffern_ist_nicht_bestaetigt()
    {
        var gedruckt = ExtraktionsAttrappe.Rechnung("RE-1");
        gedruckt["kopfdaten"]!["bruttobetrag"] = 1234.56m;
        var gelesen = ExtraktionsAttrappe.Rechnung("RE-1");
        gelesen["kopfdaten"]!["bruttobetrag"] = 234.56m;

        foreach (var text in new[] { ExtraktionsAttrappe.Gedruckt(gedruckt), "Rechnungsbetrag 1,234.56 EUR", "Rechnungsbetrag 1 234,56 €" })
            Assert.False(Kern.Pruefung.Bildabgleich.Abgleichen(gelesen, [new(1, 0, 1, text)], []).Single(f => f.Feld == "/kopfdaten/bruttobetrag").Bestaetigt, text);
        Assert.True(Kern.Pruefung.Bildabgleich.Abgleichen(gelesen, [new(1, 0, 1, "Summe: 234,56 €")], []).Single(f => f.Feld == "/kopfdaten/bruttobetrag").Bestaetigt);
    }

    [Fact]
    public void Felder_aus_dem_XML_eines_Teilprofils_gleicht_der_Bildabgleich_nicht_ab()
    {
        var rechnung = ExtraktionsAttrappe.Rechnung("RE-1");
        var text = ExtraktionsAttrappe.Gedruckt(rechnung).Replace("RE-1", "471102");  // XML und Bild sagen 471102

        var felder = Kern.Pruefung.Bildabgleich.Abgleichen(rechnung, [new(1, 0, 1, text)], ["/kopfdaten/rechnungsnummer"]);

        Assert.DoesNotContain(felder, f => f.Feld == "/kopfdaten/rechnungsnummer");
        Assert.All(felder, f => Assert.True(f.Bestaetigt, f.Feld));
    }

    [Fact]
    public async Task Ein_Lauf_zaehlt_erkannte_uebersehene_und_faelschlich_gemeldete_Lesefehler()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;  // gelesen wird, was im Dokument steht
        _system.Extraktion.Aendern = r => { if ((string)r["kopfdaten"]!["rechnungsnummer"]! == "RE-5") r["kopfdaten"]!["bruttobetrag"] = 191.0; };
        // Gedruckt ist bei RE-2 eigentlich RE-20, bei RE-4 schreibt das Prüfmodell RE-44 ab.
        _system.Extraktion.Abschrift = d => ExtraktionsAttrappe.Gedruckt(ExtraktionsAttrappe.Rechnung(Aufbau.Text(d) switch { "RE-2" => "RE-20", "RE-4" => "RE-44", var nr => nr }));
        static JsonObject Wahrheit(string id, string nummer, string form)
        {
            var w = Aufbau.GroundTruth(id, nummer);
            w["form"] = form;
            return w;
        }
        var ordner = _system.Datensatz("abgleich",
            ("doc-0001", "RE-1", Wahrheit("doc-0001", "RE-1", "digital")),       // richtig, bestätigt
            ("doc-0002", "RE-2", Wahrheit("doc-0002", "RE-20", "scan_leicht")),  // falsch gelesen, erkannt
            ("doc-0003", "RE-3", Wahrheit("doc-0003", "RE-30", "scan_stark")),   // falsch gelesen, übersehen
            ("doc-0004", "RE-4", Wahrheit("doc-0004", "RE-4", "scan_stark")),    // richtig gelesen, Fehlalarm
            ("doc-0005", "RE-5", Wahrheit("doc-0005", "RE-5", "digital")));      // Betrag falsch, Summenregel fängt ihn

        var lauf = await _system.LaufAsync(new { ordner });
        var k = lauf["kennzahlen"]!;

        var abgleich = k["bildabgleich"]!;
        Assert.Equal(4, (int)abgleich["vorgaenge"]!);
        Assert.Equal(1, (int)abgleich["erkannt"]!);
        Assert.Equal(1, (int)abgleich["uebersehen"]!);
        Assert.Equal(1, (int)abgleich["fehlalarm"]!);
        Assert.Equal(33, (int)abgleich["bestaetigt"]!);  // 4 Vorgänge × 9 kritische Felder, ohne die drei oben
        Assert.Equal(0.5, (double)abgleich["erkennungsrate"]!);
        Assert.Equal(1.0 / 34, (double)abgleich["fehlalarmquote"]!, 6);
        Assert.Equal(1, (int)abgleich["vonRegelnAbgefangen"]!);
        var nummer = k["bildabgleichProFeld"]!["/kopfdaten/rechnungsnummer"]!;
        Assert.Equal((1, 1, 1, 1), ((int)nummer["erkannt"]!, (int)nummer["uebersehen"]!, (int)nummer["fehlalarm"]!, (int)nummer["bestaetigt"]!));
        Assert.Equal(4, (int)k["bildabgleichProFeld"]!["/kopfdaten/steuern/*/nettobetrag"]!["vorgaenge"]!);
        Assert.Equal(1, (int)k["bildabgleichProFeld"]!["/kopfdaten/bruttobetrag"]!["vonRegelnAbgefangen"]!);
        // Nach Dokumentform dieselben Kennzahlen.
        var stark = k["nachForm"]!["scan_stark"]!;
        Assert.Equal(2, (int)stark["dokumente"]!);
        Assert.Equal((0, 1, 1), ((int)stark["bildabgleich"]!["erkannt"]!, (int)stark["bildabgleich"]!["uebersehen"]!, (int)stark["bildabgleich"]!["fehlalarm"]!));
        Assert.Equal(1, (int)stark["verteilung"]!["dunkelverarbeitung"]!);
        Assert.Equal(2, (int)k["nachForm"]!["digital"]!["dokumente"]!);
        Assert.Null(stark["nachForm"]);

        var dashboard = System.Net.WebUtility.HtmlDecode(await _system.Kern.GetStringAsync($"/dashboard?lauf={lauf["id"]}"));
        Assert.Contains("<h2 id=\"bildabgleich-titel\">", dashboard);
        Assert.Contains("<td>/kopfdaten/rechnungsnummer</td><td>4</td><td>1</td><td>1</td><td>1</td><td>50 %</td><td>50 %</td><td>0</td>", dashboard);
        Assert.Contains("<td>Scan stark</td><td>2</td>", dashboard);
        var laeufe = System.Net.WebUtility.HtmlDecode(await _system.Kern.GetStringAsync("/laeufe"));
        Assert.Matches(@"<td>50 %</td>\s*<td>2,9 %</td>", laeufe);  // Erkennungsrate, Fehlalarmquote 1/34
    }

    [Fact]
    public async Task Ein_Evaluationslauf_speichert_das_Pruefmodell_und_misst_es_mit()
    {
        _system.Extraktion.Rechnungsnummer = Aufbau.Text;
        var ordner = _system.Datensatz("bildabgleich", ("doc-0001", "RE-1", Aufbau.GroundTruth("doc-0001", "RE-1")));

        var lauf = await _system.LaufAsync(new { ordner, pruefmodell = "anderes-ocr" });

        Assert.Equal("anderes-ocr", (string)lauf["konfiguration"]!["pruefmodell"]!);
        Assert.Equal("anderes-ocr", Assert.Single(_system.Extraktion.Abschreibanfragen).Modell);
        Assert.Equal("digest-anderes-ocr", (string)lauf["kennzahlen"]!["modelle"]!["anderes-ocr"]!);
        Assert.Equal(7.1 + 15.0, (double)lauf["kennzahlen"]!["messung"]!["gpuSekunden"]!, 3);
    }
}

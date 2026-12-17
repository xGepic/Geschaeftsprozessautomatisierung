using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Auslesebedingte Prüfregeln (Summen, Steuersätze, Pflichtangaben, Formate, Datum), jede mit und ohne Verstoß.</summary>
[Collection(nameof(SqlServer))]
public sealed class AuslesebedingteRegelTests(SqlServer sql) : IAsyncLifetime
{
    private readonly Aufbau _system = new(sql);

    public Task InitializeAsync() => _system.InitializeAsync();
    public Task DisposeAsync() => _system.DisposeAsync();

    /// <summary>Fall → Abwandlung der Standardrechnung (100 € netto, 19 %, 119 € brutto, Stichtag 15.12.2026) und erwartete Kennungen; leer heißt gebucht.</summary>
    private static readonly Dictionary<string, (Action<JsonObject> Aendern, string[] Erwartet)> Faelle = new()
    {
        ["Brutto 2 Cent daneben"] = (r => Kopf(r)["bruttobetrag"] = 119.02m, []),
        ["Brutto 3 Cent daneben"] = (r => Kopf(r)["bruttobetrag"] = 119.03m, ["summe"]),
        ["Positionen ergeben nicht Netto"] = (r => r["positionen"]![0]!["betrag_netto"] = 90m, ["summe"]),
        ["Steuerzeile ohne Position"] = (r => Kopf(r)["steuern"]!.AsArray().Add(new JsonObject { ["steuersatz"] = 7, ["nettobetrag"] = 0, ["steuerbetrag"] = 0 }), ["summe"]),
        ["Zwei Steuerzeilen zum selben Satz"] = (r => ZweiZeilen(r), []),
        ["Steuer passt nicht zum Satz"] = (r => { Kopf(r)["steuern"]![0]!["steuerbetrag"] = 17m; Kopf(r)["bruttobetrag"] = 117m; }, ["summe"]),
        ["DE mit 7 %"] = (r => Satz(r, 7), []),
        ["DE mit 16 %"] = (r => Satz(r, 16), ["steuersatz"]),
        ["DE mit 13 %"] = (r => Satz(r, 13), ["steuersatz"]),
        ["AT mit 13 %"] = (r => { Oesterreich(r, 10000m); Satz(r, 13); }, []),
        ["AT mit 19 %"] = (r => { Oesterreich(r, 10000m); Satz(r, 19); }, ["steuersatz"]),
        ["DE 250,00 € ohne USt-IdNr. und Empfänger"] = (r => { Kleinbetrag(r, 210.08m); Kopf(r)["ust_idnr"] = null; Kopf(r)["empfaenger"]!["name"] = null; }, []),
        ["DE 250,01 € ohne USt-IdNr."] = (r => { Kleinbetrag(r, 210.09m); Kopf(r)["ust_idnr"] = null; }, ["pflichtangaben"]),
        ["DE 1.000 € ohne Leistungsdatum"] = (r => { Tausend(r); Kopf(r)["leistungszeitraum"]!["von"] = null; }, ["pflichtangaben"]),
        ["DE 1.000 € mit Steuernummer statt USt-IdNr."] = (r => { Tausend(r); Kopf(r)["ust_idnr"] = null; Kopf(r)["steuernummer"] = "143/123/45678"; }, []),
        ["AT über 10.000 € ohne Empfänger-UID"] = (r => { Oesterreich(r, 10000m); Kopf(r)["empfaenger"]!["uid"] = null; }, ["pflichtangaben"]),
        ["AT genau 10.000,00 € ohne Empfänger-UID"] = (r => { Oesterreich(r, 8333.33m, "B-8333"); Kopf(r)["empfaenger"]!["uid"] = null; }, []),
        ["AT mit Steuernummer statt UID"] = (r => { Oesterreich(r, 8333.33m, "B-8333"); Kopf(r)["ust_idnr"] = null; Kopf(r)["steuernummer"] = "12 345/6789"; }, ["pflichtangaben"]),
        ["AT 400,00 € ohne UID, Land aus der IBAN"] = (r => { Oesterreich(r, 333.33m, "B-0400"); Kopf(r)["ust_idnr"] = null; }, []),
        ["AT 400,01 € ohne UID"] = (r => { Oesterreich(r, 333.34m, "B-0400"); Kopf(r)["ust_idnr"] = null; }, ["pflichtangaben"]),
        ["Ohne Lieferantenanschrift"] = (r => Kopf(r)["lieferant"]!["anschrift"] = null, ["pflichtangaben"]),
        ["IBAN mit Leerzeichen"] = (r => Kopf(r)["iban"] = "DE89 3704 0044 0532 0130 00", []),
        ["IBAN mit falscher Prüfziffer"] = (r => Kopf(r)["iban"] = "DE89370400440532013001", ["iban_format"]),
        ["USt-IdNr. mit falscher Prüfziffer"] = (r => Kopf(r)["ust_idnr"] = "DE123456789", ["ust_idnr_format"]),
        ["USt-IdNr. zu kurz"] = (r => Kopf(r)["ust_idnr"] = "DE12345678", ["ust_idnr_format"]),
        ["Empfänger-UID mit falscher Prüfziffer"] = (r => Kopf(r)["empfaenger"]!["uid"] = "ATU12345678", ["ust_idnr_format"]),
        ["Rechnungsdatum unlesbar"] = (r => Kopf(r)["rechnungsdatum"] = "30.11.2026", ["datum_format"]),
        ["Fälligkeit unlesbar"] = (r => Kopf(r)["faelligkeitsdatum"] = "sofort", ["datum_format"]),
        ["Rechnungsdatum am Stichtag"] = (r => Kopf(r)["rechnungsdatum"] = "2026-12-15", []),
        ["Rechnungsdatum nach dem Stichtag"] = (r => Kopf(r)["rechnungsdatum"] = "2026-12-16", ["datum_plausibel"]),
        ["Rechnungsdatum genau 12 Monate alt"] = (r => Kopf(r)["rechnungsdatum"] = "2025-12-15", []),
        ["Rechnungsdatum älter als 12 Monate"] = (r => Kopf(r)["rechnungsdatum"] = "2025-12-14", ["datum_plausibel"]),
    };

    public static TheoryData<string> Fallnamen => [.. Faelle.Keys];

    [Theory]
    [MemberData(nameof(Fallnamen))]
    public async Task Auslesebedingte_Regel(string fall)
    {
        var (aendern, erwartet) = Faelle[fall];
        _system.Extraktion.Aendern = aendern;

        var id = (string)(await _system.EinreichenAsync(("rechnung.pdf", Aufbau.Pdf(fall)))).Single()!["id"]!;
        var vorgang = await _system.WarteAufAsync(id, "Gebucht", "Prüffall", "Fehlgeschlagen");

        if (erwartet.Length == 0)
        {
            Assert.Equal("Gebucht", (string)vorgang["zustand"]!);
            return;
        }
        Assert.Equal("Prüffall", (string)vorgang["zustand"]!);
        var gruende = vorgang["pruefgruende"]!.AsArray();
        Assert.Equal(erwartet, gruende.Select(g => (string)g!["kennung"]!));
        Assert.All(gruende, g => Assert.Equal("auslesebedingt", (string)g!["art"]!));
        Assert.All(gruende, g => Assert.NotEmpty(g!["felder"]!.AsArray()));
    }

    private static JsonNode Kopf(JsonObject rechnung) => rechnung["kopfdaten"]!;

    /// <summary>100 € netto zu 19 % auf zwei Steuerzeilen (60 + 40) und zwei Positionen verteilt.</summary>
    private static void ZweiZeilen(JsonObject rechnung)
    {
        Kopf(rechnung)["steuern"] = new JsonArray(
            new JsonObject { ["steuersatz"] = 19, ["nettobetrag"] = 60m, ["steuerbetrag"] = 11.40m },
            new JsonObject { ["steuersatz"] = 19, ["nettobetrag"] = 40m, ["steuerbetrag"] = 7.60m });
        var position = rechnung["positionen"]![0]!.AsObject();
        position["betrag_netto"] = 60m;
        var zweite = position.DeepClone().AsObject();
        zweite["betrag_netto"] = 40m;
        rechnung["positionen"]!.AsArray().Add(zweite);
    }

    private static void Kleinbetrag(JsonObject rechnung, decimal netto)
    {
        Kopf(rechnung)["bestellnummer"] = "B-0250";
        ExtraktionsAttrappe.NettoSetzen(rechnung, netto);
    }

    private static void Tausend(JsonObject rechnung)
    {
        Kopf(rechnung)["bestellnummer"] = "B-1000";
        ExtraktionsAttrappe.NettoSetzen(rechnung, 1000m);
    }

    /// <summary>Setzt einen Steuersatz für Position und Steuerzeile und rechnet Steuer und Brutto stimmig nach.</summary>
    private static void Satz(JsonObject rechnung, decimal satz)
    {
        var zeile = Kopf(rechnung)["steuern"]![0]!;
        var netto = (decimal)zeile["nettobetrag"]!;
        var steuer = Math.Round(netto * satz / 100, 2, MidpointRounding.AwayFromZero);
        rechnung["positionen"]![0]!["steuersatz"] = satz;
        zeile["steuersatz"] = satz;
        zeile["steuerbetrag"] = steuer;
        Kopf(rechnung)["bruttobetrag"] = netto + steuer;
    }

    /// <summary>Rechnung des österreichischen Lieferanten L003 zu einer seiner Bestellungen, 20 %.</summary>
    private static void Oesterreich(JsonObject rechnung, decimal netto, string bestellnummer = "B-2000")
    {
        var kopf = Kopf(rechnung);
        kopf["lieferant"]!["name"] = "Alpen Handel GmbH";
        kopf["ust_idnr"] = "ATU10000005";
        kopf["iban"] = "AT611904300234573201";
        kopf["bestellnummer"] = bestellnummer;
        Satz(rechnung, 20);
        ExtraktionsAttrappe.NettoSetzen(rechnung, netto);
    }
}

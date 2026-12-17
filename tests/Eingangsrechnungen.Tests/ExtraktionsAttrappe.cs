using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Attrappe des Python-Extraktionsdienstes an seiner HTTP-Schnittstelle (POST /auslesen, POST /seitenbilder).</summary>
public sealed class ExtraktionsAttrappe : HttpMessageHandler
{
    /// <param name="Beispiele">Few-Shot-Beispiele der Anfrage (Feld „beispiele“), leer ohne.</param>
    public record Anfrage(string Pfad, string Pipeline, string Modell, byte[] Dokument, JsonArray Beispiele);

    public List<Anfrage> Anfragen { get; } = [];

    /// <summary>Rechnungsnummer, die die Attrappe für ein Dokument ausliest; Standard: RE-1.</summary>
    public Func<byte[], string> Rechnungsnummer { get; set; } = _ => "RE-1";

    /// <summary>Wandelt die ausgelesene Rechnung ab, bevor die Attrappe sie liefert.</summary>
    public Action<JsonObject> Aendern { get; set; } = _ => { };

    /// <summary>Wandelt die Rechnung je Anfrage ab, z. B. nur ohne Few-Shot-Beispiele falsch.</summary>
    public Action<Anfrage, JsonObject> AendernJeAnfrage { get; set; } = (_, _) => { };

    /// <summary>Wandelt die Rechnung je Modell zusätzlich ab, z. B. liest nur das kleine Modell falsch.</summary>
    public Dictionary<string, Action<JsonObject>> AendernJeModell { get; } = [];

    /// <summary>Modell-Wahrscheinlichkeit je Modell und Feld (JSON-Pointer); Standard: sicher.</summary>
    public Func<string, string, double> Wahrscheinlichkeit { get; set; } = (_, _) => 0.99;

    /// <summary>Modell-Wahrscheinlichkeit je Dokument, Modell und Feld; gesetzt, ersetzt sie <see cref="Wahrscheinlichkeit"/>.</summary>
    public Func<byte[], string, string, double>? WahrscheinlichkeitJeDokument { get; set; }

    /// <summary>Pipeline, die der Dienst als tatsächlich genutzt meldet.</summary>
    public string GenutztePipeline { get; set; } = "vision";

    /// <summary>Ein Seitenbild, wie es POST /seitenbilder je Seite liefert (1×1-PNG).</summary>
    public const string Seitenbild = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var formular = await new MultipartReaderHilfe(request.Content!).LesenAsync(ct);
        if (request.RequestUri!.AbsolutePath == "/seitenbilder")
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"[\"{Seitenbild}\"]", Encoding.UTF8, "application/json") };
        var dokument = formular["dokument"];
        var anfrage = new Anfrage(request.RequestUri!.AbsolutePath, Encoding.UTF8.GetString(formular["pipeline"]),
            Encoding.UTF8.GetString(formular["modell"]), dokument,
            formular.TryGetValue("beispiele", out var beispiele) ? JsonNode.Parse(beispiele)!.AsArray() : []);
        lock (Anfragen)
            Anfragen.Add(anfrage);
        var modell = Encoding.UTF8.GetString(formular["modell"]);
        var rechnung = Rechnung(Rechnungsnummer(dokument));
        Aendern(rechnung);
        AendernJeAnfrage(anfrage, rechnung);
        if (AendernJeModell.TryGetValue(modell, out var aendernJeModell)) aendernJeModell(rechnung);
        var wahrscheinlichkeiten = new JsonObject();
        foreach (var zeiger in Blaetter(rechnung, ""))
            wahrscheinlichkeiten[zeiger] = WahrscheinlichkeitJeDokument?.Invoke(dokument, modell, zeiger) ?? Wahrscheinlichkeit(modell, zeiger);
        var antwort = new JsonObject
        {
            ["rechnung"] = rechnung,
            ["wahrscheinlichkeiten"] = wahrscheinlichkeiten,
            ["pipeline"] = GenutztePipeline,
            // Fundstellen gibt es nur im OCR-Pfad; hier eine für den Bruttobetrag.
            ["fundstellen"] = GenutztePipeline == "ocr"
                ? new JsonObject { ["/kopfdaten/bruttobetrag"] = new JsonObject { ["seite"] = 1, ["links"] = 0.7, ["oben"] = 0.8, ["rechts"] = 0.9, ["unten"] = 0.82 } }
                : new JsonObject(),
            ["modell"] = modell,
            ["modell_digest"] = $"digest-{modell}",
            ["versionen"] = new JsonObject { ["extraktion"] = "0.1.0", ["docling"] = "2.159.1" },
            ["laufzeit_s"] = 7.3, ["ladezeit_s"] = 0.0, ["eingabetokens"] = 2159, ["ausgabetokens"] = 450, ["gpu_sekunden"] = 7.1,
        };
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(antwort.ToJsonString(), Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>JSON-Pointer jedes Blattfelds, wie der Dienst sie für die Wahrscheinlichkeiten liefert.</summary>
    private static IEnumerable<string> Blaetter(JsonNode? knoten, string pfad) => knoten switch
    {
        JsonObject o => o.SelectMany(p => Blaetter(p.Value, $"{pfad}/{p.Key}")),
        JsonArray a => a.SelectMany((k, i) => Blaetter(k, $"{pfad}/{i}")),
        _ => [pfad],
    };

    /// <summary>Setzt den Nettobetrag stimmig: eine Position zum Steuersatz der ersten Steuerzeile, Steuer und Brutto nachgerechnet.</summary>
    public static void NettoSetzen(JsonObject rechnung, decimal netto)
    {
        var kopf = rechnung["kopfdaten"]!;
        var zeile = kopf["steuern"]![0]!;
        var steuer = Math.Round(netto * (decimal)zeile["steuersatz"]! / 100, 2, MidpointRounding.AwayFromZero);
        zeile["nettobetrag"] = netto;
        zeile["steuerbetrag"] = steuer;
        kopf["bruttobetrag"] = netto + steuer;
        rechnung["positionen"]![0]!["menge"] = 1;
        rechnung["positionen"]![0]!["einzelpreis_netto"] = netto;
        rechnung["positionen"]![0]!["betrag_netto"] = netto;
    }

    public static JsonObject Rechnung(string rechnungsnummer) => JsonNode.Parse($$"""
        {
          "dokumenttyp": "Rechnung",
          "kopfdaten": {
            "lieferant": { "name": "Muster Bürobedarf GmbH", "anschrift": "Hauptstraße 1, 10115 Berlin" },
            "ust_idnr": "DE123456788", "steuernummer": null,
            "empfaenger": { "name": "Beispiel AG", "anschrift": "Ring 5, 1010 Wien", "uid": "ATU13585627" },
            "rechnungsnummer": "{{rechnungsnummer}}", "rechnungsdatum": "2026-11-30",
            "leistungszeitraum": { "von": "2026-11-28", "bis": "2026-11-28" },
            "bestellnummer": "B-7781", "waehrung": "EUR",
            "steuern": [{ "steuersatz": 19, "nettobetrag": 100.0, "steuerbetrag": 19.0 }],
            "bruttobetrag": 119.0, "iban": "DE89370400440532013000", "faelligkeitsdatum": "2026-12-14"
          },
          "positionen": [{ "beschreibung": "Kopierpapier A4", "menge": 10, "einheit": "Pkg", "einzelpreis_netto": 10.0, "steuersatz": 19, "betrag_netto": 100.0 }]
        }
        """)!.AsObject();
}

/// <summary>Liest die Felder eines multipart/form-data-Inhalts als Bytes.</summary>
file sealed class MultipartReaderHilfe(HttpContent inhalt)
{
    public async Task<Dictionary<string, byte[]>> LesenAsync(CancellationToken ct)
    {
        var grenze = inhalt.Headers.ContentType!.Parameters.Single(p => p.Name == "boundary").Value!.Trim('"');
        var leser = new Microsoft.AspNetCore.WebUtilities.MultipartReader(grenze, await inhalt.ReadAsStreamAsync(ct));
        var felder = new Dictionary<string, byte[]>();
        while (await leser.ReadNextSectionAsync(ct) is { } abschnitt)
        {
            var name = System.Net.Http.Headers.ContentDispositionHeaderValue.Parse(abschnitt.ContentDisposition!).Name!.Trim('"');
            using var puffer = new MemoryStream();
            await abschnitt.Body.CopyToAsync(puffer, ct);
            felder[name] = puffer.ToArray();
        }
        return felder;
    }
}

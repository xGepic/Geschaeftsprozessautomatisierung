using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Tests;

/// <summary>Attrappe des Python-Extraktionsdienstes an seiner HTTP-Schnittstelle (POST /auslesen, /abschreiben, /seitenbilder).</summary>
public sealed class ExtraktionsAttrappe : HttpMessageHandler
{
    public record Anfrage(string Pfad, string Modell, byte[] Dokument);

    /// <summary>Anfragen an /auslesen.</summary>
    public List<Anfrage> Anfragen { get; } = [];

    /// <summary>Anfragen an /abschreiben (Prüfmodell).</summary>
    public List<Anfrage> Abschreibanfragen { get; } = [];

    /// <summary>Was das Prüfmodell auf dem Dokument liest; Standard: die ausgelesene Rechnung, wie eine deutsche Rechnung sie druckt.
    /// Ein Lesefehler des Auslesemodells entsteht, wenn <see cref="Aendern"/> etwas ändert, das hier anders steht.</summary>
    public Func<byte[], string>? Abschrift { get; set; }

    /// <summary>So viele Anfragen an /abschreiben scheitern zuerst mit 503.</summary>
    public int AbschreibenScheitert { get; set; }

    private readonly Dictionary<string, JsonObject> _ausgelesen = [];

    /// <summary>Rechnungsnummer, die die Attrappe für ein Dokument ausliest; Standard: RE-1.</summary>
    public Func<byte[], string> Rechnungsnummer { get; set; } = _ => "RE-1";

    /// <summary>Wandelt die ausgelesene Rechnung ab, bevor die Attrappe sie liefert.</summary>
    public Action<JsonObject> Aendern { get; set; } = _ => { };

    /// <summary>Modell-Wahrscheinlichkeit je Feld (JSON-Pointer); sie wird gespeichert, entscheidet aber nichts (ADR 0003).</summary>
    public Func<string, double> Wahrscheinlichkeit { get; set; } = _ => 0.99;

    /// <summary>Ein Seitenbild, wie es POST /seitenbilder je Seite liefert (1×1-PNG).</summary>
    public const string Seitenbild = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var formular = await new MultipartReaderHilfe(request.Content!).LesenAsync(ct);
        if (request.RequestUri!.AbsolutePath == "/seitenbilder")
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"[\"{Seitenbild}\"]", Encoding.UTF8, "application/json") };
        var dokument = formular["dokument"];
        var modell = Encoding.UTF8.GetString(formular["modell"]);
        if (request.RequestUri!.AbsolutePath == "/abschreiben")
            return Abschreiben(modell, dokument);
        lock (Anfragen)
            Anfragen.Add(new Anfrage(request.RequestUri!.AbsolutePath, modell, dokument));
        var rechnung = Rechnung(Rechnungsnummer(dokument));
        Aendern(rechnung);
        lock (_ausgelesen)
            _ausgelesen[Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(dokument))] = (JsonObject)rechnung.DeepClone();
        var wahrscheinlichkeiten = new JsonObject();
        foreach (var zeiger in Blaetter(rechnung, ""))
            wahrscheinlichkeiten[zeiger] = Wahrscheinlichkeit(zeiger);
        var antwort = new JsonObject
        {
            ["rechnung"] = rechnung,
            ["wahrscheinlichkeiten"] = wahrscheinlichkeiten,
            // Docling liefert Fundstellen; hier eine für den Bruttobetrag.
            ["fundstellen"] = new JsonObject { ["/kopfdaten/bruttobetrag"] = new JsonObject { ["seite"] = 1, ["links"] = 0.7, ["oben"] = 0.8, ["rechts"] = 0.9, ["unten"] = 0.82 } },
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

    private HttpResponseMessage Abschreiben(string modell, byte[] dokument)
    {
        lock (Abschreibanfragen)
            Abschreibanfragen.Add(new Anfrage("/abschreiben", modell, dokument));
        lock (Abschreibanfragen)
            if (AbschreibenScheitert > 0)
            {
                AbschreibenScheitert--;
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("Prüfmodell nicht erreichbar") };
            }
        string text;
        if (Abschrift is { } abschrift) text = abschrift(dokument);
        else lock (_ausgelesen) text = Gedruckt(_ausgelesen[Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(dokument))]);
        var antwort = new JsonObject
        {
            ["streifen"] = new JsonArray(new JsonObject { ["seite"] = 1, ["oben"] = 0.0, ["unten"] = 0.3, ["text"] = text }),
            ["modell"] = modell,
            ["modell_digest"] = $"digest-{modell}",
            ["versionen"] = new JsonObject { ["extraktion"] = "0.1.0", ["docling"] = "2.159.1" },
            ["laufzeit_s"] = 17.0, ["ladezeit_s"] = 4.5, ["gpu_sekunden"] = 15.0,
        };
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(antwort.ToJsonString(), Encoding.UTF8, "application/json") };
    }

    /// <summary>Die kritischen Felder, wie eine deutsche Rechnung sie druckt: Beträge mit Tausenderpunkt, Datum mit Punkten, IBAN in Vierergruppen.</summary>
    public static string Gedruckt(JsonObject rechnung)
    {
        var de = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
        var kopf = rechnung["kopfdaten"]!;
        static string? Text(JsonNode? n) => n is null ? null : (string?)n;
        string? Datum(JsonNode? n) => Text(n) is { } iso ? DateOnly.Parse(iso, System.Globalization.CultureInfo.InvariantCulture).ToString("dd.MM.yyyy", de) : null;
        string Betrag(JsonNode? n) => ((decimal)n!).ToString("N2", de) + " €";
        var iban = Text(kopf["iban"]);
        IEnumerable<string?> zeilen =
        [
            Text(kopf["lieferant"]?["name"]), Text(kopf["ust_idnr"]) is { } uid ? $"USt-IdNr. {uid}" : null,
            $"Rechnungsnummer {Text(kopf["rechnungsnummer"])}", $"Rechnungsdatum {Datum(kopf["rechnungsdatum"])}",
            Text(kopf["bestellnummer"]) is { } bestellung ? $"Ihre Bestellung {bestellung}" : null,
            .. (kopf["steuern"]?.AsArray() ?? []).SelectMany(z => new[]
                { $"Netto {z!["steuersatz"]} % {Betrag(z["nettobetrag"])}", $"USt {z["steuersatz"]} % {Betrag(z["steuerbetrag"])}" }),
            kopf["bruttobetrag"] is null ? null : $"Rechnungsbetrag {Betrag(kopf["bruttobetrag"])}",
            iban is null ? null : "IBAN " + string.Join(" ", iban.Chunk(4).Select(c => new string(c))),
        ];
        return string.Join("\n", zeilen.OfType<string>());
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

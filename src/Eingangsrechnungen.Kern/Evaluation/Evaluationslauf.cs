using System.Text.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Kern.Evaluation;

/// <summary>Ein Batch-Import mit Ground Truth: Konfiguration bei Start, die Vorgänge des Laufs sind die Ergebnisse pro Dokument.</summary>
public sealed class Evaluationslauf
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public required string Bezeichnung { get; init; }
    public DateTimeOffset GestartetAm { get; private set; } = DateTimeOffset.UtcNow;
    /// <summary>Ordner relativ zum Datenpfad, oder <see cref="KorrekturTestset"/>.</summary>
    public required string Quelle { get; init; }
    public string? Teil { get; init; }  // kalibrierung oder test; null: alle
    public string? Form { get; init; }  // digital oder scan; null: alle
    public required string KernVersion { get; init; }
    public required string Konfiguration { get; init; }  // Einstellungen als JSON
    public string? Kalibrierung { get; private set; }  // Ergebnis der Kalibrierung als JSON, gesetzt nach Ticket 17
    public List<Laufdokument> Dokumente { get; private set; } = [];

    public const string KorrekturTestset = "korrekturen";

    public Einstellungen Einstellungen() => JsonSerializer.Deserialize<Einstellungen>(Konfiguration, JsonSerializerOptions.Web)!;

    /// <summary>Einstellungen und Herkunft für die Anzeige.</summary>
    public JsonObject KonfigurationAlsJson()
    {
        var json = JsonNode.Parse(Konfiguration)!.AsObject();
        json["quelle"] = Quelle;
        json["teil"] = Teil;
        json["form"] = Form;
        json["kernVersion"] = KernVersion;
        return json;
    }

    public void Kalibriert(JsonObject ergebnis) => Kalibrierung = ergebnis.ToJsonString();
}

/// <summary>Ein Dokument des Laufs: der Vorgang dazu und seine Ground Truth im Format des Testdatengenerators.</summary>
public sealed class Laufdokument
{
    public long Id { get; private set; }
    public Guid LaufId { get; private set; }
    public required Guid VorgangId { get; init; }
    public required string DokumentId { get; init; }
    public required string GroundTruth { get; init; }  // JSON: rechnung, optional erwartet, teil, form, stichtag
}

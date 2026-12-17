using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;

namespace Eingangsrechnungen.Kern.Pruefung;

/// <summary>schema/rechnung.schema.json, dasselbe wie im Extraktionsdienst: Korrekturen kommen von außen und werden dagegen geprüft.</summary>
public static class Rechnungsschema
{
    private static readonly JsonSchema Schema = JsonSchema.FromText(
        new StreamReader(typeof(Rechnungsschema).Assembly.GetManifestResourceStream("rechnung.schema.json")!).ReadToEnd());

    /// <summary>Verletzungen des Schemas als lesbare Meldungen mit JSON-Pointer; leer, wenn die Rechnung passt.</summary>
    public static List<string> Fehler(JsonNode? rechnung)
    {
        var ergebnis = Schema.Evaluate(JsonSerializer.SerializeToElement(rechnung), new EvaluationOptions { OutputFormat = OutputFormat.List });
        return ergebnis.IsValid
            ? []
            : [.. (ergebnis.Details ?? []).Where(d => d.Errors is not null)
                .SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Value}")).Distinct()];
    }
}

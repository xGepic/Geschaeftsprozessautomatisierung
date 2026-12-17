using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Eingangsrechnungen.Kern.Pruefung;

/// <summary>Feld-Confidence der kritischen Felder: Modell-Wahrscheinlichkeit, 0 bei gescheiterter Formatprüfung (SPEC: Confidence und Routing).</summary>
public static partial class Confidence
{
    /// <summary>Kritische Felder laut Glossar; dazu die Beträge jeder Steuerzeile.</summary>
    /// <remarks>Gebucht werden Kopfdaten und Steuerzeilen. Positionsbeträge zählen nicht: Einen Lesefehler dort fängt die Summenregel.</remarks>
    public static readonly string[] KritischeFelder =
    [
        "/kopfdaten/lieferant/name", "/kopfdaten/ust_idnr", "/kopfdaten/rechnungsnummer", "/kopfdaten/rechnungsdatum",
        "/kopfdaten/bruttobetrag", "/kopfdaten/iban", "/kopfdaten/bestellnummer",
    ];

    private static readonly string[] Formatregeln = [Regeln.IbanFormat.Kennung, Regeln.UstIdnrFormat.Kennung, Regeln.DatumFormat.Kennung];

    [GeneratedRegex(@"^/kopfdaten/steuern/\d+/(nettobetrag|steuerbetrag)$")]
    private static partial Regex Steuerbetrag();

    /// <summary>Schwellwert der Vorgangs-Confidence je Modell (Extraktion:Schwellwerte).</summary>
    // shortcut: Die Schwellwerte sind Platzhalter (0,9); Ticket 17 bestimmt sie auf dem Kalibrierungsteil.
    public static double Schwellwert(IConfiguration config, string modell) =>
        config.GetSection("Extraktion:Schwellwerte").GetChildren().FirstOrDefault(s => s["Modell"] == modell)?.GetValue<double?>("Wert")
        ?? throw new InvalidOperationException($"Extraktion:Schwellwerte enthält keinen Schwellwert für {modell}.");

    /// <summary>JSON-Pointer jedes kritischen Felds → Confidence. Fehlt die Wahrscheinlichkeit (Modell-API ohne Logprobs), ist sie 0.</summary>
    public static Dictionary<string, double> Kritisch(JsonObject wahrscheinlichkeiten, IEnumerable<Verstoss> verstoesse)
    {
        var ergebnis = KritischeFelder.ToDictionary(f => f, f => (double?)wahrscheinlichkeiten[f] ?? 0);
        foreach (var (zeiger, wert) in wahrscheinlichkeiten)
            if (Steuerbetrag().IsMatch(zeiger))
                ergebnis[zeiger] = (double?)wert ?? 0;
        foreach (var feld in verstoesse.Where(v => Formatregeln.Contains(v.Kennung)).SelectMany(v => v.Felder))
            if (ergebnis.ContainsKey(feld))
                ergebnis[feld] = 0;
        return ergebnis;
    }
}

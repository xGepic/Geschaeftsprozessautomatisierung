using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Vorgaenge;
using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.Kern.Evaluation;

/// <summary>Womit ein Vorgang ausgelesen und geleitet wird: im Betrieb aus der Konfiguration, im Evaluationslauf aus dessen Konfiguration.</summary>
/// <param name="Pipeline">auto, ocr oder vision.</param>
/// <param name="GrossesModell">Null: keine Eskalation, Unsicheres wird gleich Prüffall (Lauf mit nur einem Modell).</param>
/// <param name="Schwellwerte">Modell → Schwellwert der Vorgangs-Confidence.</param>
/// <param name="Stichtag">Bezugsdatum für „Datum plausibel“; null: Pruefung:Stichtag oder heute.</param>
/// <param name="FastPath">False: E-Rechnungen werden wie gewöhnliche PDFs ausgelesen (ZUGFeRD-Realitätscheck).</param>
public sealed record Einstellungen(
    string Pipeline, string KleinesModell, string? GrossesModell, Dictionary<string, double> Schwellwerte,
    DateOnly? Stichtag = null, bool FastPath = true)
{
    public static readonly string[] Pipelines = ["auto", "ocr", "vision"];

    /// <summary>Meldung, wenn die Pipeline keine der bekannten ist; sonst null.</summary>
    public string? Pipelinefehler => Pipelines.Contains(Pipeline) ? null : $"Pipeline muss auto, ocr oder vision sein, nicht „{Pipeline}“.";

    /// <summary>Kurzform für Listen und die Standardbezeichnung eines Laufs: Pipeline, kleines → großes Modell.</summary>
    public string Beschreibung => $"{Pipeline}, {KleinesModell} → {GrossesModell ?? "keine Eskalation"}";

    public static Einstellungen Aus(IConfiguration config) => new(
        config["Extraktion:Pipeline"] ?? "auto",
        Pflicht(config, "Extraktion:KleinesModell"),
        Pflicht(config, "Extraktion:GrossesModell"),
        config.GetSection("Extraktion:Schwellwerte").GetChildren()
            .ToDictionary(s => s["Modell"] ?? throw new InvalidOperationException("Extraktion:Schwellwerte: Eintrag ohne Modell."),
                s => s.GetValue<double>("Wert")));

    /// <summary>Schwellwert der Vorgangs-Confidence für ein Modell; die Werte bestimmt die Kalibrierung (Ticket 17).</summary>
    public double Schwellwert(string modell) => Schwellwerte.TryGetValue(modell, out var wert)
        ? wert
        : throw new InvalidOperationException($"Für das Modell {modell} ist kein Schwellwert eingestellt (Extraktion:Schwellwerte).");

    /// <summary>Prüfkontext eines Vorgangs: Ein Vorgang im Evaluationslauf bucht unter dem Lauf als Mandant.</summary>
    public Pruefkontext Kontext(Vorgang vorgang) => new(vorgang.Id.ToString(), vorgang.IstFastPath, Stichtag, vorgang.LaufId?.ToString());

    private static string Pflicht(IConfiguration config, string schluessel) =>
        config[schluessel] ?? throw new InvalidOperationException($"{schluessel} ist nicht gesetzt.");
}

public sealed class Einstellungsquelle(KernDb db, IConfiguration config)
{
    public async Task<Einstellungen> FuerAsync(Vorgang vorgang, CancellationToken ct) =>
        vorgang.LaufId is { } lauf
            ? (await db.Laeufe.AsNoTracking().SingleAsync(l => l.Id == lauf, ct)).Einstellungen()
            : Einstellungen.Aus(config);
}

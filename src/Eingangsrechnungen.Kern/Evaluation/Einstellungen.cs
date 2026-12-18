using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Vorgaenge;
using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.Kern.Evaluation;

/// <summary>Womit ein Vorgang ausgelesen und geleitet wird: im Betrieb aus der Konfiguration, im Evaluationslauf aus dessen Konfiguration.</summary>
/// <param name="Modell">Das Modell, das aus dem Docling-Text die Rechnung ausliest (ADR 0003).</param>
/// <param name="Pruefmodell">Das Modell, das im Bildabgleich die Seiten abschreibt.</param>
/// <param name="Stichtag">Bezugsdatum für „Datum plausibel“; null: Pruefung:Stichtag oder heute.</param>
/// <param name="FastPath">False: E-Rechnungen werden wie gewöhnliche PDFs ausgelesen (ZUGFeRD-Realitätscheck).</param>
public sealed record Einstellungen(string Modell, string Pruefmodell, DateOnly? Stichtag = null, bool FastPath = true)
{
    public static Einstellungen Aus(IConfiguration config) => new(Pflicht(config, "Extraktion:Modell"), Pflicht(config, "Extraktion:Pruefmodell"));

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

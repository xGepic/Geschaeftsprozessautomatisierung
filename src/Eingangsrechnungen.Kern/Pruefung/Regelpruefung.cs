using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Kern.Pruefung;

/// <summary>Alle Prüfregeln für eine Rechnung, wie das Routing und die Korrektur im Prüffall sie gleichermaßen brauchen.</summary>
public sealed class Regelpruefung(AuslesebedingtePruefung auslesebedingt, FachlichePruefung fachlich)
{
    /// <summary>Rechnung und Gutschrift laufen durch alle Regeln; Mahnung und Sonstiges werden nie gebucht.</summary>
    public async Task<List<Verstoss>> PruefenAsync(JsonObject rechnung, Pruefkontext kontext, CancellationToken ct) =>
        (string?)rechnung["dokumenttyp"] switch
        {
            "Mahnung" => [await fachlich.MahnungPruefenAsync(rechnung, kontext.Mandant, ct)],
            "Sonstiges" => [Regeln.KeinRechnungsdokument.Verletzt("Sonstiges: kein Rechnungsdokument (z. B. Lieferschein oder Werbung). Aussortieren.")],
            _ => [.. auslesebedingt.Pruefen(rechnung, kontext.FastPath, kontext.Stichtag),
                  .. await fachlich.PruefenAsync(rechnung, kontext.IdempotenzKey, kontext.Mandant, ct)],
        };
}

/// <param name="IdempotenzKey">Key der Buchung dieses Vorgangs; die eigene Buchung ist keine Dublette.</param>
/// <param name="FastPath">Aus dem E-Rechnungs-Fast-Path: Ohne Positionen (nur Summen je Steuersatz) entfallen die Positionsregeln.</param>
/// <param name="Stichtag">Bezugsdatum für „Datum plausibel“; null: Pruefung:Stichtag oder heute. Ein Evaluationslauf setzt den seines Datensatzes.</param>
/// <param name="Mandant">Mandant im Zielsystem; null im Betrieb, sonst der Evaluationslauf.</param>
public sealed record Pruefkontext(string IdempotenzKey, bool FastPath, DateOnly? Stichtag = null, string? Mandant = null);

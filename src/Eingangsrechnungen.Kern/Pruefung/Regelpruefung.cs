using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Kern.Pruefung;

/// <summary>Alle Prüfregeln für eine Rechnung, wie das Routing und die Korrektur im Prüffall sie gleichermaßen brauchen.</summary>
public sealed class Regelpruefung(AuslesebedingtePruefung auslesebedingt, FachlichePruefung fachlich)
{
    /// <summary>Rechnung und Gutschrift laufen durch alle Regeln; Mahnung und Sonstiges werden nie gebucht.</summary>
    /// <param name="idempotenzKey">Key der Buchung dieses Vorgangs; die eigene Buchung ist keine Dublette.</param>
    /// <param name="fastPath">Aus dem E-Rechnungs-Fast-Path: Ohne Positionen (nur Summen je Steuersatz) entfallen die Positionsregeln.</param>
    public async Task<List<Verstoss>> PruefenAsync(JsonObject rechnung, string idempotenzKey, bool fastPath, CancellationToken ct) =>
        (string?)rechnung["dokumenttyp"] switch
        {
            "Mahnung" => [await fachlich.MahnungPruefenAsync(rechnung, ct)],
            "Sonstiges" => [Regeln.KeinRechnungsdokument.Verletzt("Sonstiges: kein Rechnungsdokument (z. B. Lieferschein oder Werbung). Aussortieren.")],
            _ => [.. auslesebedingt.Pruefen(rechnung, fastPath), .. await fachlich.PruefenAsync(rechnung, idempotenzKey, ct)],
        };
}

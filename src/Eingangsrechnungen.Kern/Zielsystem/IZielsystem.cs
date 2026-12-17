using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Kern.Zielsystem;

/// <summary>Adapter-Schnittstelle zum Zielsystem: Der Kern kennt nur sie, der ERP-Mock ist eine Implementierung.</summary>
public interface IZielsystem
{
    Task<IReadOnlyList<Lieferant>> LieferantenAsync(CancellationToken ct);
    Task<IReadOnlyList<Bestellung>> BestellungenAsync(CancellationToken ct);

    /// <summary>Ist eine Eingangsrechnung dieses Lieferanten mit dieser Rechnungsnummer schon gebucht?
    /// Eine Buchung unter <paramref name="idempotenzKey"/> zählt nicht: Das ist die eigene, deren Antwort verloren ging.</summary>
    /// <param name="mandant">Null im Betrieb; ein Evaluationslauf bucht unter eigenem Mandanten.</param>
    Task<bool> IstGebuchtAsync(string lieferant, string rechnungsnummer, string? idempotenzKey, string? mandant, CancellationToken ct);

    /// <summary>Bucht idempotent: Derselbe Key liefert dieselbe Buchung. Ist die Rechnung schon unter einem anderen Key gebucht, ist die Buchungsnummer null.</summary>
    Task<Buchungsergebnis> BuchenAsync(string idempotenzKey, string? mandant, JsonObject rechnung, CancellationToken ct);
}

public sealed record Lieferant(string Id, string Name, string? UstIdnr, string? Iban);

public sealed record Bestellung(string Nummer, string LieferantId, decimal Betrag);

public sealed record Buchungsergebnis(string? Buchungsnummer);

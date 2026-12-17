using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Kern.Zielsystem;

public sealed class ErpMockAdapter(HttpClient http) : IZielsystem
{
    public async Task<IReadOnlyList<Lieferant>> LieferantenAsync(CancellationToken ct) =>
        await http.GetFromJsonAsync<List<Lieferant>>("/lieferanten", ct) ?? [];

    public async Task<IReadOnlyList<Bestellung>> BestellungenAsync(CancellationToken ct) =>
        await http.GetFromJsonAsync<List<Bestellung>>("/bestellungen", ct) ?? [];

    public async Task<bool> IstGebuchtAsync(string lieferant, string rechnungsnummer, string? idempotenzKey, string? mandant, CancellationToken ct)
    {
        var pfad = $"/buchungen?lieferant={Uri.EscapeDataString(lieferant)}&rechnungsnummer={Uri.EscapeDataString(rechnungsnummer)}";
        using var anfrage = MitMandant(new HttpRequestMessage(HttpMethod.Get, pfad), mandant);
        using var antwort = await http.SendAsync(anfrage, ct);
        antwort.EnsureSuccessStatusCode();
        return (await antwort.Content.ReadFromJsonAsync<JsonArray>(ct) ?? []).Any(b => (string?)b?["idempotenzKey"] != idempotenzKey);
    }

    public async Task<Buchungsergebnis> BuchenAsync(string idempotenzKey, string? mandant, JsonObject rechnung, CancellationToken ct)
    {
        using var anfrage = MitMandant(new HttpRequestMessage(HttpMethod.Post, "/buchungen") { Content = JsonContent.Create(rechnung) }, mandant);
        anfrage.Headers.Add("Idempotency-Key", idempotenzKey);
        using var antwort = await http.SendAsync(anfrage, ct);
        if (antwort.StatusCode == HttpStatusCode.Conflict) return new(null);
        antwort.EnsureSuccessStatusCode();
        var buchung = await antwort.Content.ReadFromJsonAsync<JsonObject>(ct);
        return new((string)buchung!["buchungsnummer"]!);
    }

    private static HttpRequestMessage MitMandant(HttpRequestMessage anfrage, string? mandant)
    {
        if (mandant is not null) anfrage.Headers.Add("Mandant", mandant);
        return anfrage;
    }
}

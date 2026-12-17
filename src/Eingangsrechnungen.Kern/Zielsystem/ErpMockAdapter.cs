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

    public async Task<Buchungsergebnis> BuchenAsync(string idempotenzKey, JsonObject rechnung, CancellationToken ct)
    {
        using var anfrage = new HttpRequestMessage(HttpMethod.Post, "/buchungen") { Content = JsonContent.Create(rechnung) };
        anfrage.Headers.Add("Idempotency-Key", idempotenzKey);
        using var antwort = await http.SendAsync(anfrage, ct);
        if (antwort.StatusCode == HttpStatusCode.Conflict) return new(null);
        antwort.EnsureSuccessStatusCode();
        var buchung = await antwort.Content.ReadFromJsonAsync<JsonObject>(ct);
        return new((string)buchung!["buchungsnummer"]!);
    }
}

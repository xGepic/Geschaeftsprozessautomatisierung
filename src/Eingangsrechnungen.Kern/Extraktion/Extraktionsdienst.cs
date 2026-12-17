using System.Text.Json;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Kern.Extraktion;

/// <summary>Few-Shot-Beispiel: das Original als Data-URL (der Dienst macht daraus Text oder Bild, passend zur Pipeline) und die korrigierten Felder.</summary>
public sealed record Beispiel(string Dokument, JsonObject Felder);

/// <summary>Client des zustandslosen Python-Extraktionsdienstes (ADR 0001).</summary>
public sealed class Extraktionsdienst(HttpClient http)
{
    /// <summary>Liest ein Dokument aus und gibt die Antwort des Dienstes als JSON zurück.</summary>
    public async Task<string> AuslesenAsync(
        byte[] dokument, string dateiname, string inhaltstyp, string pipeline, string modell, IReadOnlyList<Beispiel> beispiele, CancellationToken ct)
    {
        var datei = new ByteArrayContent(dokument);
        datei.Headers.ContentType = new(inhaltstyp);
        using var formular = new MultipartFormDataContent
        {
            { new StringContent(pipeline), "pipeline" },
            { new StringContent(modell), "modell" },
            { datei, "dokument", dateiname },
        };
        if (beispiele.Count > 0) formular.Add(new StringContent(JsonSerializer.Serialize(beispiele, JsonSerializerOptions.Web)), "beispiele");
        using var antwort = await http.PostAsync("/auslesen", formular, ct);
        var inhalt = await antwort.Content.ReadAsStringAsync(ct);
        if (!antwort.IsSuccessStatusCode)
            throw new HttpRequestException($"Extraktionsdienst antwortet {(int)antwort.StatusCode}: {inhalt}", null, antwort.StatusCode);
        return inhalt;
    }

    /// <summary>Seitenbilder als Data-URLs, für die Fundstellen auf der Prüfoberfläche.</summary>
    public async Task<List<string>> SeitenbilderAsync(byte[] dokument, string dateiname, string inhaltstyp, CancellationToken ct)
    {
        var datei = new ByteArrayContent(dokument);
        datei.Headers.ContentType = new(inhaltstyp);
        using var formular = new MultipartFormDataContent { { datei, "dokument", dateiname } };
        using var antwort = await http.PostAsync("/seitenbilder", formular, ct);
        antwort.EnsureSuccessStatusCode();
        return (await antwort.Content.ReadFromJsonAsync<List<string>>(ct))!;
    }
}

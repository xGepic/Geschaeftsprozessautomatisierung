namespace Eingangsrechnungen.Kern.Extraktion;

/// <summary>Client des zustandslosen Python-Extraktionsdienstes (ADR 0001).</summary>
public sealed class Extraktionsdienst(HttpClient http)
{
    /// <summary>Liest ein Dokument aus (Docling-Text, dann das Modell) und gibt die Antwort des Dienstes als JSON zurück.</summary>
    public async Task<string> AuslesenAsync(byte[] dokument, string dateiname, string inhaltstyp, string modell, CancellationToken ct)
    {
        var datei = new ByteArrayContent(dokument);
        datei.Headers.ContentType = new(inhaltstyp);
        using var formular = new MultipartFormDataContent
        {
            { new StringContent(modell), "modell" },
            { datei, "dokument", dateiname },
        };
        using var antwort = await http.PostAsync("/auslesen", formular, ct);
        var inhalt = await antwort.Content.ReadAsStringAsync(ct);
        if (!antwort.IsSuccessStatusCode)
            throw new HttpRequestException($"Extraktionsdienst antwortet {(int)antwort.StatusCode}: {inhalt}", null, antwort.StatusCode);
        return inhalt;
    }

    /// <summary>Lässt das Prüfmodell das Dokument in Streifen abschreiben (Bildabgleich); die Antwort des Dienstes als JSON.</summary>
    public async Task<string> AbschreibenAsync(byte[] dokument, string dateiname, string inhaltstyp, string pruefmodell, CancellationToken ct)
    {
        var datei = new ByteArrayContent(dokument);
        datei.Headers.ContentType = new(inhaltstyp);
        using var formular = new MultipartFormDataContent { { new StringContent(pruefmodell), "modell" }, { datei, "dokument", dateiname } };
        using var antwort = await http.PostAsync("/abschreiben", formular, ct);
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

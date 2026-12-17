namespace Eingangsrechnungen.Kern.Extraktion;

/// <summary>Client des zustandslosen Python-Extraktionsdienstes (ADR 0001).</summary>
public sealed class Extraktionsdienst(HttpClient http)
{
    /// <summary>Liest ein Dokument aus und gibt die Antwort des Dienstes als JSON zurück.</summary>
    public async Task<string> AuslesenAsync(byte[] dokument, string dateiname, string inhaltstyp, string modell, CancellationToken ct)
    {
        var datei = new ByteArrayContent(dokument);
        datei.Headers.ContentType = new(inhaltstyp);
        using var formular = new MultipartFormDataContent
        {
            { new StringContent("vision"), "pipeline" },  // OCR-Pfad und automatische Wahl folgen mit Ticket 10
            { new StringContent(modell), "modell" },
            { datei, "dokument", dateiname },
        };
        using var antwort = await http.PostAsync("/auslesen", formular, ct);
        var inhalt = await antwort.Content.ReadAsStringAsync(ct);
        if (!antwort.IsSuccessStatusCode)
            throw new HttpRequestException($"Extraktionsdienst antwortet {(int)antwort.StatusCode}: {inhalt}", null, antwort.StatusCode);
        return inhalt;
    }
}

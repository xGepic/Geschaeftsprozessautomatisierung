using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.Pruefung;
using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.Kern.Vorgaenge;

/// <summary>
/// Zwei feste Prüffälle zum Herzeigen, aus Testrechnungen samt gespeichertem Ausleseergebnis (Ordner Vorfuehrung):
/// eine fehlerfreie und eine mit eingebautem Summenfehler. Der Kern legt sie beim Start an, wenn sie fehlen;
/// Freigeben und Ablehnen sind gesperrt, damit sie offen bleiben. Erkannt werden sie am Hash ihres PDFs.
/// </summary>
public static class Vorfuehrung
{
    public const string Gesperrt = "Vorführfall: nur zum Ansehen, Freigeben und Ablehnen sind gesperrt.";

    private static readonly Lazy<Dictionary<string, string>> Dateien = new(() =>
        Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Vorfuehrung"), "*.pdf")
            .ToDictionary(pdf => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(pdf)))));

    public static string[] Hashes => [.. Dateien.Value.Keys];

    public static bool Ist(Vorgang vorgang) => vorgang.LaufId is null && Dateien.Value.ContainsKey(vorgang.Hash);

    /// <exception cref="InvalidOperationException">Der Vorgang ist ein Vorführfall.</exception>
    public static void NichtEntscheiden(Vorgang vorgang)
    {
        if (Ist(vorgang)) throw new InvalidOperationException(Gesperrt);
    }

    public static async Task AnlegenAsync(KernDb db, Originale originale, CancellationToken ct)
    {
        foreach (var (hash, pdf) in Dateien.Value)
        {
            if (await db.Vorgaenge.AnyAsync(v => v.Hash == hash && v.LaufId == null, ct)) continue;
            var daten = JsonNode.Parse(await File.ReadAllTextAsync(Path.ChangeExtension(pdf, ".json"), ct))!;
            await originale.SpeichernAsync(hash, await File.ReadAllBytesAsync(pdf, ct), ct);
            var vorgang = Vorgang.Eingehen(hash, Path.GetFileName(pdf), "application/pdf");
            vorgang.Ausgelesen(daten["extraktion"]!.ToJsonString());
            vorgang.ZurPruefung(daten["pruefgruende"].Deserialize<List<Verstoss>>(JsonSerializerOptions.Web)!);
            db.Vorgaenge.Add(vorgang);
        }
        await db.SaveChangesAsync(ct);
    }
}

using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.Vorgaenge;
using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.Kern.Evaluation;

/// <summary>Start eines Evaluationslaufs. Fehlt eine Angabe, gilt die Konfiguration des Betriebs.</summary>
/// <param name="Ordner">Relativ zum Datenpfad (Evaluation:Datenpfad), z. B. testdaten/dokumente.</param>
/// <param name="OhneEskalation">Nur das kleine Modell; Unsicheres wird gleich Prüffall.</param>
/// <param name="Schwellwerte">Ersetzen einzelne Schwellwerte der Konfiguration.</param>
/// <param name="Teil">kalibrierung oder test; nur Dokumente dieses Teils.</param>
/// <param name="Form">digital oder scan; nur Dokumente dieser Form.</param>
/// <param name="Jedes">Nur jedes n-te Dokument (Stichprobe), in der Reihenfolge der Dokument-IDs.</param>
/// <param name="FastPath">False: E-Rechnungen werden wie gewöhnliche PDFs ausgelesen.</param>
/// <param name="Korrekturen">Statt eines Ordners: das Korrektur-Testset, die korrigierten Werte gelten als Ground Truth.</param>
public sealed record Laufanfrage(
    string? Ordner = null, string? Bezeichnung = null, string? Pipeline = null, string? KleinesModell = null, string? GrossesModell = null,
    bool OhneEskalation = false, Dictionary<string, double>? Schwellwerte = null, string? Teil = null, string? Form = null,
    int Jedes = 1, bool FastPath = true, bool Korrekturen = false);

/// <summary>Batch-Import aus einem Ordner, wahlweise als Evaluationslauf mit Ground Truth.</summary>
public sealed class Laeufe(KernDb db, VorgangService vorgaenge, Originale originale, IConfiguration config)
{
    private static readonly Dictionary<string, string> Inhaltstypen = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf", [".xml"] = "application/xml", [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg",
    };

    /// <summary>Reicht jedes Dokument des Ordners als gewöhnlichen Vorgang ein.</summary>
    /// <exception cref="ArgumentException">Ordner außerhalb des Datenpfads oder nicht vorhanden.</exception>
    public async Task<List<(Vorgang Vorgang, bool Bestehend)>> ImportierenAsync(string? ordner, CancellationToken ct)
    {
        var ergebnis = new List<(Vorgang, bool)>();
        foreach (var datei in Dateien(ordner))
            ergebnis.Add(await vorgaenge.EinreichenAsync(Path.GetFileName(datei), Inhaltstypen[Path.GetExtension(datei)], await File.ReadAllBytesAsync(datei, ct), ct));
        return ergebnis;
    }

    /// <summary>Legt den Lauf an und reicht jedes Dokument als Vorgang des Laufs ein; verarbeitet wird im Hintergrund.</summary>
    /// <exception cref="ArgumentException">Ungültige Anfrage, Ordner ohne Dokumente oder ohne Ground Truth.</exception>
    public async Task<Evaluationslauf> StartenAsync(Laufanfrage anfrage, CancellationToken ct)
    {
        if (anfrage.Jedes < 1) throw new ArgumentException("„jedes“ muss mindestens 1 sein.");
        var dokumente = anfrage.Korrekturen ? await KorrekturTestsetAsync(ct) : await DatensatzAsync(anfrage.Ordner, ct);
        dokumente = [.. dokumente
            .Where(d => anfrage.Teil is null || (string?)d.Wahrheit["teil"] == anfrage.Teil)
            .Where(d => anfrage.Form is null || ((string?)d.Wahrheit["form"])?.StartsWith(anfrage.Form, StringComparison.Ordinal) == true)
            .Where((_, i) => i % anfrage.Jedes == 0)];
        if (dokumente.Count == 0) throw new ArgumentException("Der Lauf enthält keine Dokumente (Ordner leer oder alles herausgefiltert).");
        if (dokumente.Select(d => (string?)d.Wahrheit["stichtag"]).Distinct().ToList() is { Count: > 1 } stichtage)
            throw new ArgumentException($"Die Ground Truth nennt mehrere Stichtage: {string.Join(", ", stichtage)}.");

        var basis = Einstellungen.Aus(config);
        var einstellungen = basis with
        {
            Pipeline = anfrage.Pipeline ?? basis.Pipeline,
            KleinesModell = anfrage.KleinesModell ?? basis.KleinesModell,
            GrossesModell = anfrage.OhneEskalation ? null : anfrage.GrossesModell ?? basis.GrossesModell,
            Schwellwerte = new(basis.Schwellwerte.Concat(anfrage.Schwellwerte ?? []).GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.Last().Value)),
            Stichtag = (string?)dokumente[0].Wahrheit["stichtag"] is { } stichtag ? DateOnly.Parse(stichtag, System.Globalization.CultureInfo.InvariantCulture) : null,
            FastPath = anfrage.FastPath,
        };
        if (!Einstellungen.Pipelines.Contains(einstellungen.Pipeline))
            throw new ArgumentException($"Pipeline muss auto, ocr oder vision sein, nicht „{einstellungen.Pipeline}“.");
        foreach (var modell in new[] { einstellungen.KleinesModell, einstellungen.GrossesModell }.OfType<string>())
            if (!einstellungen.Schwellwerte.ContainsKey(modell)) throw new ArgumentException($"Für das Modell {modell} fehlt ein Schwellwert.");

        var lauf = new Evaluationslauf
        {
            Bezeichnung = anfrage.Bezeichnung ?? $"{einstellungen.Pipeline}, {einstellungen.KleinesModell} → {einstellungen.GrossesModell ?? "keine Eskalation"}",
            Quelle = anfrage.Korrekturen ? Evaluationslauf.KorrekturTestset : anfrage.Ordner!,
            Teil = anfrage.Teil, Form = anfrage.Form,
            KernVersion = typeof(Laeufe).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unbekannt",
            Konfiguration = JsonSerializer.Serialize(einstellungen, JsonSerializerOptions.Web),
        };
        db.Laeufe.Add(lauf);
        await db.SaveChangesAsync(ct);  // vor dem ersten Vorgang: Die Schritte lesen die Einstellungen des Laufs
        await EinreichenAsync(lauf, dokumente, ct);
        return lauf;
    }

    /// <summary>Reicht weitere Dokumente in einen bestehenden Lauf ein, mit dessen Einstellungen; etwa nach Korrekturen (Lerneffekt).</summary>
    /// <exception cref="ArgumentException">Ordner ungültig, oder die Ground Truth nennt einen anderen Stichtag.</exception>
    public async Task<Evaluationslauf?> ErgaenzenAsync(Guid id, string? ordner, CancellationToken ct)
    {
        if (await db.Laeufe.Include(l => l.Dokumente).SingleOrDefaultAsync(l => l.Id == id, ct) is not { } lauf) return null;
        var dokumente = await DatensatzAsync(ordner, ct);
        var stichtag = lauf.Einstellungen().Stichtag?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        if (dokumente.FirstOrDefault(d => (string?)d.Wahrheit["stichtag"] != stichtag) is { } anders)
            throw new ArgumentException($"{anders.Id} hat einen anderen Stichtag als der Lauf ({stichtag ?? "keiner"}).");
        await EinreichenAsync(lauf, dokumente, ct);
        return lauf;
    }

    private async Task EinreichenAsync(Evaluationslauf lauf, List<Dokument> dokumente, CancellationToken ct)
    {
        foreach (var (id, name, inhaltstyp, inhalt, wahrheit) in dokumente)
        {
            var (vorgang, _) = await vorgaenge.EinreichenAsync(name, inhaltstyp, await inhalt(), ct, lauf.Id);
            lauf.Dokumente.Add(new Laufdokument { VorgangId = vorgang.Id, DokumentId = id, GroundTruth = wahrheit.ToJsonString() });
        }
        await db.SaveChangesAsync(ct);
    }

    private sealed record Dokument(string Id, string Name, string Inhaltstyp, Func<Task<byte[]>> Inhalt, JsonObject Wahrheit);

    private async Task<List<Dokument>> DatensatzAsync(string? ordner, CancellationToken ct)
    {
        var dokumente = new List<Dokument>();
        foreach (var datei in Dateien(ordner))
        {
            var json = Path.ChangeExtension(datei, ".json");
            if (!File.Exists(json)) throw new ArgumentException($"Zu {Path.GetFileName(datei)} fehlt die Ground Truth {Path.GetFileName(json)}.");
            var wahrheit = JsonNode.Parse(await File.ReadAllTextAsync(json, ct)) as JsonObject;
            if (wahrheit?["rechnung"] is not JsonObject)
                throw new ArgumentException($"{Path.GetFileName(json)} enthält keine Rechnung (Format des Testdatengenerators).");
            dokumente.Add(new((string?)wahrheit["id"] ?? Path.GetFileNameWithoutExtension(datei), Path.GetFileName(datei),
                Inhaltstypen[Path.GetExtension(datei)], () => File.ReadAllBytesAsync(datei, ct), wahrheit));
        }
        return dokumente;
    }

    /// <summary>Korrigierte Vorgänge des Betriebs, die jüngsten zuletzt: Original erneut auslesen, die Korrektur ist die Ground Truth.</summary>
    private async Task<List<Dokument>> KorrekturTestsetAsync(CancellationToken ct) =>
        [.. (await db.Vorgaenge.AsNoTracking().Where(v => v.LaufId == null && v.Korrektur != null).OrderBy(v => v.EingegangenAm).ToListAsync(ct))
            .Select(v => new Dokument(v.Id.ToString(), v.Dateiname, v.Inhaltstyp, () => originale.LesenAsync(v.Hash, ct),
                new JsonObject { ["rechnung"] = v.Rechnung(), ["korrigiert"] = v.Id.ToString() }))];

    /// <summary>Dokumente des Ordners in der Reihenfolge ihrer Namen (= Dokument-IDs des Generators).</summary>
    private IEnumerable<string> Dateien(string? ordner)
    {
        var wurzel = Path.GetFullPath(config["Evaluation:Datenpfad"] ?? throw new InvalidOperationException("Evaluation:Datenpfad ist nicht gesetzt."));
        if (string.IsNullOrWhiteSpace(ordner)) throw new ArgumentException("Ein Ordner relativ zum Datenpfad ist anzugeben.");
        var pfad = Path.GetFullPath(Path.Combine(wurzel, ordner));
        // Der Ordner kommt von außen: nur unterhalb des Datenpfads lesen.
        if (Path.GetRelativePath(wurzel, pfad) is var relativ && (relativ.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relativ)))
            throw new ArgumentException($"Der Ordner „{ordner}“ liegt nicht unterhalb des Datenpfads.");
        if (!Directory.Exists(pfad)) throw new ArgumentException($"Den Ordner „{ordner}“ gibt es nicht.");
        return Directory.EnumerateFiles(pfad).Where(d => Inhaltstypen.ContainsKey(Path.GetExtension(d))).Order(StringComparer.Ordinal);
    }

    public Task<List<Evaluationslauf>> ListeAsync(CancellationToken ct) =>
        db.Laeufe.AsNoTracking().OrderByDescending(l => l.GestartetAm).ToListAsync(ct);

    /// <summary>Bestimmt den Schwellwert des Modells eines abgeschlossenen Laufs ohne Eskalation und speichert ihn am Lauf.</summary>
    /// <exception cref="InvalidOperationException">Lauf mit Eskalation oder noch nicht abgeschlossen.</exception>
    public async Task<Kalibrierungsergebnis?> KalibrierenAsync(Guid id, CancellationToken ct)
    {
        if (await LadenAsync(id, ct) is not var (lauf, kennzahlen, dokumente)) return null;
        var einstellungen = lauf.Einstellungen();
        if (einstellungen.GrossesModell is not null)
            throw new InvalidOperationException("Kalibriert wird je Modell auf einem Lauf ohne Eskalation (ohneEskalation).");
        if (!kennzahlen.Abgeschlossen) throw new InvalidOperationException("Der Lauf ist noch nicht abgeschlossen.");
        if (lauf.Dokumente.Any(d => (string?)JsonNode.Parse(d.GroundTruth)?["teil"] != "kalibrierung"))
            throw new InvalidOperationException("Kalibriert wird nur auf dem Kalibrierungsteil (Ground Truth „teil“: kalibrierung).");
        var ergebnis = Kalibrierung.Suchen(einstellungen.KleinesModell, dokumente);
        var gespeichert = await db.Laeufe.SingleAsync(l => l.Id == id, ct);
        gespeichert.Kalibriert(JsonSerializer.SerializeToNode(ergebnis, JsonSerializerOptions.Web)!.AsObject());
        await db.SaveChangesAsync(ct);
        return ergebnis;
    }

    /// <summary>Lauf mit Kennzahlen und Ergebnis pro Dokument; null, wenn es ihn nicht gibt.</summary>
    public async Task<(Evaluationslauf Lauf, Kennzahlen Kennzahlen, List<Dokumentergebnis> Dokumente)?> LadenAsync(Guid id, CancellationToken ct)
    {
        if (await db.Laeufe.AsNoTracking().Include(l => l.Dokumente).SingleOrDefaultAsync(l => l.Id == id, ct) is not { } lauf) return null;
        var vorgaengeDesLaufs = await db.Vorgaenge.AsNoTracking().Include(v => v.Ereignisse).Where(v => v.LaufId == id).ToDictionaryAsync(v => v.Id, ct);
        var (kennzahlen, dokumente) = Kennzahlen.Berechnen(lauf.Dokumente.OrderBy(d => d.Id).Select(d => (d, vorgaengeDesLaufs[d.VorgangId])));
        return (lauf, kennzahlen, dokumente);
    }
}

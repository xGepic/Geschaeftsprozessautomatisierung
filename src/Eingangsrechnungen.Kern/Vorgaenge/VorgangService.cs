using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.Evaluation;
using Eingangsrechnungen.Kern.Pruefung;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.Kern.Vorgaenge;

/// <summary>Vorgangs-Schnittstelle: dieselben Operationen für HTTP-API und Blazor-Oberfläche.</summary>
public sealed class VorgangService(KernDb db, IBackgroundJobClient jobs, Originale originale, Regelpruefung regeln, Einstellungsquelle einstellungen)
{
    /// <summary>Legt einen Vorgang an; dieselbe Datei (gleicher SHA-256) verweist auf den bestehenden, im Evaluationslauf auf den desselben Laufs.</summary>
    public async Task<(Vorgang Vorgang, bool Bestehend)> EinreichenAsync(
        string dateiname, string inhaltstyp, byte[] inhalt, CancellationToken ct, Guid? laufId = null)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(inhalt));
        if (await db.Vorgaenge.SingleOrDefaultAsync(v => v.Hash == hash && v.LaufId == laufId, ct) is { } bestehend)
            return (bestehend, true);

        await originale.SpeichernAsync(hash, inhalt, ct);
        var vorgang = Vorgang.Eingehen(hash, dateiname, inhaltstyp, laufId);
        db.Vorgaenge.Add(vorgang);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();  // kam dieselbe Datei gleichzeitig ein zweites Mal, gilt der andere Vorgang
            if (await db.Vorgaenge.SingleOrDefaultAsync(v => v.Hash == hash && v.LaufId == laufId, ct) is { } gleichzeitig) return (gleichzeitig, true);
            throw;
        }
        // shortcut: Speichern und Einplanen sind nicht atomar; stürzt der Kern dazwischen ab, bleibt der Vorgang
        // in Eingegangen stehen. Upgrade: beim Start Eingegangene ohne Job neu einplanen oder Outbox.
        jobs.Enqueue<Schritte>(s => s.AuslesenAsync(vorgang.Id, null, CancellationToken.None));
        return (vorgang, false);
    }

    /// <summary>Offene Prüffälle des Betriebs, die ältesten zuerst; die eines Evaluationslaufs stehen bei ihrem Lauf.</summary>
    public Task<List<Vorgang>> PrueffaelleAsync(CancellationToken ct) =>
        db.Vorgaenge.AsNoTracking().Where(v => v.Zustand == Zustand.Prüffall && v.LaufId == null).OrderBy(v => v.EingegangenAm).ToListAsync(ct);

    /// <summary>Gibt einen Prüffall frei und plant die Buchung ein. Null, wenn es den Vorgang nicht gibt.</summary>
    /// <exception cref="InvalidOperationException">Kein Prüffall, oder Mahnung bzw. Sonstiges.</exception>
    /// <exception cref="ArgumentException">Bearbeitungszeit negativ.</exception>
    public async Task<Vorgang?> FreigebenAsync(Guid id, TimeSpan? bearbeitungszeit, CancellationToken ct)
    {
        if (await db.Vorgaenge.SingleOrDefaultAsync(v => v.Id == id, ct) is not { } vorgang) return null;
        vorgang.Freigeben(bearbeitungszeit);
        await FreigegebenSpeichernAsync(vorgang, ct);
        return vorgang;
    }

    /// <summary>Lässt die Prüfregeln auf eine Korrektur laufen, ohne den Vorgang zu ändern. Null, wenn es den Vorgang nicht gibt.</summary>
    /// <exception cref="ArgumentException">Die Korrektur verletzt das Rechnungsschema.</exception>
    public async Task<List<Verstoss>?> KorrekturPruefenAsync(Guid id, JsonObject rechnung, CancellationToken ct) =>
        await db.Vorgaenge.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id, ct) is { } vorgang
            ? await RegelnAsync(vorgang, rechnung, ct)
            : null;

    /// <summary>Speichert die Korrektur eines Prüffalls und gibt ihn frei; verbleibende Verstöße stehen im Audit-Trail.</summary>
    /// <exception cref="ArgumentException">Schema verletzt oder Bearbeitungszeit negativ.</exception>
    /// <exception cref="InvalidOperationException">Kein Prüffall, oder die Korrektur ist keine Rechnung oder Gutschrift.</exception>
    public async Task<Vorgang?> KorrigierenUndFreigebenAsync(Guid id, JsonObject rechnung, TimeSpan? bearbeitungszeit, CancellationToken ct)
    {
        if (await db.Vorgaenge.SingleOrDefaultAsync(v => v.Id == id, ct) is not { } vorgang) return null;
        var verstoesse = await RegelnAsync(vorgang, rechnung, ct);
        vorgang.Korrigieren(rechnung, verstoesse);
        vorgang.Freigeben(bearbeitungszeit);
        await FreigegebenSpeichernAsync(vorgang, ct);
        return vorgang;
    }

    private async Task<List<Verstoss>> RegelnAsync(Vorgang vorgang, JsonObject rechnung, CancellationToken ct)
    {
        // Die Korrektur kommt von außen (API, Oberfläche): erst gegen das Schema, sonst laufen die Regeln auf fremder Struktur.
        if (Rechnungsschema.Fehler(rechnung) is [_, ..] fehler)
            throw new ArgumentException("Die Korrektur passt nicht zum Rechnungsschema: " + string.Join("; ", fehler));
        return await regeln.PruefenAsync(rechnung, (await einstellungen.FuerAsync(vorgang, ct)).Kontext(vorgang), ct);
    }

    private async Task FreigegebenSpeichernAsync(Vorgang vorgang, CancellationToken ct)
    {
        await SpeichernAsync(ct);
        // shortcut: wie beim Einreichen nicht atomar; stürzt der Kern dazwischen ab, bleibt der Vorgang Freigegeben stehen.
        // Upgrade wie dort: beim Start Freigegebene ohne Job neu einplanen oder Outbox.
        jobs.Enqueue<Schritte>(s => s.BuchenAsync(vorgang.Id, null, CancellationToken.None));
    }

    /// <summary>Lehnt einen Prüffall mit Begründung ab. Null, wenn es den Vorgang nicht gibt.</summary>
    /// <exception cref="ArgumentException">Begründung fehlt.</exception>
    /// <exception cref="InvalidOperationException">Kein Prüffall.</exception>
    public async Task<Vorgang?> AblehnenAsync(Guid id, string? begruendung, TimeSpan? bearbeitungszeit, CancellationToken ct)
    {
        if (await db.Vorgaenge.SingleOrDefaultAsync(v => v.Id == id, ct) is not { } vorgang) return null;
        vorgang.Ablehnen(begruendung, bearbeitungszeit);
        await SpeichernAsync(ct);
        return vorgang;
    }

    private async Task SpeichernAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("Der Vorgang wurde inzwischen geändert, etwa in einem anderen Fenster. Bitte neu laden.");
        }
    }

    /// <summary>Korrigierte Vorgänge mit ihrem Audit-Trail, die jüngsten zuerst; optional nur die eines Lieferanten.</summary>
    public Task<List<Vorgang>> KorrekturenAsync(string? lieferant, CancellationToken ct)
    {
        var schluessel = lieferant is null ? null : Vorgang.Lieferantenschluessel(lieferant);
        return db.Vorgaenge.AsNoTracking().Include(v => v.Ereignisse)
            .Where(v => v.Korrektur != null && (schluessel == null || v.KorrekturLieferant == schluessel))
            .OrderByDescending(v => v.KorrigiertAm).ToListAsync(ct);
    }

    /// <summary>Gemessene Bearbeitungszeiten (Sekunden) entschiedener Prüffälle des Betriebs: Grundlage der Prüfminuten im Dashboard.</summary>
    public async Task<List<double>> BearbeitungszeitenAsync(CancellationToken ct) =>
        [.. (await db.Vorgaenge.AsNoTracking().Where(v => v.LaufId == null).SelectMany(v => v.Ereignisse)
                .Where(e => e.Art == nameof(Zustand.Freigegeben) || e.Art == nameof(Zustand.Abgelehnt)).Select(e => e.Daten).ToListAsync(ct))
            .Select(d => (double?)JsonNode.Parse(d)!["bearbeitungszeit_s"]).OfType<double>()];

    public Task<List<Vorgang>> ListeAsync(CancellationToken ct) =>
        db.Vorgaenge.AsNoTracking().Where(v => v.LaufId == null).OrderByDescending(v => v.EingegangenAm).ToListAsync(ct);

    public async Task<(byte[] Inhalt, string Inhaltstyp)?> OriginalAsync(Guid id, CancellationToken ct) =>
        await db.Vorgaenge.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id, ct) is { } v
            ? (await originale.LesenAsync(v.Hash, ct), v.Inhaltstyp)
            : null;

    public Task<Vorgang?> LadenAsync(Guid id, CancellationToken ct) =>
        db.Vorgaenge.AsNoTracking().Include(v => v.Ereignisse.OrderBy(e => e.Id)).SingleOrDefaultAsync(v => v.Id == id, ct);
}

/// <summary>Ablage der Originaldokumente, adressiert per SHA-256-Hash.</summary>
public sealed class Originale(IConfiguration config)
{
    private readonly string _pfad = config["Originale:Pfad"]
        ?? throw new InvalidOperationException("Originale:Pfad ist nicht gesetzt.");

    public async Task SpeichernAsync(string hash, byte[] inhalt, CancellationToken ct)
    {
        Directory.CreateDirectory(_pfad);
        var datei = Path.Combine(_pfad, hash);
        if (File.Exists(datei)) return;
        // Erst vollständig schreiben, dann umbenennen: Ein Absturz hinterlässt nie eine halbe Datei unter dem Hash.
        var temp = $"{datei}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllBytesAsync(temp, inhalt, ct);
        try
        {
            File.Move(temp, datei);
        }
        catch (IOException) when (File.Exists(datei))
        {
            File.Delete(temp);  // gleichzeitiger Upload derselben Datei war schneller, Inhalt ist identisch
        }
    }

    public Task<byte[]> LesenAsync(string hash, CancellationToken ct) => File.ReadAllBytesAsync(Path.Combine(_pfad, hash), ct);
}

using System.Security.Cryptography;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.Kern.Vorgaenge;

/// <summary>Vorgangs-Schnittstelle: dieselben Operationen für HTTP-API und Blazor-Oberfläche.</summary>
public sealed class VorgangService(KernDb db, IBackgroundJobClient jobs, Originale originale)
{
    /// <summary>Legt einen Vorgang an; dieselbe Datei (gleicher SHA-256) verweist auf den bestehenden.</summary>
    public async Task<(Vorgang Vorgang, bool Bestehend)> EinreichenAsync(
        string dateiname, string inhaltstyp, byte[] inhalt, CancellationToken ct)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(inhalt));
        if (await db.Vorgaenge.SingleOrDefaultAsync(v => v.Hash == hash, ct) is { } bestehend)
            return (bestehend, true);

        await originale.SpeichernAsync(hash, inhalt, ct);
        var vorgang = Vorgang.Eingehen(hash, dateiname, inhaltstyp);
        db.Vorgaenge.Add(vorgang);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();  // kam dieselbe Datei gleichzeitig ein zweites Mal, gilt der andere Vorgang
            if (await db.Vorgaenge.SingleOrDefaultAsync(v => v.Hash == hash, ct) is { } gleichzeitig) return (gleichzeitig, true);
            throw;
        }
        // shortcut: Speichern und Einplanen sind nicht atomar; stürzt der Kern dazwischen ab, bleibt der Vorgang
        // in Eingegangen stehen. Upgrade: beim Start Eingegangene ohne Job neu einplanen oder Outbox.
        jobs.Enqueue<Schritte>(s => s.AuslesenAsync(vorgang.Id, null, CancellationToken.None));
        return (vorgang, false);
    }

    public Task<List<Vorgang>> ListeAsync(CancellationToken ct) =>
        db.Vorgaenge.AsNoTracking().OrderByDescending(v => v.EingegangenAm).ToListAsync(ct);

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

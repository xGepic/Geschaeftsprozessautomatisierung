using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.ErpMock;

public sealed class ErpDb(DbContextOptions<ErpDb> options) : DbContext(options)
{
    public DbSet<Lieferant> Lieferanten => Set<Lieferant>();
    public DbSet<Bestellung> Bestellungen => Set<Bestellung>();
    public DbSet<Buchung> Buchungen => Set<Buchung>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Bestellung>().HasKey(b => b.Nummer);
        model.Entity<Bestellung>().Property(b => b.Betrag).HasPrecision(18, 2);
        model.Entity<Buchung>().Property(b => b.Bruttobetrag).HasPrecision(18, 2);
        model.Entity<Buchung>().HasIndex(b => b.IdempotenzKey).IsUnique();
        model.Entity<Buchung>().Property(b => b.Dokumenttyp).HasMaxLength(20);
        // Dubletten auch auf Zielsystemseite abfangen (SPEC: Lieferant plus Rechnungsnummer), unabhängig von der Schreibweise
        model.Entity<Buchung>().Property(b => b.LieferantSchluessel).HasMaxLength(200);
        // Je Mandant: Ein Evaluationslauf bucht unter eigenem Mandanten und wiederholt so einen Datensatz ohne Dubletten.
        model.Entity<Buchung>().Property(b => b.Mandant).HasMaxLength(40);
        model.Entity<Buchung>().HasIndex(b => new { b.Mandant, b.LieferantSchluessel, b.Rechnungsnummer }).IsUnique();
    }

    /// <summary>Ersetzt Lieferanten und Bestellungen vollständig; Buchungen bleiben.</summary>
    public Task StammdatenErsetzenAsync(Stammdaten stammdaten, CancellationToken ct) =>
        // Die Retry-Strategie (Aspire) verlangt, dass eine eigene Transaktion als Ganzes wiederholbar ist.
        Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            ChangeTracker.Clear();
            await using var transaktion = await Database.BeginTransactionAsync(ct);
            await Bestellungen.ExecuteDeleteAsync(ct);
            await Lieferanten.ExecuteDeleteAsync(ct);
            Lieferanten.AddRange(stammdaten.Lieferanten);
            Bestellungen.AddRange(stammdaten.Bestellungen);
            await SaveChangesAsync(ct);
            await transaktion.CommitAsync(ct);
        });
}

/// <summary>Seed-Format des Testdatengenerators (stammdaten.json).</summary>
public sealed record Stammdaten(List<Lieferant> Lieferanten, List<Bestellung> Bestellungen)
{
    public IEnumerable<string> Fehler()
    {
        if (Lieferanten is null || Bestellungen is null)
        {
            yield return "„lieferanten“ und „bestellungen“ müssen angegeben sein.";
            yield break;
        }
        var ids = Lieferanten.Select(l => l.Id).ToList();
        foreach (var doppelt in ids.GroupBy(i => i).Where(g => g.Count() > 1))
            yield return $"Lieferant {doppelt.Key} kommt mehrfach vor.";
        foreach (var doppelt in Bestellungen.GroupBy(b => b.Nummer).Where(g => g.Count() > 1))
            yield return $"Bestellung {doppelt.Key} kommt mehrfach vor.";
        foreach (var b in Bestellungen.Where(b => !ids.Contains(b.LieferantId)))
            yield return $"Bestellung {b.Nummer} verweist auf unbekannten Lieferanten {b.LieferantId}.";
    }
}

public sealed class Lieferant
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? UstIdnr { get; init; }
    public string? Iban { get; init; }
}

public sealed class Bestellung
{
    public required string Nummer { get; init; }
    public required string LieferantId { get; init; }
    public decimal Betrag { get; init; }
}

public sealed class Buchung
{
    public int Id { get; private set; }
    public required string IdempotenzKey { get; init; }
    /// <summary>Leer im Betrieb; sonst der Evaluationslauf, unter dem gebucht wird.</summary>
    public string Mandant { get; init; } = "";
    public string? Lieferant { get; init; }
    public string? LieferantSchluessel { get; private init; }
    public string? Rechnungsnummer { get; init; }
    /// <summary>Rechnung oder Gutschrift; Mahnung und Sonstiges sind nicht buchbar.</summary>
    public required string Dokumenttyp { get; init; }
    public decimal? Bruttobetrag { get; init; }
    public required string Rechnung { get; init; }  // Rechnung nach schema/rechnung.schema.json
    public DateTimeOffset GebuchtAm { get; init; } = DateTimeOffset.UtcNow;
    public string Buchungsnummer => $"BU-{Id:D6}";

    public static readonly string[] BuchbareDokumenttypen = ["Rechnung", "Gutschrift"];

    public static Buchung Neu(string idempotenzKey, string mandant, string dokumenttyp, string? lieferant, string? rechnungsnummer, decimal? bruttobetrag, string rechnung) =>
        new()
        {
            IdempotenzKey = idempotenzKey, Mandant = mandant, Dokumenttyp = dokumenttyp, Lieferant = lieferant, LieferantSchluessel = Schluessel(lieferant),
            Rechnungsnummer = rechnungsnummer, Bruttobetrag = bruttobetrag, Rechnung = rechnung,
        };

    /// <summary>Lieferantenname ohne Leerraum und Groß-/Kleinschreibung: dieselbe Firma, anders ausgelesen.</summary>
    public static string? Schluessel(string? lieferant) =>
        lieferant is null ? null : new string(lieferant.Where(z => !char.IsWhiteSpace(z)).Take(200).ToArray()).ToUpperInvariant();
}

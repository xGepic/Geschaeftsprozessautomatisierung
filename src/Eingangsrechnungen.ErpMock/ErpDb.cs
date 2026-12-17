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
        // Dubletten auch auf Zielsystemseite abfangen (SPEC: Lieferant plus Rechnungsnummer)
        model.Entity<Buchung>().HasIndex(b => new { b.Lieferant, b.Rechnungsnummer }).IsUnique();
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
    public string? Lieferant { get; init; }
    public string? Rechnungsnummer { get; init; }
    public decimal? Bruttobetrag { get; init; }
    public required string Rechnung { get; init; }  // Rechnung nach schema/rechnung.schema.json
    public DateTimeOffset GebuchtAm { get; init; } = DateTimeOffset.UtcNow;
    public string Buchungsnummer => $"BU-{Id:D6}";
}

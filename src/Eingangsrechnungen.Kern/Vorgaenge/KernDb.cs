using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.Kern.Vorgaenge;

public sealed class KernDb(DbContextOptions<KernDb> options) : DbContext(options)
{
    public DbSet<Vorgang> Vorgaenge => Set<Vorgang>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var vorgang = model.Entity<Vorgang>();
        vorgang.HasIndex(v => v.Hash).IsUnique();
        vorgang.Property(v => v.Hash).HasMaxLength(64);
        vorgang.Property(v => v.Zustand).HasConversion<string>().HasMaxLength(20);
        vorgang.Property(v => v.ZustandVorFehler).HasConversion<string>().HasMaxLength(20);
        vorgang.Property(v => v.Pipeline).HasMaxLength(10);
        vorgang.HasMany(v => v.Ereignisse).WithOne().HasForeignKey(e => e.VorgangId);
    }
}

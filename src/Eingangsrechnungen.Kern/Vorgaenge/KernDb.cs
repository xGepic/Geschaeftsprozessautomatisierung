using Eingangsrechnungen.Kern.Evaluation;
using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.Kern.Vorgaenge;

public sealed class KernDb(DbContextOptions<KernDb> options) : DbContext(options)
{
    public DbSet<Vorgang> Vorgaenge => Set<Vorgang>();
    public DbSet<Evaluationslauf> Laeufe => Set<Evaluationslauf>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var vorgang = model.Entity<Vorgang>();
        // Dieselbe Datei ist je Evaluationslauf ein eigener Vorgang. Ohne Filter: Im Betrieb (LaufId null) bleibt der Hash eindeutig.
        vorgang.HasIndex(v => new { v.LaufId, v.Hash }).IsUnique().HasFilter(null);
        vorgang.Property(v => v.Hash).HasMaxLength(64);
        vorgang.Property(v => v.Zustand).HasConversion<string>().HasMaxLength(20);
        vorgang.Property(v => v.ZustandVorFehler).HasConversion<string>().HasMaxLength(20);
        vorgang.Property(v => v.Pipeline).HasMaxLength(10);
        vorgang.Property(v => v.KorrekturLieferant).HasMaxLength(200);
        vorgang.HasIndex(v => new { v.LaufId, v.KorrekturLieferant, v.KorrigiertAm });  // Few-Shot-Auswahl
        // Optimistische Sperre: Zwei Tabs, die denselben Prüffall freigeben und ablehnen, sollen nicht beide gewinnen.
        vorgang.Property<byte[]>("Version").IsRowVersion();
        vorgang.HasMany(v => v.Ereignisse).WithOne().HasForeignKey(e => e.VorgangId);

        var lauf = model.Entity<Evaluationslauf>();
        lauf.ToTable("Laeufe");
        lauf.Property(l => l.Bezeichnung).HasMaxLength(200);
        lauf.Property(l => l.Teil).HasMaxLength(20);
        lauf.Property(l => l.Form).HasMaxLength(20);
        lauf.Property(l => l.KernVersion).HasMaxLength(100);
        lauf.HasMany(l => l.Dokumente).WithOne().HasForeignKey(d => d.LaufId);
        lauf.HasMany<Vorgang>().WithOne().HasForeignKey(v => v.LaufId);
        model.Entity<Laufdokument>().ToTable("Laufdokumente").Property(d => d.DokumentId).HasMaxLength(100);
    }
}

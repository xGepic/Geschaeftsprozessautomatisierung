using Eingangsrechnungen.Kern.Extraktion;
using Eingangsrechnungen.Kern.Zielsystem;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.Kern.Vorgaenge;

/// <summary>Die Hintergrundschritte eines Vorgangs. Hangfire führt Jobs mindestens einmal aus, daher prüft jeder Schritt den Zustand.</summary>
public sealed class Schritte(
    KernDb db, Originale originale, Extraktionsdienst extraktion, IZielsystem zielsystem,
    IBackgroundJobClient jobs, IConfiguration config)
{
    public const string ExtraktionsQueue = "extraktion";

    [Queue(ExtraktionsQueue)]
    public async Task AuslesenAsync(Guid id, CancellationToken ct)
    {
        var vorgang = await db.Vorgaenge.SingleAsync(v => v.Id == id, ct);
        if (vorgang.Zustand == Zustand.Eingegangen)
        {
            var modell = config["Extraktion:KleinesModell"]
                ?? throw new InvalidOperationException("Extraktion:KleinesModell ist nicht gesetzt.");
            var antwort = await extraktion.AuslesenAsync(
                await originale.LesenAsync(vorgang.Hash, ct), vorgang.Dateiname, vorgang.Inhaltstyp, modell, ct);
            vorgang.Ausgelesen(antwort);
            await db.SaveChangesAsync(ct);
        }
        // Auch bei einer Wiederholung nach Absturz vor dem Einplanen; Buchen ist idempotent.
        if (vorgang.Zustand == Zustand.Ausgelesen)
            jobs.Enqueue<Schritte>(s => s.BuchenAsync(id, CancellationToken.None));
    }

    public async Task BuchenAsync(Guid id, CancellationToken ct)
    {
        var vorgang = await db.Vorgaenge.SingleAsync(v => v.Id == id, ct);
        if (vorgang.Zustand is not (Zustand.Ausgelesen or Zustand.Freigegeben)) return;

        var ergebnis = await zielsystem.BuchenAsync(vorgang.Id.ToString(), vorgang.Rechnung(), ct);
        if (ergebnis.Buchungsnummer is { } nummer)
            vorgang.Gebucht(nummer);
        else
            vorgang.ZurPruefung("Im Zielsystem ist diese Eingangsrechnung (Lieferant und Rechnungsnummer) bereits gebucht.");
        await db.SaveChangesAsync(ct);
    }
}

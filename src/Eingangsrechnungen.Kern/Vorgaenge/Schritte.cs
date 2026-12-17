using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.Extraktion;
using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Zielsystem;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.Kern.Vorgaenge;

/// <summary>Die Hintergrundschritte eines Vorgangs. Hangfire führt Jobs mindestens einmal aus, daher prüft jeder Schritt den Zustand.</summary>
public sealed class Schritte(
    KernDb db, Originale originale, Extraktionsdienst extraktion, IZielsystem zielsystem,
    AuslesebedingtePruefung auslesebedingt, FachlichePruefung fachlich,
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

        // Freigegebene hat ein Sachbearbeiter schon geprüft; nur frisch ausgelesene laufen durch die Regeln.
        // shortcut: Auslesebedingte Verstöße werden sofort Prüffall; Ticket 11 eskaliert sie erst an das große Modell.
        // shortcut: Eine freigegebene Mahnung oder Sonstiges lehnt das Zielsystem ab (400, Job schlägt fehl); Ticket 12 verbietet ihre Freigabe.
        if (vorgang.Zustand == Zustand.Ausgelesen && await PruefenAsync(vorgang.Rechnung(), ct) is { Count: > 0 } verstoesse)
        {
            vorgang.ZurPruefung(verstoesse);
            await db.SaveChangesAsync(ct);
            return;
        }

        var ergebnis = await zielsystem.BuchenAsync(vorgang.Id.ToString(), vorgang.Rechnung(), ct);
        if (ergebnis.Buchungsnummer is { } nummer)
            vorgang.Gebucht(nummer);
        else
            vorgang.ZurPruefung([Regeln.Dublette.Verletzt(
                "Im Zielsystem ist diese Eingangsrechnung (Lieferant und Rechnungsnummer) bereits gebucht.")]);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Rechnung und Gutschrift laufen durch alle Regeln; Mahnung und Sonstiges werden nie gebucht.</summary>
    private async Task<List<Verstoss>> PruefenAsync(JsonObject rechnung, CancellationToken ct) =>
        (string?)rechnung["dokumenttyp"] switch
        {
            "Mahnung" => [await fachlich.MahnungPruefenAsync(rechnung, ct)],
            "Sonstiges" => [Regeln.KeinRechnungsdokument.Verletzt("Sonstiges: kein Rechnungsdokument (z. B. Lieferschein oder Werbung). Aussortieren.")],
            _ => [.. auslesebedingt.Pruefen(rechnung), .. await fachlich.PruefenAsync(rechnung, ct)],
        };
}

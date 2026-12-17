using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.Extraktion;
using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Zielsystem;
using Hangfire;
using Hangfire.Server;
using Microsoft.EntityFrameworkCore;

namespace Eingangsrechnungen.Kern.Vorgaenge;

/// <summary>Die Hintergrundschritte eines Vorgangs. Hangfire führt Jobs mindestens einmal aus, daher prüft jeder Schritt den Zustand.</summary>
/// <remarks>Hangfire wiederholt einen gescheiterten Schritt; scheitert auch der letzte Versuch, wird der Vorgang Fehlgeschlagen.
/// „Requeue“ im Hangfire-Dashboard nimmt ihn im Zustand vor dem Fehler wieder auf.</remarks>
public sealed class Schritte(
    KernDb db, Originale originale, Extraktionsdienst extraktion, IZielsystem zielsystem,
    AuslesebedingtePruefung auslesebedingt, FachlichePruefung fachlich,
    IBackgroundJobClient jobs, IConfiguration config)
{
    public const string ExtraktionsQueue = "extraktion";

    /// <summary>Wie oft Hangfire einen gescheiterten Schritt wiederholt (Einstellung Hangfire:Wiederholungen).</summary>
    public static int Wiederholungen(IConfiguration config) => config.GetValue("Hangfire:Wiederholungen", 10);

    [Queue(ExtraktionsQueue)]
    public Task AuslesenAsync(Guid id, PerformContext? kontext, CancellationToken ct) =>
        AbgesichertAsync(id, kontext, nameof(AuslesenAsync), async vorgang =>
        {
            if (vorgang.Zustand == Zustand.Eingegangen)
            {
                var modell = config["Extraktion:KleinesModell"]
                    ?? throw new InvalidOperationException("Extraktion:KleinesModell ist nicht gesetzt.");
                var pipeline = config["Extraktion:Pipeline"];
                if (pipeline is not ("auto" or "ocr" or "vision"))
                    throw new InvalidOperationException($"Extraktion:Pipeline muss auto, ocr oder vision sein, nicht „{pipeline}“.");
                var antwort = await extraktion.AuslesenAsync(await originale.LesenAsync(vorgang.Hash, ct),
                    vorgang.Dateiname, vorgang.Inhaltstyp, pipeline, modell, ct);
                vorgang.Ausgelesen(antwort);
                await db.SaveChangesAsync(ct);
            }
            // Auch bei einer Wiederholung nach Absturz vor dem Einplanen; Buchen ist idempotent.
            if (vorgang.Zustand == Zustand.Ausgelesen)
                jobs.Enqueue<Schritte>(s => s.BuchenAsync(id, null, CancellationToken.None));
        }, ct);

    public Task BuchenAsync(Guid id, PerformContext? kontext, CancellationToken ct) =>
        AbgesichertAsync(id, kontext, nameof(BuchenAsync), async vorgang =>
        {
            if (vorgang.Zustand is not (Zustand.Ausgelesen or Zustand.Freigegeben)) return;

            // Freigegebene hat ein Sachbearbeiter schon geprüft; nur frisch ausgelesene laufen durch die Regeln.
            // shortcut: Auslesebedingte Verstöße werden sofort Prüffall; Ticket 11 eskaliert sie erst an das große Modell.
            // shortcut: Eine freigegebene Mahnung oder Sonstiges lehnt das Zielsystem ab (400, Job schlägt fehl); Ticket 12 verbietet ihre Freigabe.
            if (vorgang.Zustand == Zustand.Ausgelesen && await PruefenAsync(vorgang, ct) is { Count: > 0 } verstoesse)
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
        }, ct);

    /// <summary>Rechnung und Gutschrift laufen durch alle Regeln; Mahnung und Sonstiges werden nie gebucht.</summary>
    private async Task<List<Verstoss>> PruefenAsync(Vorgang vorgang, CancellationToken ct)
    {
        var rechnung = vorgang.Rechnung();
        return (string?)rechnung["dokumenttyp"] switch
        {
            "Mahnung" => [await fachlich.MahnungPruefenAsync(rechnung, ct)],
            "Sonstiges" => [Regeln.KeinRechnungsdokument.Verletzt("Sonstiges: kein Rechnungsdokument (z. B. Lieferschein oder Werbung). Aussortieren.")],
            _ => [.. auslesebedingt.Pruefen(rechnung), .. await fachlich.PruefenAsync(rechnung, vorgang.Id.ToString(), ct)],
        };
    }

    /// <summary>Lädt den Vorgang, nimmt ihn nach einem Neustart wieder auf und setzt ihn Fehlgeschlagen, wenn der letzte Versuch scheitert.</summary>
    private async Task AbgesichertAsync(Guid id, PerformContext? kontext, string schritt, Func<Vorgang, Task> ausfuehren, CancellationToken ct)
    {
        var vorgang = await db.Vorgaenge.SingleAsync(v => v.Id == id, ct);
        if (vorgang.Zustand == Zustand.Fehlgeschlagen)
        {
            vorgang.Wiederaufnehmen();
            await db.SaveChangesAsync(ct);
        }
        try
        {
            await ausfuehren(vorgang);
        }
        catch (Exception fehler) when (!ct.IsCancellationRequested && LetzterVersuch(kontext))
        {
            db.ChangeTracker.Clear();
            var gespeichert = await db.Vorgaenge.SingleAsync(v => v.Id == id, ct);
            if (gespeichert.KannFehlschlagen)
            {
                gespeichert.Fehlgeschlagen(schritt, fehler.Message);
                await db.SaveChangesAsync(ct);
            }
            throw;  // Hangfire führt den Job als fehlgeschlagen, damit er im Dashboard neu angestoßen werden kann
        }
    }

    // shortcut: RetryCount bleibt nach einem Requeue stehen, ein erneuter Fehler setzt sofort Fehlgeschlagen; ausbauen, wenn ein Neustart wieder alle Wiederholungen bekommen soll.
    private bool LetzterVersuch(PerformContext? kontext) =>
        kontext is null || kontext.GetJobParameter<int>("RetryCount") >= Wiederholungen(config);
}

using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.ERechnung;
using Eingangsrechnungen.Kern.Evaluation;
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
    Regelpruefung regeln, Einstellungsquelle einstellungsquelle,
    IBackgroundJobClient jobs, IConfiguration config)
{
    public const string ExtraktionsQueue = "extraktion";

    /// <summary>Wie oft Hangfire einen gescheiterten Schritt wiederholt (Einstellung Hangfire:Wiederholungen).</summary>
    public static int Wiederholungen(IConfiguration config) => config.GetValue("Hangfire:Wiederholungen", 10);

    /// <summary>Liest aus, prüft und leitet: ohne Verstoß Dunkelverarbeitung, sonst Prüffall.</summary>
    [Queue(ExtraktionsQueue)]
    public Task AuslesenAsync(Guid id, PerformContext? kontext, CancellationToken ct) =>
        AbgesichertAsync(id, kontext, nameof(AuslesenAsync), async vorgang =>
        {
            var einstellungen = await einstellungsquelle.FuerAsync(vorgang, ct);
            if (vorgang.Zustand == Zustand.Eingegangen)
            {
                // E-Rechnungen liest der Kern selbst aus dem XML, ohne Python-Dienst und Modell.
                vorgang.Ausgelesen((einstellungen.FastPath ? ERechnungen.FastPath(await originale.LesenAsync(vorgang.Hash, ct)) : null)
                    ?? await ExtrahierenAsync(vorgang, einstellungen, ct));
                await db.SaveChangesAsync(ct);
            }
            // Gespeicherte Ergebnisse überspringen das Auslesen: Eine Wiederholung leitet nur neu.
            if (vorgang.Zustand != Zustand.Ausgelesen) return;
            List<Verstoss> verstoesse =
            [
                .. await regeln.PruefenAsync(vorgang.Rechnung(), einstellungen.Kontext(vorgang), ct),
                .. vorgang.XmlFehler() is [_, ..] xmlFehler
                    ? [Regeln.ERechnungUngueltig.Verletzt($"Die E-Rechnung hat Formatfehler und gilt so nicht als E-Rechnung: {string.Join(" ", xmlFehler)}")]
                    : Array.Empty<Verstoss>(),
            ];
            vorgang.Geprueft(new JsonObject
            {
                ["modell"] = vorgang.Modell(),
                ["verstoesse"] = new JsonArray([.. verstoesse.Select(v => JsonValue.Create(v.Kennung))]),
                ["entscheidung"] = verstoesse.Count > 0 ? "Prüffall" : vorgang.Pipeline == Vorgang.FastPath ? "Dunkelverarbeitung" : "Bildabgleich",
            });
            // Bildabgleich nur ohne Verstoß und nicht für E-Rechnungen aus dem XML (ADR 0003).
            if (verstoesse.Count == 0 && vorgang.Pipeline != Vorgang.FastPath)
                verstoesse = await AbgleichenAsync(vorgang, einstellungen, ct);
            var dunkel = verstoesse.Count == 0;
            if (!dunkel) vorgang.ZurPruefung(verstoesse);
            await db.SaveChangesAsync(ct);
            // Dunkelverarbeitung; auch nach einem Absturz vor dem Einplanen, Buchen ist idempotent.
            if (dunkel) jobs.Enqueue<Schritte>(s => s.BuchenAsync(id, null, CancellationToken.None));
        }, ct);

    /// <summary>Bucht nach bestandenem Routing (Dunkelverarbeitung) oder nach der Freigabe durch einen Sachbearbeiter.</summary>
    public Task BuchenAsync(Guid id, PerformContext? kontext, CancellationToken ct) =>
        AbgesichertAsync(id, kontext, nameof(BuchenAsync), async vorgang =>
        {
            if (vorgang.Zustand is not (Zustand.Ausgelesen or Zustand.Freigegeben)) return;

            var ergebnis = await zielsystem.BuchenAsync(vorgang.Id.ToString(), vorgang.LaufId?.ToString(), vorgang.Rechnung(), ct);
            if (ergebnis.Buchungsnummer is { } nummer)
                vorgang.Gebucht(nummer);
            else
                vorgang.ZurPruefung([Regeln.Dublette.Verletzt(
                    "Im Zielsystem ist diese Eingangsrechnung (Lieferant und Rechnungsnummer) bereits gebucht.")]);
            await db.SaveChangesAsync(ct);
        }, ct);

    /// <summary>Das Prüfmodell schreibt das Dokument ab; je kritischem Feld, das nicht darin steht, ein Verstoß.</summary>
    /// <remarks>shortcut: Abschreiben im selben Job wie das Auslesen, Ollama tauscht dafür je Dokument das Modell (Sekunden);
    /// erst in Stapeln abgleichen, wenn der Durchsatz zählt.</remarks>
    private async Task<List<Verstoss>> AbgleichenAsync(Vorgang vorgang, Einstellungen einstellungen, CancellationToken ct)
    {
        var original = await originale.LesenAsync(vorgang.Hash, ct);
        var antwort = JsonNode.Parse(await extraktion.AbschreibenAsync(original, vorgang.Dateiname, vorgang.Inhaltstyp, einstellungen.Pruefmodell, ct))!.AsObject();
        List<Streifen> streifen = [.. antwort["streifen"]!.AsArray().Select(s => new Streifen((int)s!["seite"]!, (double)s["oben"]!, (double)s["unten"]!, (string?)s["text"] ?? ""))];
        var felder = Bildabgleich.Abgleichen(vorgang.Rechnung(), streifen, vorgang.AusXml());
        var abgleich = new JsonObject
        {
            ["felder"] = new JsonArray([.. felder.Select(f => new JsonObject
            {
                ["feld"] = f.Feld, ["wert"] = f.Wert, ["bestaetigt"] = f.Bestaetigt, ["zeile"] = f.Zeile,
                ["fundstelle"] = f.Fundstelle is { } s ? new JsonObject { ["seite"] = s.Seite, ["oben"] = s.Oben, ["unten"] = s.Unten } : null,
            })]),
        };
        // Modell, Digest, Versionen und Messwerte wie geliefert; die Streifen als Beleg für die Prüfoberfläche.
        foreach (var (schluessel, wert) in antwort.ToList()) abgleich[schluessel] = wert?.DeepClone();
        vorgang.Abgeglichen(abgleich);
        return [.. felder.Where(f => !f.Bestaetigt).Select(f => Regeln.NichtImBildBestaetigt.Verletzt(
            $"Im Bild nicht bestätigt: „{f.Wert}“ steht nicht im Text, den das Prüfmodell vom Dokument abgeschrieben hat.", [f.Feld]))];
    }

    private async Task<string> ExtrahierenAsync(Vorgang vorgang, Einstellungen einstellungen, CancellationToken ct)
    {
        var original = await originale.LesenAsync(vorgang.Hash, ct);
        var antwort = await extraktion.AuslesenAsync(original, vorgang.Dateiname, vorgang.Inhaltstyp, einstellungen.Modell, ct);
        // ZUGFeRD MINIMUM und BASIC WL: Die Kopfdaten gelten aus dem XML.
        // shortcut: liest das Original ein zweites Mal (nach FastPath), merkbar erst bei großen PDFs in Menge; dann das Lesen-Ergebnis am Vorgang merken.
        return einstellungen.FastPath && ERechnungen.Lesen(original) is { Teilprofil: true } teilprofil
            ? ERechnungen.MitKopfdaten(antwort, teilprofil) : antwort;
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

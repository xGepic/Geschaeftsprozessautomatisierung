using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.ERechnung;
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
    Regelpruefung regeln,
    IBackgroundJobClient jobs, IConfiguration config)
{
    public const string ExtraktionsQueue = "extraktion";

    /// <summary>Wie oft Hangfire einen gescheiterten Schritt wiederholt (Einstellung Hangfire:Wiederholungen).</summary>
    public static int Wiederholungen(IConfiguration config) => config.GetValue("Hangfire:Wiederholungen", 10);

    /// <summary>Liest mit dem kleinen Modell aus, prüft und leitet: Dunkelverarbeitung, Eskalation oder Prüffall.</summary>
    /// <remarks>Die Eskalation läuft im selben Job, damit auch das große Modell nur über die Extraktions-Queue (eine GPU) läuft.</remarks>
    [Queue(ExtraktionsQueue)]
    public Task AuslesenAsync(Guid id, PerformContext? kontext, CancellationToken ct) =>
        AbgesichertAsync(id, kontext, nameof(AuslesenAsync), async vorgang =>
        {
            if (vorgang.Zustand == Zustand.Eingegangen)
            {
                // E-Rechnungen liest der Kern selbst aus dem XML, ohne Python-Dienst und Modell.
                vorgang.Ausgelesen(ERechnungen.FastPath(await originale.LesenAsync(vorgang.Hash, ct))
                    ?? await ExtrahierenAsync(vorgang, Einstellung("Extraktion:KleinesModell"), ct));
                await db.SaveChangesAsync(ct);
            }
            // Gespeicherte Ergebnisse überspringen das Auslesen: Eine Wiederholung leitet nur neu.
            while (vorgang.Zustand == Zustand.Ausgelesen)
            {
                List<Verstoss> verstoesse =
                [
                    .. await regeln.PruefenAsync(vorgang.Rechnung(), vorgang.Id.ToString(), vorgang.IstFastPath, ct),
                    .. vorgang.XmlFehler() is [_, ..] xmlFehler
                        ? [Regeln.ERechnungUngueltig.Verletzt($"Die E-Rechnung hat Formatfehler und gilt so nicht als E-Rechnung: {string.Join(" ", xmlFehler)}")]
                        : Array.Empty<Verstoss>(),
                ];
                var modell = vorgang.Modell();  // das der geltenden Antwort, auch wenn sich die Konfiguration seither geändert hat
                // Fast-Path: Confidence 1 ohne Schwellwert; mit null ist kein Feld unsicher (Vergleich mit null ist falsch).
                double? schwellwert = modell is null ? null : Confidence.Schwellwert(config, modell);
                var kritisch = RelevanteFelder(vorgang, Confidence.Kritisch(vorgang.Wahrscheinlichkeiten(), verstoesse)).ToDictionary();
                var unsicher = kritisch.Where(f => f.Value <= schwellwert).ToDictionary();  // Dunkelverarbeitung nur darüber
                // Ein größeres Modell macht keinen unbekannten Lieferanten bekannt: Fachliche Verstöße werden sofort Prüffall.
                // Die Mahnung ist immer Prüffall, ihr Hinweis braucht aber eine sicher gelesene Rechnungsnummer.
                var fachlich = verstoesse.Any(v => v.Art == Regel.Fachlich && v.Kennung != Regeln.Mahnung.Kennung);
                var entscheidung =
                    verstoesse.Count == 0 && unsicher.Count == 0 ? "Dunkelverarbeitung"
                    : vorgang.Eskalation is null && !vorgang.IstFastPath && !fachlich && (unsicher.Count > 0 || verstoesse.Any(v => v.Art == Regel.Auslesebedingt)) ? "Eskalation"
                    : "Prüffall";
                vorgang.Geprueft(new JsonObject
                {
                    ["modell"] = modell,
                    ["schwellwert"] = schwellwert,
                    ["confidence"] = kritisch.Count == 0 ? null : kritisch.Values.Min(),
                    ["unsicher"] = new JsonObject(unsicher.Select(f => KeyValuePair.Create(f.Key, (JsonNode?)f.Value))),
                    ["verstoesse"] = new JsonArray([.. verstoesse.Select(v => JsonValue.Create(v.Kennung))]),
                    ["entscheidung"] = entscheidung,
                });

                if (entscheidung == "Eskalation")
                    vorgang.Eskaliert(await ExtrahierenAsync(vorgang, Einstellung("Extraktion:GrossesModell"), ct));
                else if (entscheidung == "Prüffall")
                {
                    // Felder, die schon ein Verstoß nennt, markiert der Sachbearbeiter dort; „unsicher“ nennt nur die übrigen.
                    var nurUnsicher = unsicher.Where(f => !verstoesse.Any(v => v.Felder.Contains(f.Key))).ToDictionary();
                    vorgang.ZurPruefung(nurUnsicher.Count == 0 ? verstoesse : [.. verstoesse, UnsicherVerletzt(nurUnsicher, schwellwert!.Value)]);
                }
                await db.SaveChangesAsync(ct);
                // Dunkelverarbeitung; auch nach einem Absturz vor dem Einplanen, Buchen ist idempotent.
                if (entscheidung == "Dunkelverarbeitung")
                {
                    jobs.Enqueue<Schritte>(s => s.BuchenAsync(id, null, CancellationToken.None));
                    return;
                }
            }
        }, ct);

    /// <summary>Bucht nach bestandenem Routing (Dunkelverarbeitung) oder nach der Freigabe durch einen Sachbearbeiter.</summary>
    public Task BuchenAsync(Guid id, PerformContext? kontext, CancellationToken ct) =>
        AbgesichertAsync(id, kontext, nameof(BuchenAsync), async vorgang =>
        {
            if (vorgang.Zustand is not (Zustand.Ausgelesen or Zustand.Freigegeben)) return;

            var ergebnis = await zielsystem.BuchenAsync(vorgang.Id.ToString(), vorgang.Rechnung(), ct);
            if (ergebnis.Buchungsnummer is { } nummer)
                vorgang.Gebucht(nummer);
            else
                vorgang.ZurPruefung([Regeln.Dublette.Verletzt(
                    "Im Zielsystem ist diese Eingangsrechnung (Lieferant und Rechnungsnummer) bereits gebucht.")]);
            await db.SaveChangesAsync(ct);
        }, ct);

    private async Task<string> ExtrahierenAsync(Vorgang vorgang, string modell, CancellationToken ct)
    {
        var pipeline = config["Extraktion:Pipeline"];
        if (pipeline is not ("auto" or "ocr" or "vision"))
            throw new InvalidOperationException($"Extraktion:Pipeline muss auto, ocr oder vision sein, nicht „{pipeline}“.");
        var original = await originale.LesenAsync(vorgang.Hash, ct);
        var antwort = await extraktion.AuslesenAsync(original, vorgang.Dateiname, vorgang.Inhaltstyp, pipeline, modell, ct);
        // ZUGFeRD MINIMUM und BASIC WL: Die Kopfdaten gelten aus dem XML, auch nach einer Eskalation.
        // shortcut: liest das Original ein zweites Mal (nach FastPath), merkbar erst bei großen PDFs in Menge; dann das Lesen-Ergebnis am Vorgang merken.
        return ERechnungen.Lesen(original) is { Teilprofil: true } teilprofil ? ERechnungen.MitKopfdaten(antwort, teilprofil) : antwort;
    }

    private string Einstellung(string schluessel) =>
        config[schluessel] ?? throw new InvalidOperationException($"{schluessel} ist nicht gesetzt.");

    /// <summary>Bei der Mahnung zählen nur die Felder ihres Hinweises; Sonstiges wird nie gebucht, Unsicherheit ändert nichts.</summary>
    private static IEnumerable<KeyValuePair<string, double>> RelevanteFelder(Vorgang vorgang, Dictionary<string, double> kritisch) =>
        (string?)vorgang.Rechnung()["dokumenttyp"] switch
        {
            "Mahnung" => kritisch.Where(f => Regeln.Mahnung.Felder.Contains(f.Key)),
            "Sonstiges" => [],
            _ => kritisch,
        };

    private static Verstoss UnsicherVerletzt(Dictionary<string, double> unsicher, double schwellwert) =>
        Regeln.Unsicher.Verletzt(
            string.Format(Deutsch, "Unsicher ausgelesen (Schwellwert {0:0.00}): {1}.", schwellwert,
                string.Join(", ", unsicher.Select(f => string.Format(Deutsch, "{0} {1:0.00}", f.Key, f.Value)))),
            unsicher.Keys);

    private static readonly System.Globalization.CultureInfo Deutsch = System.Globalization.CultureInfo.GetCultureInfo("de-DE");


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

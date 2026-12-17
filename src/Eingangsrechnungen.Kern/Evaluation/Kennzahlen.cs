using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Vorgaenge;

namespace Eingangsrechnungen.Kern.Evaluation;

/// <summary>Precision und Recall eines Felds über alle Dokumente eines Laufs.</summary>
public sealed record Feldwert(int Richtig, int Ausgelesen, int Vorhanden)
{
    /// <summary>Richtig ausgelesen geteilt durch alle ausgelesenen; null, wenn nichts ausgelesen wurde.</summary>
    public double? Precision => Ausgelesen == 0 ? null : (double)Richtig / Ausgelesen;
    /// <summary>Richtig ausgelesen geteilt durch die laut Ground Truth vorhandenen; null, wenn keins vorhanden ist.</summary>
    public double? Recall => Vorhanden == 0 ? null : (double)Richtig / Vorhanden;
}

/// <summary>Das Ergebnis eines Dokuments im Lauf, verglichen mit seiner Ground Truth.</summary>
public sealed record Dokumentergebnis(
    string Dokument, Guid VorgangId, string? Form, string? Lieferant, DateTimeOffset EingegangenAm,
    string? Pipeline, string? Modell, double? Confidence, string[] Regelverstoesse,
    string? ErwartetesErgebnis, string? Ergebnis, bool? ErgebnisRichtig,
    string[] ErwarteteVerstoesse, string[] Verstoesse, bool? VerstoesseRichtig,
    bool Eskaliert, string[] Beispiele, string[] FalscheFelder, int VerglicheneFelder, Feldbilanz Felder, DateTimeOffset? AusgelesenAm,
    double LaufzeitS, double GpuSekunden, double LadezeitS, int Eingabetokens, int Ausgabetokens, double? DurchlaufzeitS)
{
    public bool Dunkel => Ergebnis == Kennzahlen.Dunkelverarbeitung;
}

/// <param name="Verteilung">Dunkelverarbeitung ohne Eskalation, nach Eskalation, Prüffall, Fehlgeschlagen, noch offen.</param>
/// <param name="Felder">Kopfdaten: JSON-Pointer (Steuerzeilen mit *) → Precision und Recall.</param>
/// <param name="Positionen">Positionen, nach Reihenfolge zugeordnet und getrennt ausgewiesen.</param>
/// <param name="ErgebnisRichtig">Anteil der Dokumente mit erwartetem Ergebnis, bei denen es eintrat; null ohne Erwartung.</param>
public sealed partial record Kennzahlen(
    int Dokumente, bool Abgeschlossen, Dictionary<string, int> Verteilung,
    double? Automatisierungsquote, double? Eskalationsquote, double? FastPathAnteil,
    SortedDictionary<string, Feldwert> Felder, SortedDictionary<string, Feldwert> Positionen,
    Fehlerquote Fehlerquote, double? ErgebnisRichtig, double? VerstoesseRichtig,
    Messung Messung, Dictionary<string, string?> Modelle, Dictionary<string, string> Versionen, Lerneffekt Lerneffekt)
{
    public const string Dunkelverarbeitung = "Dunkelverarbeitung", Prueffall = "Prüffall", Fehlgeschlagen = "Fehlgeschlagen";

    /// <summary>Kennungen des Kerns, die nicht in der Ground Truth stehen; beim Vergleich der Verstöße außen vor.</summary>
    public static readonly string[] NurImKern =
        [Regeln.Mahnung.Kennung, Regeln.KeinRechnungsdokument.Kennung, Regeln.Unsicher.Kennung, Regeln.ERechnungUngueltig.Kennung];

    private static readonly string[] Messereignisse = [nameof(Zustand.Ausgelesen), Vorgang.EskaliertEreignis, Vorgang.ErstesAuslesenEreignis];

    public static (Kennzahlen Kennzahlen, List<Dokumentergebnis> Dokumente) Berechnen(IEnumerable<(Laufdokument Dokument, Vorgang Vorgang)> lauf)
    {
        var felder = new Dictionary<string, (int Richtig, int Ausgelesen, int Vorhanden)>();
        var falschJeFeld = new Dictionary<string, (int Falsch, int Verglichen)>();
        var ergebnisse = new List<Dokumentergebnis>();
        var modelle = new Dictionary<string, string?>();
        var versionen = new Dictionary<string, string>();
        var laufListe = lauf.ToList();
        // Lerneffekt: erste Korrektur je Lieferant in diesem Lauf.
        var ersteKorrektur = laufListe.Where(l => l.Vorgang.KorrigiertAm is not null && l.Vorgang.KorrekturLieferant is not null)
            .GroupBy(l => l.Vorgang.KorrekturLieferant!).ToDictionary(g => g.Key, g => g.Min(l => l.Vorgang.KorrigiertAm!.Value));
        var lerneffekt = new Dictionary<string, (string Name, DateTimeOffset Erste, Feldbilanz Vorher, Feldbilanz Nachher)>();
        foreach (var (dokument, vorgang) in laufListe)
        {
            var wahrheit = JsonNode.Parse(dokument.GroundTruth)!.AsObject();
            var ereignisse = vorgang.Ereignisse.OrderBy(e => e.Id).Select(e => (e.Art, e.Zeitpunkt, Daten: JsonNode.Parse(e.Daten)!.AsObject())).ToList();
            var ergebnis = Ergebnis(vorgang, ereignisse.Select(e => e.Art));
            var ausgelesen = vorgang.Extraktion is null ? null : vorgang.AusgeleseneRechnung();

            // Felder: Ground Truth gegen das maschinelle Ergebnis, nach Vereinheitlichung.
            var soll = Einheitlich(wahrheit["rechnung"]);
            var ist = Einheitlich(ausgelesen);
            var falsch = new List<string>();
            var bilanz = Feldbilanz.Leer;
            foreach (var zeiger in soll.Keys.Union(ist.Keys))
            {
                var (s, i) = (soll.GetValueOrDefault(zeiger), ist.GetValueOrDefault(zeiger));
                if (s is null && i is null) continue;
                var feld = Allgemein(zeiger);
                var (richtig, gelesen, vorhanden) = felder.GetValueOrDefault(feld);
                felder[feld] = (richtig + (s is not null && s == i ? 1 : 0), gelesen + (i is not null ? 1 : 0), vorhanden + (s is not null ? 1 : 0));
                bilanz = bilanz.Plus(new(1, s is not null && s == i ? 1 : 0, i is not null ? 1 : 0, s is not null ? 1 : 0));
                if (s != i) falsch.Add(zeiger);
            }
            if (ergebnis == Dunkelverarbeitung)  // Fehlerquote nachher: was ohne Menschen gebucht wurde
                foreach (var zeiger in soll.Keys.Union(ist.Keys).Where(z => soll.GetValueOrDefault(z) is not null || ist.GetValueOrDefault(z) is not null))
                {
                    var (f, v) = falschJeFeld.GetValueOrDefault(Allgemein(zeiger));
                    falschJeFeld[Allgemein(zeiger)] = (f + (falsch.Contains(zeiger) ? 1 : 0), v + 1);
                }

            var erwartet = wahrheit["erwartet"];
            var erwartetesErgebnis = (string?)erwartet?["ergebnis"];
            string[] erwarteteVerstoesse = [.. (erwartet?["verstoesse"]?.AsArray() ?? []).Select(v => (string)v!).Order()];
            string[] verstoesse = [.. (ereignisse.FirstOrDefault(e => e.Art == nameof(Zustand.Prüffall)).Daten?["gruende"]?.AsArray() ?? [])
                .Select(g => (string)g!["kennung"]!).Where(k => !NurImKern.Contains(k)).Distinct().Order()];

            var messung = ereignisse.Where(e => Messereignisse.Contains(e.Art)).Select(e => e.Daten).ToList();
            foreach (var m in messung.Where(m => m["modell"] is not null))
                modelle[(string)m["modell"]!] = (string?)m["modell_digest"];
            foreach (var (paket, version) in messung.SelectMany(m => m["versionen"]?.AsObject() ?? []))
                versionen[paket] = (string)version!;
            var gebucht = ereignisse.FirstOrDefault(e => e.Art == nameof(Zustand.Gebucht));
            var geprueft = ereignisse.LastOrDefault(e => e.Art == Vorgang.GeprueftEreignis).Daten;
            var ausgelesenAm = ereignisse.FirstOrDefault(e => e.Art == nameof(Zustand.Ausgelesen)).Daten is null
                ? (DateTimeOffset?)null : ereignisse.First(e => e.Art == nameof(Zustand.Ausgelesen)).Zeitpunkt;
            bilanz = bilanz with { Dokumente = 1 };
            if (wahrheit["rechnung"] is JsonObject r && Vorgang.Lieferantenschluessel(r) is { } schluessel
                && ersteKorrektur.TryGetValue(schluessel, out var erste) && ausgelesenAm is { } am)
            {
                var bisher = lerneffekt.TryGetValue(schluessel, out var gefunden)
                    ? gefunden : (Name: (string)r["kopfdaten"]!["lieferant"]!["name"]!, Erste: erste, Vorher: Feldbilanz.Leer, Nachher: Feldbilanz.Leer);
                lerneffekt[schluessel] = am < erste ? bisher with { Vorher = bisher.Vorher.Plus(bilanz) } : bisher with { Nachher = bisher.Nachher.Plus(bilanz) };
            }

            ergebnisse.Add(new(
                dokument.DokumentId, vorgang.Id, (string?)wahrheit["form"], (string?)wahrheit["rechnung"]?["kopfdaten"]?["lieferant"]?["name"],
                vorgang.EingegangenAm, vorgang.Pipeline, (string?)geprueft?["modell"], (double?)geprueft?["confidence"],
                [.. (geprueft?["verstoesse"]?.AsArray() ?? []).Select(v => (string)v!)],
                erwartetesErgebnis, ergebnis, erwartetesErgebnis is null || ergebnis is null ? null : erwartetesErgebnis == ergebnis,
                erwarteteVerstoesse, verstoesse, erwartet is null || ergebnis is null ? null : erwarteteVerstoesse.SequenceEqual(verstoesse),
                ereignisse.Any(e => e.Art == Vorgang.EskaliertEreignis),
                [.. ereignisse.Where(e => e.Art == nameof(Zustand.Ausgelesen)).SelectMany(e => e.Daten["beispiele"]?.AsArray() ?? []).Select(b => (string)b!)],
                [.. falsch], soll.Keys.Union(ist.Keys).Count(z => soll.GetValueOrDefault(z) is not null || ist.GetValueOrDefault(z) is not null),
                bilanz, ausgelesenAm,
                messung.Sum(m => Zahl(m, "laufzeit_s")), messung.Sum(m => Zahl(m, "gpu_sekunden")), messung.Sum(m => Zahl(m, "ladezeit_s")),
                (int)messung.Sum(m => Zahl(m, "eingabetokens")), (int)messung.Sum(m => Zahl(m, "ausgabetokens")),
                ergebnis == Dunkelverarbeitung && gebucht.Daten is not null ? (gebucht.Zeitpunkt - vorgang.EingegangenAm).TotalSeconds : null));
        }

        var n = ergebnisse.Count;
        double? Anteil(int zaehler, int nenner) => nenner == 0 ? null : (double)zaehler / nenner;
        var dunkel = ergebnisse.Where(e => e.Dunkel).ToList();
        var mitErwartung = ergebnisse.Where(e => e.ErgebnisRichtig is not null).ToList();
        var verteilung = new Dictionary<string, int>
        {
            ["dunkelverarbeitung"] = dunkel.Count(e => !e.Eskaliert),
            ["nachEskalation"] = dunkel.Count(e => e.Eskaliert),
            ["prueffall"] = ergebnisse.Count(e => e.Ergebnis == Prueffall),
            ["fehlgeschlagen"] = ergebnisse.Count(e => e.Ergebnis == Fehlgeschlagen),
            ["offen"] = ergebnisse.Count(e => e.Ergebnis is null),
        };
        var proFeld = new SortedDictionary<string, double>(falschJeFeld.ToDictionary(f => f.Key, f => (double)f.Value.Falsch / f.Value.Verglichen), StringComparer.Ordinal);
        var kennzahlen = new Kennzahlen(
            n, verteilung["offen"] == 0, verteilung,
            Anteil(dunkel.Count, n), Anteil(ergebnisse.Count(e => e.Eskaliert), n), Anteil(ergebnisse.Count(e => e.Pipeline == Vorgang.FastPath), n),
            Feldwerte(felder, positionen: false), Feldwerte(felder, positionen: true),
            new Fehlerquote(dunkel.Count, Anteil(dunkel.Count(e => e.FalscheFelder.Length > 0), dunkel.Count),
                Anteil(dunkel.Sum(e => e.FalscheFelder.Length), dunkel.Sum(e => e.VerglicheneFelder)), proFeld),
            Anteil(mitErwartung.Count(e => e.ErgebnisRichtig == true), mitErwartung.Count),
            Anteil(ergebnisse.Count(e => e.VerstoesseRichtig == true), ergebnisse.Count(e => e.VerstoesseRichtig is not null)),
            new Messung(
                ergebnisse.Sum(e => e.LaufzeitS), ergebnisse.Sum(e => e.GpuSekunden), ergebnisse.Sum(e => e.LadezeitS),
                ergebnisse.Sum(e => e.Eingabetokens), ergebnisse.Sum(e => e.Ausgabetokens),
                dunkel.Count == 0 ? null : dunkel.Average(e => e.DurchlaufzeitS ?? 0)),
            modelle, versionen,
            new Lerneffekt(
                [.. lerneffekt.Values.OrderBy(l => l.Erste).Select(l => new LerneffektLieferant(l.Name, l.Erste, l.Vorher, l.Nachher))],
                new(lerneffekt.Values.Aggregate(Feldbilanz.Leer, (a, l) => a.Plus(l.Vorher)), lerneffekt.Values.Aggregate(Feldbilanz.Leer, (a, l) => a.Plus(l.Nachher)))));
        return (kennzahlen, ergebnisse);
    }

    /// <summary>Dunkelverarbeitung, wenn ohne Prüffall gebucht; Prüffall, sobald einer vorlag; null, solange offen.</summary>
    private static string? Ergebnis(Vorgang vorgang, IEnumerable<string> arten) =>
        arten.Contains(nameof(Zustand.Prüffall)) ? Prueffall
        : vorgang.Zustand == Zustand.Gebucht ? Dunkelverarbeitung
        : vorgang.Zustand == Zustand.Fehlgeschlagen ? Fehlgeschlagen
        : null;

    private static SortedDictionary<string, Feldwert> Feldwerte(Dictionary<string, (int, int, int)> felder, bool positionen) =>
        new(felder.Where(f => f.Key.StartsWith("/positionen/", StringComparison.Ordinal) == positionen)
            .ToDictionary(f => f.Key, f => new Feldwert(f.Value.Item1, f.Value.Item2, f.Value.Item3)), StringComparer.Ordinal);

    private static double Zahl(JsonObject daten, string name) => (double?)daten[name] ?? 0;

    /// <summary>JSON-Pointer → vereinheitlichter Wert jedes Blattfelds; null für fehlende Werte.</summary>
    public static Dictionary<string, string?> Einheitlich(JsonNode? rechnung) =>
        rechnung is null ? [] : Rechnungsschema.Blaetter(rechnung).ToDictionary(b => b.Key, b => Wert(b.Value));

    private static readonly string[] Datumsformate = ["yyyy-MM-dd", "dd.MM.yyyy", "d.M.yyyy", "dd.MM.yy", "d.M.yy"];

    /// <summary>Beträge als Dezimalzahl, Datum im ISO-Format, Texte (auch IBAN) ohne Leerraum und Groß-/Kleinschreibung.</summary>
    public static string? Wert(JsonNode? wert)
    {
        if (wert is not JsonValue v) return null;
        if (v.TryGetValue<decimal>(out var zahl)) return zahl.ToString("0.############", CultureInfo.InvariantCulture);
        if (v.TryGetValue<bool>(out var ja)) return ja ? "true" : "false";
        if (!v.TryGetValue<string>(out var text) || string.IsNullOrWhiteSpace(text)) return null;
        return DateOnly.TryParseExact(text.Trim(), Datumsformate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var datum)
            ? datum.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : Formate.Kompakt(text).ToLowerInvariant();
    }

    /// <summary>Feld ohne Listenindex: /positionen/2/menge → /positionen/*/menge.</summary>
    public static string Allgemein(string zeiger) => Index().Replace(zeiger, "/*/");

    [GeneratedRegex(@"/\d+/")]
    private static partial Regex Index();
}

/// <summary>Felder über alle Dokumente zusammen: richtig, ausgelesen, laut Ground Truth vorhanden.</summary>
public sealed record Feldbilanz(int Dokumente, int Richtig, int Ausgelesen, int Vorhanden)
{
    public static readonly Feldbilanz Leer = new(0, 0, 0, 0);
    public double? Precision => Ausgelesen == 0 ? null : (double)Richtig / Ausgelesen;
    public double? Recall => Vorhanden == 0 ? null : (double)Richtig / Vorhanden;
    public Feldbilanz Plus(Feldbilanz b) => new(Dokumente + b.Dokumente, Richtig + b.Richtig, Ausgelesen + b.Ausgelesen, Vorhanden + b.Vorhanden);
}

/// <summary>Je Lieferant mit Korrektur im Lauf: Rechnungen, die vor bzw. nach seiner ersten Korrektur ausgelesen wurden.</summary>
public sealed record Lerneffekt(List<LerneffektLieferant> Lieferanten, VorUndNach Gesamt);

public sealed record LerneffektLieferant(string Lieferant, DateTimeOffset ErsteKorrektur, Feldbilanz Vorher, Feldbilanz Nachher);

public sealed record VorUndNach(Feldbilanz Vorher, Feldbilanz Nachher);

/// <param name="Gebucht">Gebuchte Vorgänge in Dunkelverarbeitung.</param>
/// <param name="Vorgaenge">Anteil der gebuchten Vorgänge mit mindestens einem falschen Feld.</param>
/// <param name="Felder">Anteil falscher Felder unter allen verglichenen Feldern der gebuchten Vorgänge (Vergleich: 1 % beim Abtippen).</param>
public sealed record Fehlerquote(int Gebucht, double? Vorgaenge, double? Felder, SortedDictionary<string, double> ProFeld);

/// <summary>Summen über alle Vorgänge des Laufs; die Ladezeit der Modelle getrennt, in den GPU-Sekunden nicht enthalten.</summary>
public sealed record Messung(double LaufzeitS, double GpuSekunden, double LadezeitS, int Eingabetokens, int Ausgabetokens, double? DurchlaufzeitDunkelS);

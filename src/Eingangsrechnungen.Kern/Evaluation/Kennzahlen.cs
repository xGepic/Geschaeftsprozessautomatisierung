using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Vorgaenge;

namespace Eingangsrechnungen.Kern.Evaluation;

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
    int Dokumente, bool Abgeschlossen, Verteilung Verteilung,
    double? Automatisierungsquote, double? Eskalationsquote, double? FastPathAnteil,
    SortedDictionary<string, Feldbilanz> Felder, SortedDictionary<string, Feldbilanz> Positionen,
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
        var laufListe = lauf.ToList();
        var felder = new Dictionary<string, Feldbilanz>();
        var falschJeFeld = new Dictionary<string, (int Falsch, int Verglichen)>();
        var ergebnisse = new List<Dokumentergebnis>();
        var modelle = new Dictionary<string, string?>();
        var versionen = new Dictionary<string, string>();
        foreach (var (dokument, vorgang) in laufListe)
        {
            var wahrheit = JsonNode.Parse(dokument.GroundTruth)!.AsObject();
            var ereignisse = vorgang.Ereignisse.OrderBy(e => e.Id).Select(e => (e.Art, e.Zeitpunkt, Daten: JsonNode.Parse(e.Daten)!.AsObject())).ToList();
            var ergebnis = Ergebnis(vorgang, ereignisse.Select(e => e.Art));

            var vergleich = Vergleichen(wahrheit["rechnung"], vorgang.Extraktion is null ? null : vorgang.AusgeleseneRechnung());
            foreach (var (zeiger, bilanzDesFelds) in vergleich)
            {
                var feld = Allgemein(zeiger);
                felder[feld] = felder.GetValueOrDefault(feld, Feldbilanz.Leer).Plus(bilanzDesFelds);
                if (ergebnis != Dunkelverarbeitung) continue;  // Fehlerquote nachher: was ohne Menschen gebucht wurde
                var (f, v) = falschJeFeld.GetValueOrDefault(feld);
                falschJeFeld[feld] = (f + (bilanzDesFelds.Richtig == 0 ? 1 : 0), v + 1);
            }

            var erwartet = wahrheit["erwartet"];
            var erwartetesErgebnis = (string?)erwartet?["ergebnis"];
            string[] erwarteteVerstoesse = [.. (erwartet?["verstoesse"]?.AsArray() ?? []).Select(v => (string)v!).Order()];
            // Die Gründe der ersten Vorlage: die Entscheidung der Maschine, nicht die nach einer Korrektur.
            string[] verstoesse = [.. (ereignisse.FirstOrDefault(e => e.Art == nameof(Zustand.Prüffall)).Daten?["gruende"]?.AsArray() ?? [])
                .Select(g => (string)g!["kennung"]!).Where(k => !NurImKern.Contains(k)).Distinct().Order()];

            var messung = ereignisse.Where(e => Messereignisse.Contains(e.Art)).Select(e => e.Daten).ToList();
            foreach (var m in messung.Where(m => m["modell"] is not null))
                modelle[(string)m["modell"]!] = (string?)m["modell_digest"];
            foreach (var (paket, version) in messung.SelectMany(m => m["versionen"]?.AsObject() ?? []))
                versionen[paket] = (string)version!;
            var (_, gebuchtAm, gebucht) = ereignisse.FirstOrDefault(e => e.Art == nameof(Zustand.Gebucht));
            var geprueft = ereignisse.LastOrDefault(e => e.Art == Vorgang.GeprueftEreignis).Daten;
            var (_, ausgelesenAm, ausgelesen) = ereignisse.FirstOrDefault(e => e.Art == nameof(Zustand.Ausgelesen));

            ergebnisse.Add(new(
                dokument.DokumentId, vorgang.Id, (string?)wahrheit["form"], (string?)wahrheit["rechnung"]?["kopfdaten"]?["lieferant"]?["name"],
                vorgang.EingegangenAm, vorgang.Pipeline, (string?)geprueft?["modell"], (double?)geprueft?["confidence"],
                [.. (geprueft?["verstoesse"]?.AsArray() ?? []).Select(v => (string)v!)],
                erwartetesErgebnis, ergebnis, erwartetesErgebnis is null || ergebnis is null ? null : erwartetesErgebnis == ergebnis,
                erwarteteVerstoesse, verstoesse, erwartet is null || ergebnis is null ? null : erwarteteVerstoesse.SequenceEqual(verstoesse),
                ereignisse.Any(e => e.Art == Vorgang.EskaliertEreignis),
                [.. ereignisse.Where(e => e.Art == nameof(Zustand.Ausgelesen)).SelectMany(e => e.Daten["beispiele"]?.AsArray() ?? []).Select(b => (string)b!)],
                [.. vergleich.Where(f => f.Value.Richtig == 0).Select(f => f.Key)], vergleich.Count,
                Feldbilanz.Summe(vergleich.Values) with { Dokumente = 1 }, ausgelesen is null ? null : ausgelesenAm,
                messung.Sum(m => Zahl(m, "laufzeit_s")), messung.Sum(m => Zahl(m, "gpu_sekunden")), messung.Sum(m => Zahl(m, "ladezeit_s")),
                (int)messung.Sum(m => Zahl(m, "eingabetokens")), (int)messung.Sum(m => Zahl(m, "ausgabetokens")),
                ergebnis == Dunkelverarbeitung && gebucht is not null ? (gebuchtAm - vorgang.EingegangenAm).TotalSeconds : null));
        }

        var n = ergebnisse.Count;
        static double? Anteil(int zaehler, int nenner) => nenner == 0 ? null : (double)zaehler / nenner;
        var dunkel = ergebnisse.Where(e => e.Dunkel).ToList();
        var mitErwartung = ergebnisse.Where(e => e.ErgebnisRichtig is not null).ToList();
        var verteilung = new Verteilung(
            dunkel.Count(e => !e.Eskaliert), dunkel.Count(e => e.Eskaliert), ergebnisse.Count(e => e.Ergebnis == Prueffall),
            ergebnisse.Count(e => e.Ergebnis == Fehlgeschlagen), ergebnisse.Count(e => e.Ergebnis is null));
        var proFeld = new SortedDictionary<string, double>(falschJeFeld.ToDictionary(f => f.Key, f => (double)f.Value.Falsch / f.Value.Verglichen), StringComparer.Ordinal);
        var kennzahlen = new Kennzahlen(
            n, verteilung.Offen == 0, verteilung,
            Anteil(dunkel.Count, n), Anteil(ergebnisse.Count(e => e.Eskaliert), n), Anteil(ergebnisse.Count(e => e.Pipeline == Vorgang.FastPath), n),
            Feldbilanzen(felder, positionen: false), Feldbilanzen(felder, positionen: true),
            new Fehlerquote(dunkel.Count, Anteil(dunkel.Count(e => e.FalscheFelder.Length > 0), dunkel.Count),
                Anteil(dunkel.Sum(e => e.FalscheFelder.Length), dunkel.Sum(e => e.VerglicheneFelder)), proFeld),
            Anteil(mitErwartung.Count(e => e.ErgebnisRichtig == true), mitErwartung.Count),
            Anteil(ergebnisse.Count(e => e.VerstoesseRichtig == true), ergebnisse.Count(e => e.VerstoesseRichtig is not null)),
            new Messung(
                ergebnisse.Sum(e => e.LaufzeitS), ergebnisse.Sum(e => e.GpuSekunden), ergebnisse.Sum(e => e.LadezeitS),
                ergebnisse.Sum(e => e.Eingabetokens), ergebnisse.Sum(e => e.Ausgabetokens),
                dunkel.Count == 0 ? null : dunkel.Average(e => e.DurchlaufzeitS ?? 0)),
            modelle, versionen, LerneffektBerechnen(ergebnisse, laufListe.Select(l => l.Vorgang)));
        return (kennzahlen, ergebnisse);
    }

    /// <summary>Je Blattfeld (JSON-Pointer), das in Ground Truth oder Ergebnis einen Wert hat: dessen Bilanz mit Dokumente = 1.</summary>
    private static Dictionary<string, Feldbilanz> Vergleichen(JsonNode? wahr, JsonNode? ausgelesen)
    {
        var (w, a) = (Einheitlich(wahr), Einheitlich(ausgelesen));
        return w.Keys.Union(a.Keys)
            .Select(z => (Zeiger: z, W: w.GetValueOrDefault(z), A: a.GetValueOrDefault(z)))
            .Where(f => f.W is not null || f.A is not null)
            .ToDictionary(f => f.Zeiger, f => new Feldbilanz(1, f.W is not null && f.W == f.A ? 1 : 0, f.A is not null ? 1 : 0, f.W is not null ? 1 : 0));
    }

    /// <summary>Lerneffekt: je Lieferant mit Korrektur im Lauf die Dokumente, die vor bzw. nach seiner ersten Korrektur ausgelesen wurden.</summary>
    private static Lerneffekt LerneffektBerechnen(List<Dokumentergebnis> ergebnisse, IEnumerable<Vorgang> vorgaenge)
    {
        var ersteKorrektur = vorgaenge.Where(v => v.KorrigiertAm is not null && v.KorrekturLieferant is not null)
            .GroupBy(v => v.KorrekturLieferant!).ToDictionary(g => g.Key, g => g.Min(v => v.KorrigiertAm!.Value));
        List<LerneffektLieferant> lieferanten = [.. ergebnisse
            .Where(e => !string.IsNullOrWhiteSpace(e.Lieferant) && e.AusgelesenAm is not null)
            .GroupBy(e => Vorgang.Lieferantenschluessel(e.Lieferant!))
            .Where(g => ersteKorrektur.ContainsKey(g.Key))
            .Select(g => (Gruppe: g, Erste: ersteKorrektur[g.Key]))
            .Select(l => new LerneffektLieferant(l.Gruppe.First().Lieferant!, l.Erste,
                Feldbilanz.Summe(l.Gruppe.Where(e => e.AusgelesenAm < l.Erste).Select(e => e.Felder)),
                Feldbilanz.Summe(l.Gruppe.Where(e => e.AusgelesenAm >= l.Erste).Select(e => e.Felder))))
            .OrderBy(l => l.ErsteKorrektur)];
        return new(lieferanten, new(Feldbilanz.Summe(lieferanten.Select(l => l.Vorher)), Feldbilanz.Summe(lieferanten.Select(l => l.Nachher))));
    }

    /// <summary>Dunkelverarbeitung, wenn ohne Prüffall gebucht; Prüffall, sobald einer vorlag; null, solange offen.</summary>
    private static string? Ergebnis(Vorgang vorgang, IEnumerable<string> arten) =>
        arten.Contains(nameof(Zustand.Prüffall)) ? Prueffall
        : vorgang.Zustand == Zustand.Gebucht ? Dunkelverarbeitung
        : vorgang.Zustand == Zustand.Fehlgeschlagen ? Fehlgeschlagen
        : null;

    private static SortedDictionary<string, Feldbilanz> Feldbilanzen(Dictionary<string, Feldbilanz> felder, bool positionen) =>
        new(felder.Where(f => f.Key.StartsWith("/positionen/", StringComparison.Ordinal) == positionen).ToDictionary(), StringComparer.Ordinal);

    private static double Zahl(JsonObject daten, string name) => (double?)daten[name] ?? 0;

    /// <summary>JSON-Pointer → vereinheitlichter Wert jedes Blattfelds; null für fehlende Werte. Steuerzeilen nach Steuersatz
    /// geordnet (die Reihenfolge ist kein Lesefehler), ein Leistungsdatum ohne Ende gilt als eintägiger Zeitraum.</summary>
    public static Dictionary<string, string?> Einheitlich(JsonNode? rechnung)
    {
        if (rechnung is null) return [];
        rechnung = rechnung.DeepClone();
        if (rechnung["kopfdaten"] is JsonObject kopf)
        {
            if (kopf["steuern"] is JsonArray steuern)
                kopf["steuern"] = new JsonArray([.. steuern.Select(s => s?.DeepClone()).OrderBy(s => Wert(s?["steuersatz"]) is { } satz ? decimal.Parse(satz, CultureInfo.InvariantCulture) : decimal.MaxValue)]);
            if (kopf["leistungszeitraum"] is JsonObject zeitraum && Wert(zeitraum["bis"]) is null)
                zeitraum["bis"] = zeitraum["von"]?.DeepClone();
        }
        return Rechnungsschema.Blaetter(rechnung).ToDictionary(b => b.Key, b => Wert(b.Value));
    }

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

/// <summary>Felder zusammengezählt: richtig, ausgelesen, laut Ground Truth vorhanden.</summary>
/// <param name="Dokumente">Dokumente der Bilanz; bei einem einzelnen Feld: wie oft es verglichen wurde.</param>
public sealed record Feldbilanz(int Dokumente, int Richtig, int Ausgelesen, int Vorhanden)
{
    public static readonly Feldbilanz Leer = new(0, 0, 0, 0);
    /// <summary>Richtig ausgelesen geteilt durch alle ausgelesenen; null, wenn nichts ausgelesen wurde.</summary>
    public double? Precision => Ausgelesen == 0 ? null : (double)Richtig / Ausgelesen;
    /// <summary>Richtig ausgelesen geteilt durch die laut Ground Truth vorhandenen; null, wenn keins vorhanden ist.</summary>
    public double? Recall => Vorhanden == 0 ? null : (double)Richtig / Vorhanden;
    public Feldbilanz Plus(Feldbilanz b) => new(Dokumente + b.Dokumente, Richtig + b.Richtig, Ausgelesen + b.Ausgelesen, Vorhanden + b.Vorhanden);
    public static Feldbilanz Summe(IEnumerable<Feldbilanz> bilanzen) => bilanzen.Aggregate(Leer, (a, b) => a.Plus(b));
}

/// <summary>Vorgänge des Laufs nach Ergebnis; Dunkelverarbeitung ohne und nach Eskalation getrennt.</summary>
public sealed record Verteilung(int Dunkelverarbeitung, int NachEskalation, int Prueffall, int Fehlgeschlagen, int Offen);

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

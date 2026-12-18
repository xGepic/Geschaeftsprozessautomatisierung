using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Vorgaenge;

namespace Eingangsrechnungen.Kern.Evaluation;

/// <summary>Das Ergebnis eines Dokuments im Lauf, verglichen mit seiner Ground Truth.</summary>
public sealed record Dokumentergebnis(
    string Dokument, Guid VorgangId, string? Form, string? Lieferant, DateTimeOffset EingegangenAm,
    string? Pipeline, string? Modell, string[] Regelverstoesse,
    string? ErwartetesErgebnis, string? Ergebnis, bool? ErgebnisRichtig,
    string[] ErwarteteVerstoesse, string[] Verstoesse, bool? VerstoesseRichtig,
    string[] FalscheFelder, int VerglicheneFelder, Feldbilanz Felder, DateTimeOffset? AusgelesenAm,
    double LaufzeitS, double GpuSekunden, double LadezeitS, int Eingabetokens, int Ausgabetokens, double? DurchlaufzeitS)
{
    public bool Dunkel => Ergebnis == Kennzahlen.Dunkelverarbeitung;
}

/// <param name="Verteilung">Dunkelverarbeitung, Prüffall, Fehlgeschlagen, noch offen.</param>
/// <param name="Felder">Kopfdaten: JSON-Pointer (Steuerzeilen mit *) → Precision und Recall.</param>
/// <param name="Positionen">Positionen, nach Reihenfolge zugeordnet und getrennt ausgewiesen.</param>
/// <param name="ErgebnisRichtig">Anteil der Dokumente mit erwartetem Ergebnis, bei denen es eintrat; null ohne Erwartung.</param>
/// <param name="Bildabgleich">Lesefehler der kritischen Felder gegen das Ergebnis des Bildabgleichs; je Feld in <paramref name="BildabgleichProFeld"/>.</param>
/// <param name="NachForm">Dieselben Kennzahlen je Dokumentform (digital, scan_leicht, scan_stark); null in den Teilen selbst.</param>
public sealed partial record Kennzahlen(
    int Dokumente, bool Abgeschlossen, Verteilung Verteilung,
    double? Automatisierungsquote, double? FastPathAnteil,
    SortedDictionary<string, Feldbilanz> Felder, SortedDictionary<string, Feldbilanz> Positionen,
    Fehlerquote Fehlerquote, double? ErgebnisRichtig, double? VerstoesseRichtig,
    Abgleichbilanz Bildabgleich, SortedDictionary<string, Abgleichbilanz> BildabgleichProFeld,
    Messung Messung, Dictionary<string, string?> Modelle, Dictionary<string, string> Versionen,
    SortedDictionary<string, Kennzahlen>? NachForm)
{
    public const string Dunkelverarbeitung = "Dunkelverarbeitung", Prueffall = "Prüffall", Fehlgeschlagen = "Fehlgeschlagen";

    /// <summary>Kennungen des Kerns, die nicht in der Ground Truth stehen; beim Vergleich der Verstöße außen vor.</summary>
    public static readonly string[] NurImKern =
        [Regeln.Mahnung.Kennung, Regeln.KeinRechnungsdokument.Kennung, Regeln.ERechnungUngueltig.Kennung, Regeln.NichtImBildBestaetigt.Kennung];

    private static readonly string[] Messereignisse = [nameof(Zustand.Ausgelesen), Vorgang.AbgeglichenEreignis];

    public static (Kennzahlen Kennzahlen, List<Dokumentergebnis> Dokumente) Berechnen(IEnumerable<(Laufdokument Dokument, Vorgang Vorgang)> lauf) =>
        Berechnen(lauf, nachForm: true);

    private static (Kennzahlen Kennzahlen, List<Dokumentergebnis> Dokumente) Berechnen(IEnumerable<(Laufdokument Dokument, Vorgang Vorgang)> lauf, bool nachForm)
    {
        var laufListe = lauf.ToList();
        var felder = new Dictionary<string, Feldbilanz>();
        var abgleich = new Dictionary<string, Abgleichbilanz>();
        var mitAbgleich = 0;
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

            if (ereignisse.FirstOrDefault(e => e.Art == Vorgang.AbgeglichenEreignis).Daten is { } abgeglichen)
            {
                mitAbgleich++;
                foreach (var f in abgeglichen["felder"]!.AsArray())
                {
                    var zeiger = (string)f!["feld"]!;
                    var richtig = vergleich.GetValueOrDefault(Geordnet(zeiger, vorgang.AusgeleseneRechnung()))?.Richtig == 1;
                    var bestaetigt = (bool)f["bestaetigt"]!;
                    Hinzu(abgleich, Allgemein(zeiger), Abgleichbilanz.Feld(richtig, bestaetigt));
                }
            }
            // Mahnung und Sonstiges hätten nie einen Bildabgleich; ihre Lesefehler zählen hier nicht.
            else if (geprueft?["verstoesse"]?.AsArray().Count > 0 && !vorgang.IstFastPath && vorgang.Buchbar)
                foreach (var feld in vergleich.Where(f => f.Value.Richtig == 0).Select(f => Allgemein(f.Key)).Where(KritischeFelder.Bildabgleich.Contains))
                    Hinzu(abgleich, feld, Abgleichbilanz.Leer with { VonRegelnAbgefangen = 1 });

            ergebnisse.Add(new(
                dokument.DokumentId, vorgang.Id, (string?)wahrheit["form"], (string?)wahrheit["rechnung"]?["kopfdaten"]?["lieferant"]?["name"],
                vorgang.EingegangenAm, vorgang.Pipeline, (string?)geprueft?["modell"],
                [.. (geprueft?["verstoesse"]?.AsArray() ?? []).Select(v => (string)v!)],
                erwartetesErgebnis, ergebnis, erwartetesErgebnis is null || ergebnis is null ? null : erwartetesErgebnis == ergebnis,
                erwarteteVerstoesse, verstoesse, erwartet is null || ergebnis is null ? null : erwarteteVerstoesse.SequenceEqual(verstoesse),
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
            dunkel.Count, ergebnisse.Count(e => e.Ergebnis == Prueffall),
            ergebnisse.Count(e => e.Ergebnis == Fehlgeschlagen), ergebnisse.Count(e => e.Ergebnis is null));
        var proFeld = new SortedDictionary<string, double>(falschJeFeld.ToDictionary(f => f.Key, f => (double)f.Value.Falsch / f.Value.Verglichen), StringComparer.Ordinal);
        var kennzahlen = new Kennzahlen(
            n, verteilung.Offen == 0, verteilung,
            Anteil(dunkel.Count, n), Anteil(ergebnisse.Count(e => e.Pipeline == Vorgang.FastPath), n),
            Feldbilanzen(felder, positionen: false), Feldbilanzen(felder, positionen: true),
            new Fehlerquote(dunkel.Count, Anteil(dunkel.Count(e => e.FalscheFelder.Length > 0), dunkel.Count),
                Anteil(dunkel.Sum(e => e.FalscheFelder.Length), dunkel.Sum(e => e.VerglicheneFelder)), proFeld),
            Anteil(mitErwartung.Count(e => e.ErgebnisRichtig == true), mitErwartung.Count),
            Anteil(ergebnisse.Count(e => e.VerstoesseRichtig == true), ergebnisse.Count(e => e.VerstoesseRichtig is not null)),
            Abgleichbilanz.Summe(abgleich.Values) with { Vorgaenge = mitAbgleich }, new(abgleich, StringComparer.Ordinal),
            new Messung(
                ergebnisse.Sum(e => e.LaufzeitS), ergebnisse.Sum(e => e.GpuSekunden), ergebnisse.Sum(e => e.LadezeitS),
                ergebnisse.Sum(e => e.Eingabetokens), ergebnisse.Sum(e => e.Ausgabetokens),
                dunkel.Count == 0 ? null : dunkel.Average(e => e.DurchlaufzeitS ?? 0)),
            modelle, versionen,
            nachForm ? new(laufListe.GroupBy(l => (string?)JsonNode.Parse(l.Dokument.GroundTruth)!["form"] ?? "unbekannt")
                .ToDictionary(g => g.Key, g => Berechnen(g, nachForm: false).Kennzahlen), StringComparer.Ordinal) : null);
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

    /// <summary>Dunkelverarbeitung, wenn ohne Prüffall gebucht; Prüffall, sobald einer vorlag; null, solange offen.</summary>
    private static string? Ergebnis(Vorgang vorgang, IEnumerable<string> arten) =>
        arten.Contains(nameof(Zustand.Prüffall)) ? Prueffall
        : vorgang.Zustand == Zustand.Gebucht ? Dunkelverarbeitung
        : vorgang.Zustand == Zustand.Fehlgeschlagen ? Fehlgeschlagen
        : null;

    private static SortedDictionary<string, Feldbilanz> Feldbilanzen(Dictionary<string, Feldbilanz> felder, bool positionen) =>
        new(felder.Where(f => f.Key.StartsWith("/positionen/", StringComparison.Ordinal) == positionen).ToDictionary(), StringComparer.Ordinal);

    private static void Hinzu(Dictionary<string, Abgleichbilanz> bilanzen, string feld, Abgleichbilanz b) =>
        bilanzen[feld] = bilanzen.GetValueOrDefault(feld, Abgleichbilanz.Leer).Plus(b);

    /// <summary>Zeiger einer Steuerzeile in die Reihenfolge von <see cref="Einheitlich"/> (nach Steuersatz) übersetzt.</summary>
    private static string Geordnet(string zeiger, JsonNode rechnung)
    {
        if (SteuerZeile().Match(zeiger) is not { Success: true } treffer) return zeiger;
        var reihenfolge = (rechnung["kopfdaten"]?["steuern"]?.AsArray() ?? []).Select((s, i) => (i, Satz: Steuersatz(s))).OrderBy(s => s.Satz).Select(s => s.i).ToList();
        return $"/kopfdaten/steuern/{reihenfolge.IndexOf(int.Parse(treffer.Groups[1].Value, CultureInfo.InvariantCulture))}/{treffer.Groups[2].Value}";
    }

    [GeneratedRegex(@"^/kopfdaten/steuern/(\d+)/(.+)$")]
    private static partial Regex SteuerZeile();

    private static decimal Steuersatz(JsonNode? steuer) =>
        Wert(steuer?["steuersatz"]) is { } satz ? decimal.Parse(satz, CultureInfo.InvariantCulture) : decimal.MaxValue;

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
                kopf["steuern"] = new JsonArray([.. steuern.Select(s => s?.DeepClone()).OrderBy(Steuersatz)]);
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

/// <summary>Bildabgleich gegen die Ground Truth: <paramref name="Erkannt"/> falsch gelesen und nicht bestätigt, <paramref name="Uebersehen"/>
/// falsch gelesen und bestätigt, <paramref name="Fehlalarm"/> richtig gelesen und nicht bestätigt, <paramref name="Bestaetigt"/> richtig und bestätigt.
/// <paramref name="VonRegelnAbgefangen"/>: Lesefehler in Vorgängen, die wegen eines Regelverstoßes keinen Bildabgleich hatten.</summary>
/// <param name="Vorgaenge">Vorgänge mit Bildabgleich; bei einem einzelnen Feld: wie oft es abgeglichen wurde.</param>
public sealed record Abgleichbilanz(int Vorgaenge, int Erkannt, int Uebersehen, int Fehlalarm, int Bestaetigt, int VonRegelnAbgefangen)
{
    public static readonly Abgleichbilanz Leer = new(0, 0, 0, 0, 0, 0);
    /// <summary>Ein abgeglichenes Feld: richtig gelesen laut Ground Truth, bestätigt laut Bildabgleich.</summary>
    public static Abgleichbilanz Feld(bool richtig, bool bestaetigt) =>
        new(1, !richtig && !bestaetigt ? 1 : 0, !richtig && bestaetigt ? 1 : 0, richtig && !bestaetigt ? 1 : 0, richtig && bestaetigt ? 1 : 0, 0);
    public double? Erkennungsrate => Erkannt + Uebersehen == 0 ? null : (double)Erkannt / (Erkannt + Uebersehen);
    /// <summary>Fehlalarme unter allen richtig gelesenen Feldern.</summary>
    public double? Fehlalarmquote => Fehlalarm + Bestaetigt == 0 ? null : (double)Fehlalarm / (Fehlalarm + Bestaetigt);
    public Abgleichbilanz Plus(Abgleichbilanz b) => new(Vorgaenge + b.Vorgaenge, Erkannt + b.Erkannt, Uebersehen + b.Uebersehen,
        Fehlalarm + b.Fehlalarm, Bestaetigt + b.Bestaetigt, VonRegelnAbgefangen + b.VonRegelnAbgefangen);
    public static Abgleichbilanz Summe(IEnumerable<Abgleichbilanz> bilanzen) => bilanzen.Aggregate(Leer, (a, b) => a.Plus(b));
}

/// <summary>Vorgänge des Laufs nach Ergebnis.</summary>
public sealed record Verteilung(int Dunkelverarbeitung, int Prueffall, int Fehlgeschlagen, int Offen);

/// <param name="Gebucht">Gebuchte Vorgänge in Dunkelverarbeitung.</param>
/// <param name="Vorgaenge">Anteil der gebuchten Vorgänge mit mindestens einem falschen Feld.</param>
/// <param name="Felder">Anteil falscher Felder unter allen verglichenen Feldern der gebuchten Vorgänge (Vergleich: 1 % beim Abtippen).</param>
public sealed record Fehlerquote(int Gebucht, double? Vorgaenge, double? Felder, SortedDictionary<string, double> ProFeld);

/// <summary>Summen über alle Vorgänge des Laufs; die Ladezeit der Modelle getrennt, in den GPU-Sekunden nicht enthalten.</summary>
public sealed record Messung(double LaufzeitS, double GpuSekunden, double LadezeitS, int Eingabetokens, int Ausgabetokens, double? DurchlaufzeitDunkelS);

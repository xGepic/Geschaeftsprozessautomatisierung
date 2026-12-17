using System.Globalization;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Kern.Pruefung;

/// <summary>Auslesebedingte Prüfregeln: Verstöße, die vermutlich durch falsches Auslesen entstehen. Ohne Zugriff auf Stammdaten.</summary>
/// <remarks>Bezugsdatum für „Datum plausibel“ ist <c>Pruefung:Stichtag</c>, sonst heute. Der Evaluationslauf setzt den Stichtag des Datensatzes.</remarks>
public sealed class AuslesebedingtePruefung(IConfiguration config)
{
    private const decimal Toleranz = 0.02m;
    private static readonly DateOnly SummenJeSteuersatzBis = new(2027, 12, 31);
    private static readonly Dictionary<string, decimal[]> Steuersaetze = new() { ["DE"] = [19, 7, 0], ["AT"] = [20, 13, 10, 0] };
    private static readonly Dictionary<string, decimal> Kleinbetragsgrenze = new() { ["DE"] = 250m, ["AT"] = 400m };
    private static readonly Dictionary<string, string> Paragraf = new() { ["DE"] = "§ 14 UStG (DE)", ["AT"] = "§ 11 UStG (AT)" };
    private const decimal EmpfaengerUidUeberAt = 10_000m;
    private static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-DE");

    /// <param name="fastPath">Aus dem E-Rechnungs-Fast-Path: Fehlen die Positionen ganz (nur Summen je Steuersatz), entfallen die Positionsregeln.</param>
    /// <param name="stichtag">Bezugsdatum für „Datum plausibel“; null: Pruefung:Stichtag, sonst heute.</param>
    public List<Verstoss> Pruefen(JsonObject rechnung, bool fastPath, DateOnly? stichtag = null)
    {
        var verstoesse = new List<Verstoss>();
        var land = Land(rechnung["kopfdaten"]);
        // BMF-Schreiben vom 15.10.2026, Rn. 19: nur für Rechnungen bis Ende 2027, Einzelpositionen dann in einer Anlage.
        // shortcut: Ob es eine Bruttopreisrechnung ist, sagt das XML nicht; geprüft wird nur das Datum. Ausbauen, falls das BMF ein Merkmal festlegt.
        var ohnePositionen = fastPath && rechnung["positionen"] is JsonArray { Count: 0 }
            && Datum(Wert(rechnung["kopfdaten"], "/kopfdaten/rechnungsdatum")) <= SummenJeSteuersatzBis;
        if (Summen(rechnung, ohnePositionen) is { } summe) verstoesse.Add(summe);
        if (Saetze(rechnung, land) is { } satz) verstoesse.Add(satz);
        if (Pflichtangaben(rechnung, land, ohnePositionen) is { } pflicht) verstoesse.Add(pflicht);
        verstoesse.AddRange(FormatVerstoesse(rechnung["kopfdaten"]));
        if (Plausibel(rechnung["kopfdaten"], stichtag ?? Stichtag()) is { } datum) verstoesse.Add(datum);
        return verstoesse;
    }

    // Einmal beim Erzeugen geprüft, mit klarer Meldung statt einer FormatException in jeder Prüfung.
    private readonly DateOnly? festerStichtag = config["Pruefung:Stichtag"] is { Length: > 0 } text
        ? Datum(text) ?? throw new InvalidOperationException($"Pruefung:Stichtag „{text}“ ist kein Datum im Format JJJJ-MM-TT.")
        : null;

    private DateOnly Stichtag() => festerStichtag ?? DateOnly.FromDateTime(DateTime.Today);

    /// <summary>Rechnungsdatum nicht in der Zukunft und nicht älter als 12 Monate (Stichtag eingeschlossen).</summary>
    private static Verstoss? Plausibel(JsonNode? kopf, DateOnly stichtag)
    {
        if (Datum(Wert(kopf, "/kopfdaten/rechnungsdatum")) is not { } datum) return null;  // fehlt oder unlesbar: andere Regeln
        if (datum > stichtag)
            return Regeln.DatumPlausibel.Verletzt(AufDeutsch($"Das Rechnungsdatum {datum:dd.MM.yyyy} liegt in der Zukunft (Stichtag {stichtag:dd.MM.yyyy})."));
        if (datum < stichtag.AddMonths(-12))
            return Regeln.DatumPlausibel.Verletzt(AufDeutsch($"Das Rechnungsdatum {datum:dd.MM.yyyy} ist älter als 12 Monate (Stichtag {stichtag:dd.MM.yyyy})."));
        return null;
    }

    private static readonly string[] Datumsfelder =
        ["/kopfdaten/rechnungsdatum", "/kopfdaten/leistungszeitraum/von", "/kopfdaten/leistungszeitraum/bis", "/kopfdaten/faelligkeitsdatum"];

    /// <summary>IBAN-Prüfziffer, Aufbau der USt-IdNr. (Lieferant und Empfänger), lesbares Datum (JJJJ-MM-TT). Fehlende Werte prüfen die Pflichtangaben.</summary>
    private static IEnumerable<Verstoss> FormatVerstoesse(JsonNode? kopf)
    {
        if (Wert(kopf, "/kopfdaten/iban") is { } iban && !Formate.IbanGueltig(iban))
            yield return Regeln.IbanFormat.Verletzt($"Die IBAN {iban} ist ungültig (Aufbau oder Prüfziffer).");

        var uids = new[] { ("/kopfdaten/ust_idnr", "USt-IdNr. des Lieferanten"), ("/kopfdaten/empfaenger/uid", "UID des Empfängers") }
            .Select(f => (f.Item1, f.Item2, Wert: Wert(kopf, f.Item1)))
            .Where(f => f.Wert is not null && !Formate.UstIdnrGueltig(f.Wert))
            .ToList();
        if (uids.Count > 0)
            yield return Regeln.UstIdnrFormat.Verletzt(
                string.Join(" ", uids.Select(u => $"{u.Item2} {u.Wert} ist ungültig (Aufbau oder Prüfziffer).")), uids.Select(u => u.Item1));

        var unlesbar = Datumsfelder.Where(f => Wert(kopf, f) is { } text && Datum(text) is null).ToList();
        if (unlesbar.Count > 0)
            yield return Regeln.DatumFormat.Verletzt(
                $"Nicht lesbares Datum: {string.Join(", ", unlesbar.Select(f => $"{f.Split('/')[^1]} „{Wert(kopf, f)}“"))}.", unlesbar);
    }

    /// <summary>Datum im Format des Rechnungsschemas (JJJJ-MM-TT), sonst null.</summary>
    private static DateOnly? Datum(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var datum) ? datum : null;

    /// <summary>Textwert an einem JSON-Pointer unter /kopfdaten, leer als null.</summary>
    private static string? Wert(JsonNode? kopf, string zeiger) =>
        zeiger.Split('/')[2..].Aggregate(kopf, (k, t) => k?[t]) is JsonValue wert && wert.TryGetValue<string>(out var text)
            && !string.IsNullOrWhiteSpace(text) ? text : null;

    /// <summary>Pflichtangaben; Kleinbetragsrechnungen (DE bis 250 €, AT bis 400 € brutto) mit verkürztem Katalog, AT über 10.000 € mit Empfänger-UID, im vollen Katalog nur mit UID des Lieferanten.</summary>
    private static Verstoss? Pflichtangaben(JsonObject rechnung, string land, bool ohnePositionen)
    {
        var kopf = rechnung["kopfdaten"];
        var brutto = Zahl(kopf?["bruttobetrag"]);
        var kleinbetrag = brutto <= Kleinbetragsgrenze[land];  // ohne lesbaren Bruttobetrag gilt der volle Katalog
        var pflicht = new List<(string Feld, string Name, bool Vorhanden)>
        {
            ("/kopfdaten/lieferant/name", "Name des Lieferanten", Vorhanden(kopf?["lieferant"]?["name"])),
            ("/kopfdaten/lieferant/anschrift", "Anschrift des Lieferanten", Vorhanden(kopf?["lieferant"]?["anschrift"])),
            ("/kopfdaten/rechnungsdatum", "Rechnungsdatum", Vorhanden(kopf?["rechnungsdatum"])),
            ("/positionen", "Positionen", ohnePositionen || rechnung["positionen"] is JsonArray { Count: > 0 }),
            ("/kopfdaten/steuern", "Steuersatz und Steuerbetrag", kopf?["steuern"] is JsonArray { Count: > 0 }),
        };
        if (!kleinbetrag)
            pflicht.AddRange([
                land == "AT"
                    ? ("/kopfdaten/ust_idnr", "UID des Lieferanten", Vorhanden(kopf?["ust_idnr"]))
                    : ("/kopfdaten/ust_idnr", "USt-IdNr. oder Steuernummer", Vorhanden(kopf?["ust_idnr"]) || Vorhanden(kopf?["steuernummer"])),
                ("/kopfdaten/empfaenger/name", "Name des Empfängers", Vorhanden(kopf?["empfaenger"]?["name"])),
                ("/kopfdaten/empfaenger/anschrift", "Anschrift des Empfängers", Vorhanden(kopf?["empfaenger"]?["anschrift"])),
                ("/kopfdaten/rechnungsnummer", "Rechnungsnummer", Vorhanden(kopf?["rechnungsnummer"])),
                ("/kopfdaten/leistungszeitraum/von", "Leistungsdatum oder -zeitraum", Vorhanden(kopf?["leistungszeitraum"]?["von"])),
            ]);
        if (land == "AT" && brutto > EmpfaengerUidUeberAt)
            pflicht.Add(("/kopfdaten/empfaenger/uid", "UID des Empfängers (über 10.000 € brutto)", Vorhanden(kopf?["empfaenger"]?["uid"])));

        var fehlend = pflicht.Where(p => !p.Vorhanden).ToList();
        if (fehlend.Count == 0) return null;
        var katalog = kleinbetrag ? $"verkürzter Katalog für Kleinbetragsrechnungen bis {Kleinbetragsgrenze[land]:0} €" : "voller Katalog";
        return Regeln.Pflichtangaben.Verletzt(
            $"Es fehlen Pflichtangaben nach {Paragraf[land]}, {katalog}: {string.Join(", ", fehlend.Select(f => f.Name))}.",
            fehlend.Select(f => f.Feld));
    }

    private static bool Vorhanden(JsonNode? knoten) => knoten switch
    {
        null => false,
        JsonValue wert when wert.TryGetValue<string>(out var text) => !string.IsNullOrWhiteSpace(text),
        _ => true,
    };

    /// <summary>Land des Lieferanten aus USt-IdNr., sonst IBAN; sonst DE.</summary>
    private static string Land(JsonNode? kopf)
    {
        // shortcut: Andere Länder werden wie DE geprüft; bei Lieferanten außerhalb DE/AT eigene Sätze und Kataloge ergänzen.
        foreach (var feld in new[] { "ust_idnr", "iban" })
            if (kopf?[feld] is JsonValue wert && wert.TryGetValue<string>(out var text) && text.TrimStart().StartsWith("AT", StringComparison.OrdinalIgnoreCase))
                return "AT";
        return "DE";
    }

    private static Verstoss? Saetze(JsonObject rechnung, string land)
    {
        var unzulaessig = new SortedSet<string>();
        var saetze = new SortedSet<decimal>();
        void Pruefe(JsonNode? knoten, string feld)
        {
            if (Zahl(knoten?["steuersatz"]) is { } satz && !Steuersaetze[land].Contains(satz))
            {
                unzulaessig.Add(feld);
                saetze.Add(satz);
            }
        }
        foreach (var (zeile, i) in (rechnung["kopfdaten"]?["steuern"] as JsonArray ?? []).Select((z, i) => (z, i)))
            Pruefe(zeile, $"/kopfdaten/steuern/{i}/steuersatz");
        foreach (var (position, i) in (rechnung["positionen"] as JsonArray ?? []).Select((p, i) => (p, i)))
            Pruefe(position, $"/positionen/{i}/steuersatz");
        return unzulaessig.Count == 0
            ? null
            : Regeln.Steuersatz.Verletzt(AufDeutsch($"Steuersatz {string.Join(", ", saetze.Select(Prozent))} ist in {land} nicht zulässig (erlaubt: {string.Join(", ", Steuersaetze[land].Select(Prozent))})."), unzulaessig);
    }

    /// <summary>Positionen ergeben den Nettobetrag je Steuersatz, Steuer = Netto × Satz, Netto plus Steuer ergibt Brutto (je ±0,02 €).</summary>
    private static Verstoss? Summen(JsonObject rechnung, bool ohnePositionen)
    {
        var kopf = rechnung["kopfdaten"];
        var meldungen = new List<string>();
        var felder = new SortedSet<string>();

        var ausPositionen = new Dictionary<decimal, decimal>();
        foreach (var (position, i) in (rechnung["positionen"] as JsonArray ?? []).Select((p, i) => (p, i)))
        {
            if (Zahl(position?["steuersatz"]) is not { } satz || Zahl(position?["betrag_netto"]) is not { } netto)
            {
                meldungen.Add($"Position {i + 1}: Steuersatz oder Nettobetrag fehlt.");
                felder.Add($"/positionen/{i}");
                continue;
            }
            ausPositionen[satz] = ausPositionen.GetValueOrDefault(satz) + netto;
        }

        var summe = 0m;
        var ausSteuern = new Dictionary<decimal, (decimal Netto, decimal Steuer, List<string> Zeilen)>();
        foreach (var (zeile, i) in (kopf?["steuern"] as JsonArray ?? []).Select((z, i) => (z, i)))
        {
            if (Zahl(zeile?["steuersatz"]) is not { } satz || Zahl(zeile?["nettobetrag"]) is not { } netto
                || Zahl(zeile?["steuerbetrag"]) is not { } steuer)
            {
                meldungen.Add($"Steuerzeile {i + 1} ist unvollständig.");
                felder.Add($"/kopfdaten/steuern/{i}");
                continue;
            }
            summe += netto + steuer;
            var bisher = ausSteuern.GetValueOrDefault(satz, (0m, 0m, []));
            ausSteuern[satz] = (bisher.Netto + netto, bisher.Steuer + steuer, [.. bisher.Zeilen, $"/kopfdaten/steuern/{i}"]);
        }
        // Mehrere Steuerzeilen zum selben Satz werden zusammengezählt; Sätze nur auf einer Seite fallen auf.
        foreach (var satz in ausSteuern.Keys.Union(ausPositionen.Keys).Order())
        {
            var positionen = ausPositionen.GetValueOrDefault(satz);
            if (!ausSteuern.TryGetValue(satz, out var zeile))
            {
                meldungen.Add(AufDeutsch($"Für den Steuersatz {Prozent(satz)} der Positionen fehlt eine Steuerzeile."));
                felder.UnionWith(["/positionen", "/kopfdaten/steuern"]);
                continue;
            }
            if (!ohnePositionen && (!ausPositionen.ContainsKey(satz) || Math.Abs(zeile.Netto - positionen) > Toleranz))
            {
                meldungen.Add(AufDeutsch($"Die Positionen zu {Prozent(satz)} ergeben {positionen:N2} €, ausgewiesen sind {zeile.Netto:N2} € netto."));
                felder.UnionWith(["/positionen", .. zeile.Zeilen.Select(z => $"{z}/nettobetrag")]);
            }
            var erwartet = Math.Round(zeile.Netto * satz / 100, 2, MidpointRounding.AwayFromZero);
            if (Math.Abs(zeile.Steuer - erwartet) > Toleranz)
            {
                meldungen.Add(AufDeutsch($"Die Steuer zu {Prozent(satz)} auf {zeile.Netto:N2} € beträgt {erwartet:N2} €, ausgewiesen sind {zeile.Steuer:N2} €."));
                felder.UnionWith(zeile.Zeilen.Select(z => $"{z}/steuerbetrag"));
            }
        }

        if (Zahl(kopf?["bruttobetrag"]) is not { } brutto)
        {
            meldungen.Add("Der Bruttobetrag fehlt.");
            felder.Add("/kopfdaten/bruttobetrag");
        }
        else if (Math.Abs(summe - brutto) > Toleranz)
        {
            meldungen.Add(AufDeutsch($"Netto plus Steuer ergibt {summe:N2} €, ausgewiesen sind {brutto:N2} € brutto."));
            felder.UnionWith(["/kopfdaten/steuern", "/kopfdaten/bruttobetrag"]);
        }

        return meldungen.Count == 0 ? null : Regeln.Summe.Verletzt(string.Join(" ", meldungen), felder);
    }

    private static decimal? Zahl(JsonNode? knoten) =>
        knoten is JsonValue wert && wert.TryGetValue<decimal>(out var zahl) ? zahl : null;

    private static string AufDeutsch(FormattableString text) => text.ToString(Deutsch);

    private static string Prozent(decimal satz) => satz.ToString("0.## '%'", Deutsch);
}

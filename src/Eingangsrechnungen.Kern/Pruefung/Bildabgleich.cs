using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Eingangsrechnungen.Kern.Pruefung;

/// <summary>Ein abgeschriebener Streifen einer Seite (Anteile der Seitenhöhe), wie ihn das Prüfmodell liefert.</summary>
public sealed record Streifen(int Seite, double Oben, double Unten, string Text);

/// <summary>Das Ergebnis je kritischem Feld; <paramref name="Zeile"/> und <paramref name="Fundstelle"/> nur, wenn bestätigt.</summary>
public sealed record Feldabgleich(string Feld, string Wert, bool Bestaetigt, string? Zeile, Streifen? Fundstelle);

/// <summary>Bildabgleich (ADR 0003): Ein kritisches Feld ist bestätigt, wenn eine Schreibweise seines Werts im abgeschriebenen Text
/// als zusammenhängende Zeichenfolge an Wortgrenzen steht, ohne Leerraum und ohne Unterschied in Groß- und Kleinschreibung.</summary>
public static partial class Bildabgleich
{
    private static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-DE");
    private static readonly string[] Betraege = ["bruttobetrag", "nettobetrag", "steuerbetrag"];

    /// <summary>Alle vorhandenen kritischen Felder außer <paramref name="ausgenommen"/> (etwa aus dem XML eines ZUGFeRD-Teilprofils).</summary>
    public static List<Feldabgleich> Abgleichen(JsonObject rechnung, IReadOnlyList<Streifen> streifen, IReadOnlyCollection<string> ausgenommen) =>
        [.. Felder(rechnung).Where(f => !ausgenommen.Contains(f.Zeiger)).Select(f => Suchen(f.Zeiger, f.Wert, streifen))];

    /// <summary>Kopfdaten laut <see cref="KritischeFelder"/> und die Beträge jeder Steuerzeile, sofern sie einen Wert haben.</summary>
    private static IEnumerable<(string Zeiger, JsonNode Wert)> Felder(JsonObject rechnung) =>
        Rechnungsschema.Blaetter(rechnung)
            .Where(b => KritischeFelder.Kopfdaten.Contains(b.Key) || Steuerbetrag().IsMatch(b.Key))
            .Where(b => b.Value is JsonValue wert && !string.IsNullOrWhiteSpace(wert.ToString()))
            .Select(b => (b.Key, b.Value!));

    [GeneratedRegex(@"^/kopfdaten/steuern/\d+/(nettobetrag|steuerbetrag)$")]
    private static partial Regex Steuerbetrag();

    private static Feldabgleich Suchen(string zeiger, JsonNode wert, IReadOnlyList<Streifen> streifen)
    {
        var betrag = IstBetrag(zeiger);
        foreach (var muster in Schreibweisen(zeiger, wert).Select(s => Muster(s, betrag)))
            foreach (var s in streifen)
                if (muster.Match(s.Text) is { Success: true } treffer)
                    return new(zeiger, wert.ToString(), true, Zeile(s.Text, treffer), s);
        return new(zeiger, wert.ToString(), false, null, null);
    }

    /// <summary>Wie der Wert gedruckt sein kann: Beträge deutsch und englisch, mit und ohne Tausendertrennzeichen; Datum mit Punkten oder ISO.</summary>
    /// <remarks>shortcut: Beträge ohne Vorzeichen, eine Gutschrift mit „-119,00“ bestätigt also 119; das Vorzeichen prüfen Dokumenttyp und Summenregel.</remarks>
    public static IEnumerable<string> Schreibweisen(string zeiger, JsonNode wert)
    {
        if (IstBetrag(zeiger) && wert.GetValue<decimal>() is var betrag)
        {
            betrag = Math.Abs(betrag);
            return [betrag.ToString("N2", Deutsch), betrag.ToString("F2", Deutsch), betrag.ToString("N2", CultureInfo.InvariantCulture), betrag.ToString("F2", CultureInfo.InvariantCulture)];
        }
        var text = wert.ToString();
        if (zeiger == "/kopfdaten/rechnungsdatum" && DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var datum))
            return [datum.ToString("dd.MM.yyyy", Deutsch), datum.ToString("d.M.yyyy", Deutsch), datum.ToString("dd.MM.yy", Deutsch), text];
        return [text];
    }

    private static bool IstBetrag(string zeiger) => Betraege.Contains(zeiger[(zeiger.LastIndexOf('/') + 1)..]);

    /// <summary>Jedes Zeichen außer Leerraum in Folge, dazwischen beliebiger Leerraum; davor und danach kein Buchstabe und keine Ziffer.
    /// Vor einem Betrag auch keine Ziffer mit Trennzeichen: 234,56 ist in 1.234,56 nicht bestätigt.</summary>
    private static Regex Muster(string schreibweise, bool betrag) =>
        new($@"(?<![\p{{L}}\p{{N}}]){(betrag ? @"(?<!\d[.,'\s])" : "")}{string.Join(@"\s*", schreibweise.Where(z => !char.IsWhiteSpace(z)).Select(z => Regex.Escape(z.ToString())))}(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static string Zeile(string text, Match treffer)
    {
        var anfang = text.LastIndexOf('\n', Math.Max(0, treffer.Index - 1)) + 1;
        var ende = text.IndexOf('\n', treffer.Index + treffer.Length);
        return text[anfang..(ende < 0 ? text.Length : ende)].Trim();
    }
}

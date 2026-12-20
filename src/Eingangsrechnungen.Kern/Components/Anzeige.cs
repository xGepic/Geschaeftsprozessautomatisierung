using System.Globalization;
using Eingangsrechnungen.Kern.Evaluation;
using Eingangsrechnungen.Kern.Pruefung;

namespace Eingangsrechnungen.Kern.Components;

/// <summary>Zahlformate der Oberfläche, deutsch.</summary>
public static class Anzeige
{
    public static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Anteil 0–1 als Prozent mit höchstens einer Nachkommastelle; „–“ ohne Wert.</summary>
    public static string Prozent(double? anteil) => anteil is { } a ? (a * 100).ToString("0.#", Deutsch) + " %" : "–";

    public static string Zahl(double wert) => wert.ToString("0.##", Deutsch);

    /// <summary>Von–Bis einer Spanne, ohne Einheit.</summary>
    public static string Bereich(Spanne s) => $"{Zahl(s.Von!.Value)}–{Zahl(s.Bis!.Value)}";

    /// <summary>Zahl für SVG- und CSS-Werte: Punkt als Dezimaltrenner.</summary>
    public static string Css(double wert) => wert.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Ein Teil eines Ring- oder Stapeldiagramms; Art wählt die Farbe (Klasse art-…).</summary>
    public sealed record Segment(string Name, double Wert, string Art);

    /// <summary>Zustandszeichen eines Prüfgrunds: gelb, wenn nur im Bild nicht bestätigt; Betrugsverdacht eigens.</summary>
    public static string Zeichenart(Verstoss v) =>
        v.Betrugsverdacht ? "betrug" : v.Kennung == Regeln.NichtImBildBestaetigt.Kennung ? "unsicher" : "verstoss";
}

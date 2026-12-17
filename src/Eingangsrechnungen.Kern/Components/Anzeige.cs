using System.Globalization;
using Eingangsrechnungen.Kern.Evaluation;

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
}

namespace Eingangsrechnungen.Kern.Evaluation;

/// <summary>Ein Punkt der Kurve: bei diesem Schwellwert so viel Dunkelverarbeitung mit so vielen falschen Feldern.</summary>
public sealed record Kalibrierpunkt(double Schwellwert, double Automatisierungsquote, double? Feldfehlerquote);

/// <param name="Schwellwert">Null, wenn kein Schwellwert das Ziel erreicht.</param>
public sealed record Kalibrierungsergebnis(
    string Modell, double Ziel, double? Schwellwert, double? Automatisierungsquote, double? Feldfehlerquote, int Dokumente, List<Kalibrierpunkt> Kurve);

/// <summary>Schwellwerte je Modell (SPEC: Confidence und Routing): höchstens <see cref="Ziel"/> falsche Felder in der Dunkelverarbeitung,
/// darunter die höchste Automatisierungsquote.</summary>
/// <remarks>Grundlage ist ein Lauf mit einem Modell und ohne Eskalation: Jedes Dokument hat genau eine Confidence, und ob es
/// dunkel verarbeitet würde, hängt nur noch vom Schwellwert ab (Confidence darüber und kein Regelverstoß).
/// Nicht nachgebildet wird, dass eine andere Dunkelverarbeitung andere Dubletten im Zielsystem erzeugt hätte.</remarks>
public static class Kalibrierung
{
    /// <summary>Höchstens 1 % falsche Felder, wie beim Abtippen (Barchard &amp; Pace 2011).</summary>
    public const double Ziel = 0.01;

    public static Kalibrierungsergebnis Suchen(string modell, IReadOnlyList<Dokumentergebnis> dokumente)
    {
        // Ohne kritische Felder (Confidence null) entscheidet allein die Regelprüfung, wie im Routing.
        var ohneVerstoss = dokumente.Where(d => d.Regelverstoesse.Length == 0).ToList();
        var kurve = dokumente.Select(d => d.Confidence ?? 0).Append(0).Distinct().Order()
            .Select(schwellwert =>
            {
                var dunkel = ohneVerstoss.Where(d => d.Confidence is not { } c || c > schwellwert).ToList();
                var verglichen = dunkel.Sum(d => d.VerglicheneFelder);
                return new Kalibrierpunkt(schwellwert, (double)dunkel.Count / dokumente.Count,
                    verglichen == 0 ? null : (double)dunkel.Sum(d => d.FalscheFelder.Length) / verglichen);
            })
            .ToList();
        // Höchste Quote innerhalb des Ziels; bei Gleichstand der höhere, also vorsichtigere Schwellwert.
        var bester = kurve.Where(p => p.Feldfehlerquote is null or <= Ziel)
            .OrderByDescending(p => p.Automatisierungsquote).ThenByDescending(p => p.Schwellwert).FirstOrDefault();
        return new(modell, Ziel, bester?.Schwellwert, bester?.Automatisierungsquote, bester?.Feldfehlerquote, dokumente.Count, kurve);
    }
}

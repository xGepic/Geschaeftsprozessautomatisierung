namespace Eingangsrechnungen.Kern.Evaluation;

/// <summary>Ein Wert mit Spanne; Von und Bis null, wenn es keine gibt.</summary>
public sealed record Spanne(double Wert, double? Von = null, double? Bis = null);

/// <summary>Ein Vorher-Wert der Ausgangslage mit Quelle (SPEC, Further Notes: Ausgangslage).</summary>
public sealed record Studienwert(string Groesse, string Basiswert, string Spanne, string Quelle, bool UsBenchmark = false);

/// <summary>Vorher-Nachher-Rechnung des Dashboards (SPEC: Messung und Dashboard).</summary>
public static class VorherNachher
{
    public static readonly Studienwert[] Ausgangslage =
    [
        new("Bearbeitungsminuten pro Rechnung", "10 min", "6–15 min",
            "Hergeleitet aus APQC 2026 (Median 11.667 Rechnungen pro Vollzeitkraft und Jahr, n = 4.448, ≈ 8 min) und Billentis 2017 (≈ 7–9,5 min)"),
        new("Zusatzaufwand pro Ausnahmefall", "+20 min", "15–45 min", "IOFM 2024 (nur sekundär belegt), passend zum Billentis-Faktor 3–8×"),
        new("Stundensatz", "45 €/h", "40–60 €/h",
            "Destatis, PM Nr. 148 vom 29.04.2026 (Arbeitskosten 2025). AT: 46,30 €/h (IMK über ORF). 60 €/h Vollkosten laut Billentis"),
        new("Personalkosten pro Rechnung", "≈ 7,50 €", "4,50–15 €",
            "Formel 10 min × 45 €/h. Plausibel gegenüber Billentis (5–15 € direkt) und APQC (Median 6 $ Vollkosten)"),
        new("Vollkosten Papierrechnung (nur zum Vergleich)", "17,60 €", "10–18 €",
            "Billentis, Business Case E-Invoicing, 2017, Einzelfall, inkl. Zahlung und Archiv"),
        new("Durchlaufzeit", "8 Tage", "3–11 Tage", "Ardent Partners, State of ePayables 2025 (Ø 8,2 Tage), Umfrage von Anbietern gesponsert", UsBenchmark: true),
        new("Ausnahmequote", "18 %", "11–20 %", "Ardent Partners 2025 (18,4 %)", UsBenchmark: true),
        new("Erfassungsfehler pro Feld", "1 %", "0,5–2 %", "Barchard & Pace 2011, Computers in Human Behavior 27(5), Laborexperiment"),
    ];

    public static readonly Spanne Stundensatz = new(45, 40, 60);  // €/h
    public static readonly Spanne LiegezeitTage = new(1, 0.5, 3);  // Annahme: Liegezeit eines Prüffalls bis zur Bearbeitung
    public static readonly Spanne DurchlaufzeitVorherTage = new(8, 3, 11);
    public static readonly Spanne PersonalkostenVorher = new(7.5, 4.5, 15);  // €
    public static readonly Spanne FehlerquoteVorher = new(0.01, 0.005, 0.02);  // pro Feld
    // Klärung echter Ausnahmen (Rückfrage bei Lieferant oder Fachabteilung) bleibt auch mit dem System; sie steckt in den 10 Minuten von vorher.
    public static readonly Spanne AusnahmequoteVorher = new(0.18, 0.11, 0.20);
    public static readonly Spanne KlaerungMinuten = new(20, 15, 45);
    public const double GpuWatt = 450, StromEuroJeKwh = 0.30;

    /// <summary>Cloud-Vergleich, nur hochgerechnet, nie aufgerufen: Claude Haiku 5.5, Listenpreis je Million Tokens (Prompts bis 100.000 Tokens).</summary>
    public const string CloudModell = "Claude Haiku 5.5", CloudPreisStand = "Listenpreis der Claude API, Stand 03.11.2026";
    public const double CloudEingabeUsdJeMio = 0.10, CloudAusgabeUsdJeMio = 0.50;

    /// <param name="Pruefminuten">Mittel und Spanne (kleinster bis größter Wert) der gemessenen Bearbeitungszeiten; null ohne Messung.</param>
    /// <param name="Personalkosten">€ pro Vorgang: Prüfzeit plus Klärungskosten; null ohne gemessene Prüfminuten.</param>
    /// <param name="Klaerungskosten">€ pro Vorgang für die Klärung echter Ausnahmen (Ausnahmequote × Klärungsminuten × Stundensatz).</param>
    /// <param name="Rechenkosten">€ pro Vorgang aus den GPU-Sekunden.</param>
    /// <param name="CloudUsd">$ pro Vorgang, wenn die gezählten Tokens über die Cloud-API gelaufen wären.</param>
    /// <param name="DurchlaufzeitTage">Mittel über Dunkelverarbeitung (gemessen) und Prüffälle (Liegezeit plus Prüfminuten).</param>
    public sealed record Nachher(
        int Vorgaenge, int GemessenePrueffaelle, Spanne? Pruefminuten, double Prueffallanteil,
        Spanne? Personalkosten, Spanne Klaerungskosten, double Rechenkosten, double CloudUsd, Spanne? DurchlaufzeitTage);

    public static Nachher Berechnen(Kennzahlen kennzahlen, IReadOnlyList<double> bearbeitungssekunden)
    {
        var v = kennzahlen.Verteilung;
        var entschieden = v.Dunkelverarbeitung + v.Prueffall;
        var n = Math.Max(entschieden, 1);
        var prueffallanteil = (double)v.Prueffall / n;
        var dunkelanteil = 1 - prueffallanteil;
        Spanne? minuten = bearbeitungssekunden.Count == 0 ? null
            : new(bearbeitungssekunden.Average() / 60, bearbeitungssekunden.Min() / 60, bearbeitungssekunden.Max() / 60);
        Spanne klaerung = new(
            AusnahmequoteVorher.Wert * KlaerungMinuten.Wert / 60 * Stundensatz.Wert,
            AusnahmequoteVorher.Von!.Value * KlaerungMinuten.Von!.Value / 60 * Stundensatz.Von!.Value,
            AusnahmequoteVorher.Bis!.Value * KlaerungMinuten.Bis!.Value / 60 * Stundensatz.Bis!.Value);
        Spanne? personal = minuten is null ? null : new(
            prueffallanteil * minuten.Wert / 60 * Stundensatz.Wert + klaerung.Wert,
            prueffallanteil * minuten.Von!.Value / 60 * Stundensatz.Von!.Value + klaerung.Von!.Value,
            prueffallanteil * minuten.Bis!.Value / 60 * Stundensatz.Bis!.Value + klaerung.Bis!.Value);
        var m = kennzahlen.Messung;
        var dunkelTage = (m.DurchlaufzeitDunkelS ?? 0) / 86_400;
        double Durchlauf(double liegezeit, double pruefminuten) => dunkelanteil * dunkelTage + prueffallanteil * (liegezeit + pruefminuten / 60 / 24);
        Spanne? durchlauf = minuten is null && prueffallanteil > 0 ? null : new(
            Durchlauf(LiegezeitTage.Wert, minuten?.Wert ?? 0),
            Durchlauf(LiegezeitTage.Von!.Value, minuten?.Von ?? 0),
            Durchlauf(LiegezeitTage.Bis!.Value, minuten?.Bis ?? 0));
        return new(
            entschieden, bearbeitungssekunden.Count, minuten, prueffallanteil, personal, klaerung,
            m.GpuSekunden / n * GpuWatt / 1000 / 3600 * StromEuroJeKwh,
            (m.Eingabetokens * CloudEingabeUsdJeMio + m.Ausgabetokens * CloudAusgabeUsdJeMio) / 1_000_000 / n,
            durchlauf);
    }
}

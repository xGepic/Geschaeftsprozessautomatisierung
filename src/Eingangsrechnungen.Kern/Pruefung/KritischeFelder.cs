namespace Eingangsrechnungen.Kern.Pruefung;

/// <summary>Kritische Felder laut Glossar: Sie bestätigt der Bildabgleich, bevor ein Vorgang gebucht wird (ADR 0003).</summary>
public static class KritischeFelder
{
    /// <summary>Die Kopfdaten; dazu kommen Netto- und Steuerbetrag jeder Steuerzeile.</summary>
    /// <remarks>Gebucht werden Kopfdaten und Steuerzeilen. Positionsbeträge zählen nicht: Einen Lesefehler dort fängt die Summenregel.</remarks>
    public static readonly string[] Kopfdaten =
    [
        "/kopfdaten/lieferant/name", "/kopfdaten/ust_idnr", "/kopfdaten/rechnungsnummer", "/kopfdaten/rechnungsdatum",
        "/kopfdaten/bruttobetrag", "/kopfdaten/iban", "/kopfdaten/bestellnummer",
    ];
}

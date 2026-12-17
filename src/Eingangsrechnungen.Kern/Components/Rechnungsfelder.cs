using System.Globalization;
using System.Text.Json.Nodes;

namespace Eingangsrechnungen.Kern.Components;

/// <summary>Felder der Rechnung (schema/rechnung.schema.json) mit Beschriftung, adressiert per JSON-Pointer wie die Regelverstöße.</summary>
public static class Rechnungsfelder
{
    public static readonly (string Zeiger, string Name)[] Kopfdaten =
    [
        ("/kopfdaten/lieferant/name", "Lieferant"),
        ("/kopfdaten/lieferant/anschrift", "Anschrift Lieferant"),
        ("/kopfdaten/ust_idnr", "USt-IdNr."),
        ("/kopfdaten/steuernummer", "Steuernummer"),
        ("/kopfdaten/empfaenger/name", "Empfänger"),
        ("/kopfdaten/empfaenger/anschrift", "Anschrift Empfänger"),
        ("/kopfdaten/empfaenger/uid", "UID Empfänger"),
        ("/kopfdaten/rechnungsnummer", "Rechnungsnummer"),
        ("/kopfdaten/rechnungsdatum", "Rechnungsdatum"),
        ("/kopfdaten/leistungszeitraum/von", "Leistung von"),
        ("/kopfdaten/leistungszeitraum/bis", "Leistung bis"),
        ("/kopfdaten/bestellnummer", "Bestellnummer"),
        ("/kopfdaten/waehrung", "Währung"),
        ("/kopfdaten/bruttobetrag", "Bruttobetrag"),
        ("/kopfdaten/iban", "IBAN"),
        ("/kopfdaten/faelligkeitsdatum", "Fällig am"),
    ];

    public static readonly (string Feld, string Name)[] Steuerzeile =
        [("steuersatz", "Steuersatz %"), ("nettobetrag", "Netto"), ("steuerbetrag", "Steuer")];

    public static readonly (string Feld, string Name)[] Position =
    [
        ("beschreibung", "Beschreibung"), ("menge", "Menge"), ("einheit", "Einheit"),
        ("einzelpreis_netto", "Einzelpreis netto"), ("steuersatz", "Steuersatz %"), ("betrag_netto", "Betrag netto"),
    ];

    public static JsonNode? Wert(JsonNode? wurzel, string zeiger) =>
        zeiger.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Aggregate(wurzel, (knoten, teil) => knoten is JsonArray liste ? liste[int.Parse(teil)] : knoten?[teil]);

    public static string Text(JsonNode? wert) =>
        wert is JsonValue v && v.TryGetValue<string>(out var text) ? text : wert?.ToJsonString() ?? "";

    /// <summary>Felder mit Zahlen laut Schema (Beträge, Sätze, Mengen); alle anderen sind Text oder Datum.</summary>
    // shortcut: von Hand aus schema/rechnung.schema.json abgeschrieben; fehlt hier ein neues Zahlenfeld, weist die Schemaprüfung die Korrektur sichtbar ab. Upgrade: aus dem eingebetteten Schema lesen.
    private static readonly string[] Zahlenfelder = ["bruttobetrag", "steuersatz", "nettobetrag", "steuerbetrag", "menge", "einzelpreis_netto", "betrag_netto"];

    private static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Wert zum Bearbeiten: Zahlen mit Dezimalkomma und ohne Tausenderpunkte.</summary>
    public static string Anzeige(JsonNode? wert) =>
        wert is JsonValue v && v.TryGetValue<decimal>(out var zahl) ? zahl.ToString(Deutsch) : Text(wert);

    /// <summary>Liest eine Eingabe in das Feld am Zeiger: leer wird null, Zahlen mit Komma oder Punkt als Dezimaltrennzeichen.</summary>
    /// <returns>False, wenn ein Zahlenfeld keine Zahl bekommt; die Rechnung bleibt dann unverändert.</returns>
    public static bool Setzen(JsonObject rechnung, string zeiger, string? eingabe)
    {
        var teile = zeiger.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var feld = teile[^1];
        JsonNode? wert = null;
        eingabe = eingabe?.Trim();
        if (string.IsNullOrEmpty(eingabe)) { }
        // Tausenderpunkte sind nicht erlaubt: „1.234“ wäre sonst je nach Leser 1234 oder 1,234.
        else if (Zahlenfelder.Contains(feld))
        {
            if (!decimal.TryParse(eingabe.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var zahl))
                return false;
            wert = zahl;
        }
        else wert = eingabe;
        Wert(rechnung, "/" + string.Join('/', teile[..^1]))![feld] = wert;
        return true;
    }

    /// <summary>Eine leere Position, wie das Schema sie verlangt: alle Felder vorhanden, noch ohne Wert.</summary>
    public static JsonObject NeuePosition() => new(Position.Select(s => KeyValuePair.Create(s.Feld, (JsonNode?)null)));
}

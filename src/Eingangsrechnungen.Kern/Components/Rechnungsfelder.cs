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
}

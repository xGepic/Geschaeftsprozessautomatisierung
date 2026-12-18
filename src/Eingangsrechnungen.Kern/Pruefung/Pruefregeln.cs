using System.Globalization;
using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.Zielsystem;

namespace Eingangsrechnungen.Kern.Pruefung;

/// <summary>Eine Prüfregel: Kennung (wie in der Ground Truth des Generators), Art und die betroffenen Felder (JSON-Pointer ins Rechnungsschema).</summary>
public sealed record Regel(string Kennung, string Art, string[] Felder, bool Betrugsverdacht = false)
{
    public const string Fachlich = "fachlich";
    public const string Auslesebedingt = "auslesebedingt";

    /// <summary>Verstoß mit Meldung; <paramref name="felder"/> grenzt die betroffenen Felder ein, wo der Fall sie genauer kennt.</summary>
    public Verstoss Verletzt(string meldung, IEnumerable<string>? felder = null) =>
        new(Kennung, Art, felder?.ToArray() ?? Felder, meldung, Betrugsverdacht);
}

/// <summary>Ein verletzter Regelfall mit verständlicher Meldung; er macht den Vorgang zum Prüffall.</summary>
public sealed record Verstoss(string Kennung, string Art, string[] Felder, string Meldung, bool Betrugsverdacht)
{
    /// <summary>Ein Verstoß an /kopfdaten/steuern betrifft auch jede Steuerzeile darunter.</summary>
    public bool Betrifft(string zeiger) => Felder.Any(f => zeiger == f || zeiger.StartsWith(f + "/", StringComparison.Ordinal));
}

public static class Regeln
{
    public static readonly Regel Summe = new("summe", Regel.Auslesebedingt, ["/positionen", "/kopfdaten/steuern", "/kopfdaten/bruttobetrag"]);
    public static readonly Regel Steuersatz = new("steuersatz", Regel.Auslesebedingt, ["/kopfdaten/steuern", "/positionen"]);
    public static readonly Regel Pflichtangaben = new("pflichtangaben", Regel.Auslesebedingt, ["/kopfdaten"]);
    public static readonly Regel IbanFormat = new("iban_format", Regel.Auslesebedingt, ["/kopfdaten/iban"]);
    public static readonly Regel UstIdnrFormat = new("ust_idnr_format", Regel.Auslesebedingt, ["/kopfdaten/ust_idnr", "/kopfdaten/empfaenger/uid"]);
    public static readonly Regel DatumFormat = new("datum_format", Regel.Auslesebedingt, ["/kopfdaten/rechnungsdatum"]);
    public static readonly Regel DatumPlausibel = new("datum_plausibel", Regel.Auslesebedingt, ["/kopfdaten/rechnungsdatum"]);
    // Ein kritisches Feld steht nicht im abgeschriebenen Text des Prüfmodells (ADR 0003). Die Ground Truth führt das nicht als Verstoß.
    public static readonly Regel NichtImBildBestaetigt = new("nicht_im_bild_bestaetigt", Regel.Auslesebedingt, []);
    // Ein Formatfehler macht die Datei umsatzsteuerlich zu einer sonstigen Rechnung; erneutes Auslesen hilft nicht, daher fachlich.
    public static readonly Regel ERechnungUngueltig = new("e_rechnung_ungueltig", Regel.Fachlich, []);

    public static readonly Regel LieferantUnbekannt = new("lieferant_unbekannt", Regel.Fachlich, ["/kopfdaten/lieferant/name"]);
    public static readonly Regel UstIdnrAbweichend = new("ust_idnr_abweichend", Regel.Fachlich, ["/kopfdaten/ust_idnr"]);
    public static readonly Regel IbanAbweichend = new("iban_abweichend", Regel.Fachlich, ["/kopfdaten/iban"], Betrugsverdacht: true);
    public static readonly Regel BestellnummerFehlt = new("bestellnummer_fehlt", Regel.Fachlich, ["/kopfdaten/bestellnummer"]);
    public static readonly Regel Bestellabweichung = new("bestellabweichung", Regel.Fachlich, ["/kopfdaten/bestellnummer", "/kopfdaten/steuern"]);
    public static readonly Regel Dublette = new("dublette", Regel.Fachlich, ["/kopfdaten/lieferant/name", "/kopfdaten/rechnungsnummer"]);

    // Nicht buchbare Dokumenttypen: immer Prüffall, daher fachlich. Die Ground Truth führt sie nicht als Verstöße.
    public static readonly Regel Mahnung = new("mahnung", Regel.Fachlich, ["/dokumenttyp", "/kopfdaten/lieferant/name", "/kopfdaten/rechnungsnummer"]);
    public static readonly Regel KeinRechnungsdokument = new("kein_rechnungsdokument", Regel.Fachlich, ["/dokumenttyp"]);
}

/// <summary>Fachliche Prüfregeln: Abgleich der ausgelesenen Rechnung mit den Stammdaten des Zielsystems.</summary>
public sealed class FachlichePruefung(IZielsystem zielsystem)
{
    private static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-DE");

    /// <param name="kontext">Idempotenz-Key (die eigene Buchung ist keine Dublette) und Mandant der Buchungsabfrage.</param>
    public async Task<List<Verstoss>> PruefenAsync(JsonObject rechnung, Pruefkontext kontext, CancellationToken ct)
    {
        var kopf = rechnung["kopfdaten"];
        var name = Text(kopf?["lieferant"]?["name"]);
        var lieferant = (await zielsystem.LieferantenAsync(ct)).FirstOrDefault(l => Gleich(l.Name, name));
        if (lieferant is null)
            return [Regeln.LieferantUnbekannt.Verletzt($"Der Lieferant „{name}“ ist in den Stammdaten nicht bekannt.")];

        var verstoesse = new List<Verstoss>();
        // Fehlende oder formal ungültige Werte sind Auslesefehler (auslesebedingt), kein Stammdatenabgleich.
        if (Text(kopf?["ust_idnr"]) is { } ustIdnr && Formate.UstIdnrGueltig(ustIdnr) && !Gleich(ustIdnr, lieferant.UstIdnr))
            verstoesse.Add(Regeln.UstIdnrAbweichend.Verletzt(
                $"Die USt-IdNr. {ustIdnr} weicht von der hinterlegten {lieferant.UstIdnr ?? "(keine)"} ab."));
        if (Text(kopf?["iban"]) is { } iban && Formate.IbanGueltig(iban) && !Gleich(iban, lieferant.Iban))
            verstoesse.Add(Regeln.IbanAbweichend.Verletzt(
                $"Die IBAN {iban} weicht von der hinterlegten {lieferant.Iban ?? "(keine)"} ab. Verdacht auf Zahlungsumleitung."));
        if (Text(kopf?["bestellnummer"]) is not { } bestellnummer)
            verstoesse.Add(Regeln.BestellnummerFehlt.Verletzt(
                "Die Eingangsrechnung nennt keine Bestellnummer; ohne Bestellbezug braucht sie eine Freigabe."));
        // Ohne lesbaren Nettobetrag kein Betragsabgleich: Das ist ein Auslesefehler, kein fachlicher Verstoß.
        else if (Netto(kopf) is { } netto
                 && Bestellabgleich(bestellnummer, netto, lieferant, await zielsystem.BestellungenAsync(ct)) is { } meldung)
            verstoesse.Add(Regeln.Bestellabweichung.Verletzt(meldung));
        // Das Zielsystem vergleicht den Lieferantennamen wie Gleich (ohne Leerraum und Groß-/Kleinschreibung).
        if (Text(kopf?["rechnungsnummer"]) is { } nummer && await zielsystem.IstGebuchtAsync(name!, nummer, kontext.IdempotenzKey, kontext.Mandant, ct))
            verstoesse.Add(Regeln.Dublette.Verletzt(
                $"Die Rechnungsnummer {nummer} von {lieferant.Name} ist im Zielsystem bereits gebucht."));
        return verstoesse;
    }

    /// <summary>Eine Mahnung wird nie gebucht; der Grund sagt, ob die gemahnte Rechnung (Lieferant plus Rechnungsnummer) schon gebucht ist.</summary>
    public async Task<Verstoss> MahnungPruefenAsync(JsonObject mahnung, Pruefkontext kontext, CancellationToken ct)
    {
        var kopf = mahnung["kopfdaten"];
        if (Text(kopf?["lieferant"]?["name"]) is not { } name || Text(kopf?["rechnungsnummer"]) is not { } nummer)
            return Regeln.Mahnung.Verletzt(
                "Mahnung: Ob die gemahnte Rechnung gebucht ist, lässt sich nicht feststellen, weil Lieferant oder Rechnungsnummer fehlen.");
        return await zielsystem.IstGebuchtAsync(name, nummer, idempotenzKey: null, kontext.Mandant, ct)
            ? Regeln.Mahnung.Verletzt($"Mahnung zur Rechnung {nummer} von {name}: Die gemahnte Rechnung ist bereits gebucht. Zahlungsstand klären, nicht erneut buchen.")
            : Regeln.Mahnung.Verletzt($"Mahnung zur Rechnung {nummer} von {name}: Die gemahnte Rechnung ist nicht gebucht. Klären, ob sie eingegangen ist.");
    }

    /// <summary>2-Way-Match: Die Bestellung existiert, gehört zum Lieferanten, und der Nettobetrag weicht höchstens 2 % oder 5 € ab (der kleinere Wert zählt).</summary>
    private static string? Bestellabgleich(string nummer, decimal netto, Lieferant lieferant, IReadOnlyList<Bestellung> bestellungen)
    {
        var bestellung = bestellungen.FirstOrDefault(b => Gleich(b.Nummer, nummer));
        if (bestellung is null)
            return $"Die Bestellung {nummer} gibt es im Zielsystem nicht.";
        if (bestellung.LieferantId != lieferant.Id)
            return $"Die Bestellung {nummer} gehört nicht zum Lieferanten {lieferant.Name}.";
        var toleranz = Math.Min(bestellung.Betrag * 0.02m, 5m);
        var abweichung = netto - bestellung.Betrag;
        return Math.Abs(abweichung) > toleranz
            ? string.Create(Deutsch, $"Der Nettobetrag {netto:N2} € weicht um {abweichung:+0.00;-0.00} € von der Bestellung {nummer} ({bestellung.Betrag:N2} €) ab; erlaubt sind {toleranz:N2} €.")
            : null;
    }

    /// <summary>Summe der Nettobeträge je Steuersatz; null, wenn es keine Steuerzeilen gibt oder ein Betrag fehlt.</summary>
    private static decimal? Netto(JsonNode? kopf)
    {
        if (kopf?["steuern"] is not JsonArray { Count: > 0 } steuern) return null;
        var summe = 0m;
        foreach (var zeile in steuern)
        {
            if (zeile?["nettobetrag"] is not JsonValue wert || !wert.TryGetValue<decimal>(out var netto)) return null;
            summe += netto;
        }
        return summe;
    }

    private static string? Text(JsonNode? knoten) =>
        knoten is JsonValue wert && wert.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text : null;

    /// <summary>Vergleich ohne Groß-/Kleinschreibung und Leerraum: Ausgelesene Werte tragen oft andere Abstände.</summary>
    private static bool Gleich(string? a, string? b) => a is not null && b is not null && Formate.Kompakt(a) == Formate.Kompakt(b);
}

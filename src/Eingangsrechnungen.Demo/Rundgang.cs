using System.Globalization;
using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Vorgaenge;

namespace Eingangsrechnungen.Demo;

/// <summary>Ein Fall des Rundgangs: ein echter Vorgang aus der Datenbank.</summary>
/// <param name="Versuch">Statt des Vorgangs selbst: Rechnungsnummer verfälschen und den Bildabgleich über die gespeicherte Abschrift erneut laufen lassen (wie Ticket 28).</param>
public sealed record Fall(string Id, Guid Vorgang, bool Versuch = false);

public static class Rundgang
{
    /// Messlauf „V6 Dokumenttyp, neuer Datensatz, Testteil“ vom 23.12.2026, auf dem die Zahlen im README stehen (Ticket 29).
    public static readonly Guid Messlauf = Guid.Parse("01a2a05e-149b-7102-831f-e6f9ea798a79");

    // shortcut: Vorgangs-IDs dieser einen Datenbank; in einer anderen Installation per Hand neu wählen.
    public static readonly Fall[] Faelle =
    [
        new("e-rechnung", Guid.Parse("01a29818-c612-7c51-9a64-9918b82eff5d")),  // KoSIT 01.01a, Fast Path, einzeln hochgeladen
        new("gebucht", Guid.Parse("01a2a05e-15d5-7ff8-a0f6-59634920f56f")),     // doc-0221, digital
        new("scan", Guid.Parse("01a2a05e-17f4-729d-9950-a50bc2de5711")),        // doc-0351, Scan stark
        new("summe", Guid.Parse("01a2a05e-1775-7285-94e1-30742399c052")),       // doc-0321
        new("lieferant", Guid.Parse("01a2a05e-1bd7-753f-bdb1-25441334d0e6")),   // doc-0566
        new("dublette", Guid.Parse("01a283de-ec3e-7892-aa63-051a12a89d8d")),    // unscharf.png, Dublette von scharf.png
        new("faelschung", Guid.Parse("01a2a05e-15d5-7ff8-a0f6-59634920f56f"), Versuch: true),  // doc-0221 mit verfälschter Nummer
        new("mahnung", Guid.Parse("01a2a05e-1789-7036-8914-c855636338c4")),     // doc-0326, als Mahnung erkannt
    ];

    /// Verfälschungen, wie sie beim Lesen passieren. Null, wo eine nicht möglich ist.
    private static readonly (string Art, string Feld, Func<string, string?> Faelschen)[] Faelschungen =
    [
        ("Nummer: zwei Ziffern vertauscht", "rechnungsnummer", s => { try { return ZiffernVertauschen(s); } catch (ArgumentException) { return null; } }),
        ("Nummer: eine Ziffer falsch", "rechnungsnummer", s => s.LastIndexOfAny([.. "0123456789"]) is >= 0 and var i ? $"{s[..i]}{(s[i] - '0' + 3) % 10}{s[(i + 1)..]}" : null),
        ("Datum: 1 Tag später", "rechnungsdatum", s => Iso(Datum(s).AddDays(1))),
        ("Datum: 5 Tage früher", "rechnungsdatum", s => Iso(Datum(s).AddDays(-5))),
        ("Datum: Tag und Monat vertauscht", "rechnungsdatum", s => Datum(s) is { Day: <= 12 } d && d.Day != d.Month ? Iso(new(d.Year, d.Day, d.Month)) : null),
    ];

    private static DateOnly Datum(string s) => DateOnly.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public sealed record Versuchsergebnis(string Art, int Erkannt, int Verfaelscht, List<string> Uebersehen);

    /// <summary>Ticket 28 über alle Vorgänge mit Abschrift: Wie viele verfälschte Rechnungsnummern und -daten bemerkt der Bildabgleich?</summary>
    public static (List<Versuchsergebnis> Arten, int Fehlalarme) AlleVerfaelschen(IReadOnlyList<(Vorgang Vorgang, List<Streifen> Streifen)> vorgaenge)
    {
        static bool Bestaetigt(Vorgang v, JsonObject rechnung, List<Streifen> streifen, string zeiger) =>
            Bildabgleich.Abgleichen(rechnung, streifen, v.AusXml()).Any(f => f.Feld == zeiger && f.Bestaetigt);

        var arten = new List<Versuchsergebnis>();
        foreach (var (art, feld, faelschen) in Faelschungen)
        {
            var (zeiger, erkannt, verfaelscht, uebersehen) = ("/kopfdaten/" + feld, 0, 0, new List<string>());
            foreach (var (v, streifen) in vorgaenge)
            {
                // Nur Felder, die richtig gelesen bestätigt sind: Sonst wäre die Rechnung schon ohne Verfälschung ein Prüffall.
                if (!Bestaetigt(v, v.Rechnung(), streifen, zeiger) || v.AusXml().Contains(zeiger)) continue;
                var richtig = (string)v.Rechnung()["kopfdaten"]![feld]!;
                if (faelschen(richtig) is not { } falsch) continue;
                var rechnung = v.Rechnung().DeepClone().AsObject();
                rechnung["kopfdaten"]![feld] = falsch;
                verfaelscht++;
                if (Bestaetigt(v, rechnung, streifen, zeiger)) uebersehen.Add($"{v.Dateiname}: {richtig} → {falsch}");
                else erkannt++;
            }
            arten.Add(new(art, erkannt, verfaelscht, uebersehen));
        }
        return (arten, vorgaenge.Sum(x => Bildabgleich.Abgleichen(x.Vorgang.Rechnung(), x.Streifen, x.Vorgang.AusXml()).Count(f => !f.Bestaetigt)));
    }

    /// <summary>Die gespeicherte Abschrift des Prüfmodells aus dem Ereignis „Abgeglichen“, sonst null.</summary>
    public static List<Streifen>? Abschrift(JsonObject? abgeglichen) => abgeglichen?["streifen"]?.AsArray()
        .Select(s => new Streifen((int)s!["seite"]!, (double)s["oben"]!, (double)s["unten"]!, (string?)s["text"] ?? "")).ToList();

    /// <summary>Vertauscht die letzten zwei benachbarten, verschiedenen Ziffern: RE-0147 wird RE-0174.</summary>
    public static string ZiffernVertauschen(string wert)
    {
        var z = wert.ToCharArray();
        for (var i = z.Length - 1; i > 0; i--)
            if (char.IsAsciiDigit(z[i]) && char.IsAsciiDigit(z[i - 1]) && z[i] != z[i - 1])
            {
                (z[i], z[i - 1]) = (z[i - 1], z[i]);
                return new string(z);
            }
        throw new ArgumentException($"„{wert}“ hat keine zwei verschiedenen benachbarten Ziffern");
    }

    /// <summary>Der Versuch aus Ticket 28 an einem Vorgang: Wird die verfälschte Rechnungsnummer im Bild nicht bestätigt?</summary>
    public static JsonObject Verfaelschen(Vorgang vorgang, IReadOnlyList<Streifen> streifen)
    {
        const string feld = "/kopfdaten/rechnungsnummer";
        var richtig = (string)vorgang.Rechnung()["kopfdaten"]!["rechnungsnummer"]!;
        var verfaelscht = ZiffernVertauschen(richtig);
        var rechnung = vorgang.Rechnung().DeepClone().AsObject();
        rechnung["kopfdaten"]!["rechnungsnummer"] = verfaelscht;
        var vorher = Bildabgleich.Abgleichen(vorgang.Rechnung(), streifen, vorgang.AusXml()).Single(f => f.Feld == feld);
        var nachher = Bildabgleich.Abgleichen(rechnung, streifen, vorgang.AusXml()).Single(f => f.Feld == feld);
        // Die Seite erzählt „bestätigt, dann erkannt“; stimmt das nicht mehr, darf sie nicht erscheinen.
        if (!vorher.Bestaetigt || nachher.Bestaetigt)
            throw new InvalidOperationException($"Versuch an {vorgang.Dateiname}: vorher bestätigt {vorher.Bestaetigt}, verfälscht bestätigt {nachher.Bestaetigt}");
        return new JsonObject { ["feld"] = feld, ["richtig"] = richtig, ["verfaelscht"] = verfaelscht, ["zeile"] = vorher.Zeile };
    }
}

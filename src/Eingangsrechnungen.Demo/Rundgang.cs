using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Vorgaenge;

namespace Eingangsrechnungen.Demo;

/// <summary>Ein Fall des Rundgangs: ein echter Vorgang aus der Datenbank.</summary>
/// <param name="Versuch">Statt des Vorgangs selbst: Rechnungsnummer verfälschen und den Bildabgleich über die gespeicherte Abschrift erneut laufen lassen (wie Ticket 28).</param>
public sealed record Fall(string Id, Guid Vorgang, bool Versuch = false);

public static class Rundgang
{
    /// Messlauf „Prompt V5 + Feldlänge Testteil“, auf dem die Zahlen im README stehen (Ticket 27).
    public static readonly Guid Messlauf = Guid.Parse("01a289cc-cb90-7256-9a5f-698ef057f3b5");

    // shortcut: Vorgangs-IDs dieser einen Datenbank; in einer anderen Installation per Hand neu wählen.
    public static readonly Fall[] Faelle =
    [
        new("e-rechnung", Guid.Parse("01a29818-c612-7c51-9a64-9918b82eff5d")),  // KoSIT 01.01a, Fast Path, einzeln hochgeladen
        new("gebucht", Guid.Parse("01a289cc-cce0-7c37-90a6-00be3e513c55")),     // doc-0221, digital
        new("scan", Guid.Parse("01a289cc-cf12-74aa-be24-363f7c3f6041")),        // doc-0351, Scan stark
        new("summe", Guid.Parse("01a289cc-ce92-7b5b-9f68-e878c47938b5")),       // doc-0321
        new("lieferant", Guid.Parse("01a289cc-d2fc-7cbc-83ec-39edbf96d789")),   // doc-0566
        new("dublette", Guid.Parse("01a283de-ec3e-7892-aa63-051a12a89d8d")),    // unscharf.png, Dublette von scharf.png
        new("faelschung", Guid.Parse("01a289cc-cce0-7c37-90a6-00be3e513c55"), Versuch: true),  // doc-0221 mit verfälschter Nummer
        new("mahnung", Guid.Parse("01a289cc-cea8-7f7b-8f76-daab397157ed")),     // doc-0326, im Lauf als Rechnung gelesen
    ];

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

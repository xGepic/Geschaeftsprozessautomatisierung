using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Vorgaenge;

namespace Eingangsrechnungen.Demo;

/// <summary>Ein Fall des Rundgangs: ein echter Vorgang aus der Datenbank.</summary>
/// <param name="Versuch">Statt des Vorgangs selbst: Rechnungsnummer verfälschen und den Bildabgleich über die gespeicherte Abschrift erneut laufen lassen (wie Ticket 28).</param>
public sealed record Fall(string Id, Guid Vorgang, bool Versuch = false);

public static class Rundgang
{
    /// Messlauf „V6 Dokumenttyp, Testteil“, auf dem die Zahlen im README stehen (Ticket 29).
    public static readonly Guid Messlauf = Guid.Parse("01a2991e-76f5-71ca-8a5e-b0100c058e80");

    // shortcut: Vorgangs-IDs dieser einen Datenbank; in einer anderen Installation per Hand neu wählen.
    public static readonly Fall[] Faelle =
    [
        new("e-rechnung", Guid.Parse("01a29818-c612-7c51-9a64-9918b82eff5d")),  // KoSIT 01.01a, Fast Path, einzeln hochgeladen
        new("gebucht", Guid.Parse("01a2991e-778a-756a-9949-58aa72a1c223")),     // doc-0221, digital
        new("scan", Guid.Parse("01a2991e-7a4d-7a93-a5c4-22fa635b6987")),        // doc-0351, Scan stark
        new("summe", Guid.Parse("01a2991e-799f-7b8d-b49b-802dae5a7e71")),       // doc-0321
        new("lieferant", Guid.Parse("01a2991e-7e03-7cff-a26a-d9fb2a717ccf")),   // doc-0566
        new("dublette", Guid.Parse("01a283de-ec3e-7892-aa63-051a12a89d8d")),    // unscharf.png, Dublette von scharf.png
        new("faelschung", Guid.Parse("01a2991e-778a-756a-9949-58aa72a1c223"), Versuch: true),  // doc-0221 mit verfälschter Nummer
        new("mahnung", Guid.Parse("01a2991e-79b2-7dbd-809f-9deb25a78364")),     // doc-0326, als Mahnung erkannt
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

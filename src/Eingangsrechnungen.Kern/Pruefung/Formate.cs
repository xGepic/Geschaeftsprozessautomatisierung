using System.Numerics;
using System.Text.RegularExpressions;

namespace Eingangsrechnungen.Kern.Pruefung;

/// <summary>Formatprüfungen für ausgelesene Werte: IBAN-Prüfziffer und Aufbau der USt-IdNr.</summary>
public static partial class Formate
{
    /// <summary>Ohne Leerraum, Großbuchstaben.</summary>
    public static string Kompakt(string wert) => string.Concat(wert.Where(z => !char.IsWhiteSpace(z))).ToUpperInvariant();

    /// <summary>IBAN nach ISO 13616: Aufbau, Länge für DE (22) und AT (20), Prüfziffer mod 97.</summary>
    public static bool IbanGueltig(string iban)
    {
        var i = Kompakt(iban);
        if (!IbanAufbau().IsMatch(i)) return false;
        if ((i.StartsWith("DE") && i.Length != 22) || (i.StartsWith("AT") && i.Length != 20)) return false;
        var ziffern = string.Concat((i[4..] + i[..4]).Select(z => char.IsDigit(z) ? z.ToString() : (z - 'A' + 10).ToString()));
        return BigInteger.Parse(ziffern) % 97 == 1;
    }

    /// <summary>USt-IdNr.: DE und AT mit Prüfziffer (DE: ISO 7064 MOD 11,10; AT: Verfahren des BMF), andere Länder nur grob.</summary>
    public static bool UstIdnrGueltig(string ustIdnr)
    {
        var u = Kompakt(ustIdnr);
        if (u.StartsWith("DE")) return DeAufbau().IsMatch(u) && DePruefziffer(u);
        if (u.StartsWith("AT")) return AtAufbau().IsMatch(u) && AtPruefziffer(u);
        // shortcut: Länder außer DE/AT nur nach grobem Aufbau, ohne Prüfziffer; bei Lieferanten aus weiteren Ländern ergänzen.
        return AndereAufbau().IsMatch(u);
    }

    private static bool DePruefziffer(string u)
    {
        var produkt = 10;
        foreach (var z in u[2..10])
        {
            var summe = (z - '0' + produkt) % 10;
            produkt = 2 * (summe == 0 ? 10 : summe) % 11;
        }
        return (11 - produkt) % 10 == u[10] - '0';
    }

    private static bool AtPruefziffer(string u)
    {
        var z = u[3..].Select(c => c - '0').ToArray();
        static int Quersumme(int x) => x / 10 + x % 10;
        var s = z[0] + Quersumme(2 * z[1]) + z[2] + Quersumme(2 * z[3]) + z[4] + Quersumme(2 * z[5]) + z[6];
        return (96 - s) % 10 == z[7];
    }

    [GeneratedRegex("^[A-Z]{2}[0-9]{2}[A-Z0-9]{11,30}$")] private static partial Regex IbanAufbau();
    [GeneratedRegex("^DE[0-9]{9}$")] private static partial Regex DeAufbau();
    [GeneratedRegex("^ATU[0-9]{8}$")] private static partial Regex AtAufbau();
    [GeneratedRegex("^[A-Z]{2}[0-9A-Z+*]{2,12}$")] private static partial Regex AndereAufbau();
}

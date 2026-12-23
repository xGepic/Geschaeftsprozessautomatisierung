using System.Text.Json.Nodes;
using Eingangsrechnungen.Demo;
using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Vorgaenge;

namespace Eingangsrechnungen.Tests;

/// <summary>Der Versuch im statischen Rundgang: verfälschte Rechnungsnummer gegen die gespeicherte Abschrift.</summary>
public sealed class RundgangTests
{
    [Theory]
    [InlineData("RE-0147", "RE-0174")]
    [InlineData("R202600111", "R202601011")]
    public void Die_letzten_zwei_verschiedenen_Ziffern_werden_vertauscht(string richtig, string verfaelscht) =>
        Assert.Equal(verfaelscht, Rundgang.ZiffernVertauschen(richtig));

    [Fact]
    public void Ohne_zwei_verschiedene_Ziffern_gibt_es_nichts_zu_vertauschen() =>
        Assert.Throws<ArgumentException>(() => Rundgang.ZiffernVertauschen("RE-1111"));

    [Fact]
    public void Die_verfaelschte_Nummer_steht_nicht_in_der_Abschrift()
    {
        var rechnung = ExtraktionsAttrappe.Rechnung("RE-0147");
        var vorgang = Vorgang.Eingehen("hash", "rechnung.pdf", "application/pdf");
        vorgang.Ausgelesen(new JsonObject { ["rechnung"] = rechnung.DeepClone() }.ToJsonString());

        var versuch = Rundgang.Verfaelschen(vorgang, [new Streifen(1, 0, 1, ExtraktionsAttrappe.Gedruckt(rechnung))]);

        Assert.Equal("RE-0174", (string)versuch["verfaelscht"]!);
    }

    [Fact]
    public void Steht_auch_die_richtige_Nummer_nicht_im_Bild_bricht_der_Versuch_ab()
    {
        var vorgang = Vorgang.Eingehen("hash", "rechnung.pdf", "application/pdf");
        vorgang.Ausgelesen(new JsonObject { ["rechnung"] = ExtraktionsAttrappe.Rechnung("RE-0147") }.ToJsonString());

        Assert.Throws<InvalidOperationException>(() => Rundgang.Verfaelschen(vorgang, [new Streifen(1, 0, 1, "unleserlich")]));
    }

    [Fact]
    public void Der_Versuch_ueber_alle_Vorgaenge_zaehlt_erkannte_und_uebersehene_Verfaelschungen()
    {
        var rechnung = ExtraktionsAttrappe.Rechnung("RE-0147");
        var datum = DateOnly.ParseExact((string)rechnung["kopfdaten"]!["rechnungsdatum"]!, "yyyy-MM-dd");
        var vorgang = Vorgang.Eingehen("hash", "rechnung.pdf", "application/pdf");
        vorgang.Ausgelesen(new JsonObject { ["rechnung"] = rechnung.DeepClone() }.ToJsonString());
        // Fünf Tage früher steht als anderes Datum auf derselben Rechnung: Diese Verfälschung kann der Abgleich nicht bemerken.
        var abschrift = new Streifen(1, 0, 1, $"{ExtraktionsAttrappe.Gedruckt(rechnung)} Leistungsdatum {datum.AddDays(-5):dd.MM.yyyy} Ende");

        var (arten, fehlalarme) = Rundgang.AlleVerfaelschen([(vorgang, [abschrift]), (vorgang, [new Streifen(1, 0, 1, "unleserlich")])]);

        Assert.Equal([1, 1, 1, 0], arten.Take(4).Select(a => a.Erkannt));
        Assert.All(arten.Take(4), a => Assert.Equal(1, a.Verfaelscht)); // die unleserliche Abschrift bestätigt nichts und zählt nicht mit
        Assert.Contains("rechnung.pdf", Assert.Single(arten[3].Uebersehen));
        Assert.True(fehlalarme > 0);
    }
}

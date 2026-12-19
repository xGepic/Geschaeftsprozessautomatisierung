#:project ../src/Eingangsrechnungen.Kern/Eingangsrechnungen.Kern.csproj
#:property NoWarn=NU1605
// Ticket 28: Erkennt der Bildabgleich verfälschte Rechnungsnummern und -daten? Nutzt die gespeicherten Abschriften eines Laufs.
// Aufruf: $env:SQLPW = <sa-Passwort>; dotnet run spike/bildabgleich_erkennung.cs -- <Lauf-Id> <SQL-Port des Containers>
using System.Globalization;
using System.Text.Json.Nodes;
using Eingangsrechnungen.Kern.Pruefung;
using Microsoft.Data.SqlClient;

var lauf = args[0];
var verbindung = $"Server=127.0.0.1,{args[1]};Database=kern;User Id=sa;Password={Environment.GetEnvironmentVariable("SQLPW")};TrustServerCertificate=true";
await using var db = new SqlConnection(verbindung);
await db.OpenAsync();
var cmd = new SqlCommand("""
    SELECT v.Id, v.Extraktion, e.Daten, d.DokumentId FROM Vorgaenge v
    JOIN Laufdokumente d ON d.VorgangId = v.Id
    CROSS APPLY (SELECT TOP 1 Daten FROM Vorgangsereignis WHERE VorgangId = v.Id AND Art = 'Abgeglichen' ORDER BY Zeitpunkt DESC) e
    WHERE v.LaufId = @lauf
    """, db);
cmd.Parameters.AddWithValue("@lauf", Guid.Parse(lauf));
var faelle = new List<(string Dok, JsonObject Rechnung, List<Streifen> Streifen, string[] AusXml)>();
await using (var r = await cmd.ExecuteReaderAsync())
    while (await r.ReadAsync())
    {
        var ergebnis = JsonNode.Parse(r.GetString(1))!.AsObject();
        var abgleich = JsonNode.Parse(r.GetString(2))!.AsObject();
        List<Streifen> streifen = [.. abgleich["streifen"]!.AsArray().Select(s => new Streifen((int)s!["seite"]!, (double)s["oben"]!, (double)s["unten"]!, (string?)s["text"] ?? ""))];
        string[] ausXml = [.. (ergebnis["aus_xml"]?.AsArray() ?? []).Select(z => (string)z!)];
        faelle.Add((r.GetString(3), ergebnis["rechnung"]!.AsObject(), streifen, ausXml));
    }

bool Bestaetigt(JsonObject rechnung, List<Streifen> streifen, string[] ausXml, string feld) =>
    Bildabgleich.Abgleichen(rechnung, streifen, ausXml).Single(f => f.Feld == feld).Bestaetigt;

// Verfälschungen, wie sie beim Lesen passieren: Ziffern vertauscht, eine Ziffer falsch, Datum um Tage verschoben, Tag und Monat vertauscht.
static string? Vertauscht(string s)
{
    for (var i = s.Length - 2; i >= 0; i--)
        if (char.IsDigit(s[i]) && char.IsDigit(s[i + 1]) && s[i] != s[i + 1])
            return s[..i] + s[i + 1] + s[i] + s[(i + 2)..];
    return null;
}
static string? ZifferFalsch(string s)
{
    var i = s.LastIndexOfAny("0123456789".ToCharArray());
    return i < 0 ? null : s[..i] + (char)('0' + (s[i] - '0' + 3) % 10) + s[(i + 1)..];
}
static DateOnly Datum(string s) => DateOnly.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture);
static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

var arten = new (string Name, string Feld, Func<string, string?> Faelschen)[]
{
    ("Nummer: Ziffern vertauscht", "/kopfdaten/rechnungsnummer", Vertauscht),
    ("Nummer: eine Ziffer falsch", "/kopfdaten/rechnungsnummer", ZifferFalsch),
    ("Datum: +1 Tag", "/kopfdaten/rechnungsdatum", s => Iso(Datum(s).AddDays(1))),
    ("Datum: -5 Tage", "/kopfdaten/rechnungsdatum", s => Iso(Datum(s).AddDays(-5))),
    ("Datum: Tag und Monat vertauscht", "/kopfdaten/rechnungsdatum", s =>
        Datum(s) is var d && d.Day <= 12 && d.Day != d.Month ? Iso(new DateOnly(d.Year, d.Day, d.Month)) : null),
};

var grundlage = faelle.Where(f => f.Rechnung["kopfdaten"]?["rechnungsnummer"] is not null && f.Rechnung["kopfdaten"]?["rechnungsdatum"] is not null).ToList();
var fehlalarme = grundlage.Sum(f => Bildabgleich.Abgleichen(f.Rechnung, f.Streifen, f.AusXml).Count(x => !x.Bestaetigt));
Console.WriteLine($"Vorgänge mit Abschrift: {faelle.Count}, davon mit Nummer und Datum: {grundlage.Count}; unverfälscht nicht bestätigte Felder: {fehlalarme}");

foreach (var (name, feld, faelschen) in arten)
{
    int versuche = 0, erkannt = 0;
    var uebersehen = new List<string>();
    foreach (var f in grundlage)
    {
        if (f.AusXml.Contains(feld)) continue;
        var teile = feld.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var original = (string)f.Rechnung[teile[0]]![teile[1]]!;
        if (!Bestaetigt(f.Rechnung, f.Streifen, f.AusXml, feld)) continue;  // nur Felder, die unverfälscht bestätigt sind
        if (faelschen(original) is not { } falsch || falsch == original) continue;
        var kopie = f.Rechnung.DeepClone().AsObject();
        kopie[teile[0]]![teile[1]] = falsch;
        versuche++;
        if (!Bestaetigt(kopie, f.Streifen, f.AusXml, feld)) erkannt++;
        else uebersehen.Add($"{f.Dok}: {original} → {falsch}");
    }
    Console.WriteLine($"{name}: {erkannt} von {versuche} erkannt" + (uebersehen.Count > 0 ? $"; übersehen: {string.Join("; ", uebersehen)}" : ""));
}

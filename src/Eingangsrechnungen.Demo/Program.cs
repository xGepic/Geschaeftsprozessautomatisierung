using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Eingangsrechnungen.Demo;
using Eingangsrechnungen.Kern.Components;
using Eingangsrechnungen.Kern.Evaluation;
using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Vorgaenge;
using Microsoft.EntityFrameworkCore;

// Statischer Rundgang für eine Webseite ohne Server: die Fälle aus Rundgang.Faelle und die Kennzahlen des Messlaufs.
// Liest nur aus der Datenbank. Aus der Repo-Wurzel, mit laufendem SQL-Server-Container:
//   dotnet run --project src/Eingangsrechnungen.Demo -- --db "Server=127.0.0.1,<port>;Database=kern;User Id=sa;Password=<…>;TrustServerCertificate=true" [--ausgabe demo]
// Die Seitenbilder rendert der Extraktionsdienst (uv), wie in der Prüfoberfläche.
var opt = args.Chunk(2).ToDictionary(p => p[0].TrimStart('-'), p => p[1]);
var ausgabe = opt.GetValueOrDefault("ausgabe", "demo");
var daten = opt.GetValueOrDefault("daten", "daten");
var db = new KernDb(new DbContextOptionsBuilder<KernDb>()
    .UseSqlServer(opt.GetValueOrDefault("db") ?? throw new ArgumentException("--db fehlt (Verbindung zur Datenbank kern)")).Options);
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

if (Directory.Exists(ausgabe)) Directory.Delete(ausgabe, recursive: true);
Directory.CreateDirectory(Path.Combine(ausgabe, "en"));
Directory.CreateDirectory(Path.Combine(ausgabe, "bilder"));

// Kennzahlen wie im Dashboard.
var lauf = await db.Laeufe.AsNoTracking().Include(l => l.Dokumente).SingleAsync(l => l.Id == Rundgang.Messlauf);
var laufVorgaenge = await db.Vorgaenge.AsNoTracking().Include(v => v.Ereignisse).Where(v => v.LaufId == lauf.Id).ToDictionaryAsync(v => v.Id);
var (kennzahlen, ergebnisse) = Kennzahlen.Berechnen(lauf.Dokumente.OrderBy(d => d.Id).Select(d => (d, laufVorgaenge[d.VorgangId])));
// Wie VorgangService.BearbeitungszeitenAsync: die gemessenen Prüfminuten im Betrieb.
var bearbeitung = (await db.Vorgaenge.AsNoTracking().Where(v => v.LaufId == null).SelectMany(v => v.Ereignisse)
        .Where(e => e.Art == nameof(Zustand.Freigegeben) || e.Art == nameof(Zustand.Abgelehnt)).Select(e => e.Daten).ToListAsync())
    .Select(d => (double?)JsonNode.Parse(d)!["bearbeitungszeit_s"]).OfType<double>().ToList();

var faelle = new JsonArray();
foreach (var fall in Rundgang.Faelle)
{
    var v = await db.Vorgaenge.AsNoTracking().Include(x => x.Ereignisse).SingleOrDefaultAsync(x => x.Id == fall.Vorgang)
        ?? throw new InvalidOperationException($"Fall {fall.Id}: Vorgang {fall.Vorgang} nicht in der Datenbank");
    var ereignisse = v.Ereignisse.OrderBy(e => e.Id).Select(e => (e.Art, e.Zeitpunkt, Daten: JsonNode.Parse(e.Daten)!.AsObject())).ToList();
    var abgeglichen = ereignisse.FirstOrDefault(e => e.Art == Vorgang.AbgeglichenEreignis).Daten;
    var form = v.LaufId is null ? null
        : JsonNode.Parse(lauf.Dokumente.Single(d => d.VorgangId == v.Id).GroundTruth)!["form"]?.GetValue<string>();

    JsonNode? versuch = null;
    if (fall.Versuch)
    {
        var streifen = Rundgang.Abschrift(abgeglichen)
            ?? throw new InvalidOperationException($"Fall {fall.Id}: Vorgang ohne gespeicherte Abschrift");
        versuch = Rundgang.Verfaelschen(v, streifen);
    }

    var ergebnis = JsonNode.Parse(v.Extraktion!)!.AsObject();
    faelle.Add(new JsonObject
    {
        ["id"] = fall.Id,
        ["datei"] = v.Dateiname,
        ["pipeline"] = v.Pipeline,
        ["zustand"] = v.Zustand.ToString(),
        ["buchungsnummer"] = v.Buchungsnummer,
        ["messlauf"] = v.LaufId == lauf.Id,
        ["eingegangen"] = v.EingegangenAm,
        ["form"] = form,
        ["rechnung"] = v.AusgeleseneRechnung().DeepClone(),
        ["wahrscheinlichkeiten"] = ergebnis["wahrscheinlichkeiten"]?.DeepClone(),
        ["fundstellen"] = v.Fundstellen().DeepClone(),
        ["gruende"] = v.Pruefgruende is null ? new JsonArray() : JsonNode.Parse(v.Pruefgruende),
        // Die Abschrift des Prüfmodells (streifen) bleibt draußen: groß und für die Seite nicht nötig.
        ["ereignisse"] = new JsonArray([.. ereignisse.Select(e => new JsonObject
        {
            ["art"] = e.Art, ["zeit"] = e.Zeitpunkt,
            ["daten"] = new JsonObject([.. e.Daten.Where(p => p.Key is not ("streifen" or "hash")).Select(p => KeyValuePair.Create(p.Key, p.Value?.DeepClone()))]),
        })]),
        ["seiten"] = v.Pipeline == Vorgang.FastPath ? null : Seitenbilder(fall.Id, Path.Combine(daten, "originale", v.Hash), v.Inhaltstyp),
        ["xml"] = v.Pipeline == Vorgang.FastPath ? File.ReadAllText(Path.Combine(daten, "originale", v.Hash)) : null,
        ["versuch"] = versuch,
    });
}

// Ticket 28 über dieselben Vorgänge, aus den gespeicherten Abschriften und ohne Grafikkarte.
var mitAbschrift = laufVorgaenge.Values.OrderBy(v => v.Dateiname)
    .Select(v => (Vorgang: v, Ereignis: v.Ereignisse.OrderBy(e => e.Id).LastOrDefault(e => e.Art == Vorgang.AbgeglichenEreignis)))
    .Where(x => x.Ereignis is not null)
    .Select(x => (x.Vorgang, Streifen: Rundgang.Abschrift(JsonNode.Parse(x.Ereignis!.Daten)!.AsObject()) ?? [])).ToList();
var (arten, fehlalarme) = Rundgang.AlleVerfaelschen(mitAbschrift);
Console.WriteLine($"Versuch aus Ticket 28 über {mitAbschrift.Count} Vorgänge, Fehlalarme: {fehlalarme}");
foreach (var a in arten) Console.WriteLine($"  {a.Art}: {a.Erkannt} von {a.Verfaelscht}{(a.Uebersehen.Count > 0 ? $", übersehen: {string.Join("; ", a.Uebersehen)}" : "")}");

var rundgang = new JsonObject
{
    ["messlauf"] = new JsonObject { ["bezeichnung"] = lauf.Bezeichnung, ["gestartet"] = lauf.GestartetAm },
    ["kennzahlen"] = JsonSerializer.SerializeToNode(kennzahlen, json),
    ["nachher"] = JsonSerializer.SerializeToNode(VorherNachher.Berechnen(kennzahlen, bearbeitung), json),
    ["vorher"] = new JsonObject
    {
        ["personalkosten"] = VorherNachher.PersonalkostenVorher.Wert, ["fehlerquote"] = VorherNachher.FehlerquoteVorher.Wert,
        ["ausnahmequote"] = VorherNachher.AusnahmequoteVorher.Wert, ["klaerungMinuten"] = VorherNachher.KlaerungMinuten.Wert,
    },
    ["versuch28"] = new JsonObject { ["erkannt"] = arten.Sum(a => a.Erkannt), ["verfaelscht"] = arten.Sum(a => a.Verfaelscht), ["fehlalarme"] = fehlalarme },
    ["felder"] = new JsonArray([.. Rechnungsfelder.Kopfdaten.Select(f => new JsonObject { ["zeiger"] = f.Zeiger, ["name"] = f.Name })]),
    ["faelle"] = faelle,
    // Jedes Dokument des Messlaufs mit seinem Ergebnis, für Übersichten ohne Datenbank (z. B. die Seite „So ist es gebaut“).
    ["dokumente"] = new JsonArray([.. ergebnisse.Select(d => new JsonObject
    {
        ["dokument"] = d.Dokument, ["form"] = d.Form, ["erwartet"] = d.ErwartetesErgebnis, ["ergebnis"] = d.Ergebnis,
        ["falscheFelder"] = d.FalscheFelder.Length, ["verglicheneFelder"] = d.VerglicheneFelder,
    })]),
};
File.WriteAllText(Path.Combine(ausgabe, "rundgang.json"), rundgang.ToJsonString(json));

// Seite: deutsch und englisch, die Sprache steht nur im lang-Attribut; en/ teilt sich über base Daten und Skript mit der deutschen.
var seite = Path.Combine(AppContext.BaseDirectory, "seite");
foreach (var datei in Directory.GetFiles(seite)) File.Copy(datei, Path.Combine(ausgabe, Path.GetFileName(datei)));
File.Copy(Path.Combine("src", "Eingangsrechnungen.Kern", "wwwroot", "app.css"), Path.Combine(ausgabe, "app.css"));
var html = File.ReadAllText(Path.Combine(seite, "index.html"));
foreach (var teil in new[] { "<html lang=\"de\">", "<base href=\"./\">" })
    if (!html.Contains(teil)) throw new InvalidDataException($"index.html: {teil} fehlt");
File.WriteAllText(Path.Combine(ausgabe, "en", "index.html"),
    html.Replace("<html lang=\"de\">", "<html lang=\"en\">").Replace("<base href=\"./\">", "<base href=\"../\">"));
Console.WriteLine($"Rundgang mit {faelle.Count} Fällen geschrieben: {ausgabe}/");
return 0;

// Seitenbilder wie in der Prüfoberfläche, als WebP mit Hinweis „Testdaten“; Dateinamen relativ zur Ausgabe.
JsonArray Seitenbilder(string fallId, string original, string inhaltstyp)
{
    var skript = Path.Combine(AppContext.BaseDirectory, "seitenbilder.py");
    var start = new ProcessStartInfo("uv", ["run", "--directory", "extraktion", "python", skript, Path.GetFullPath(original), inhaltstyp,
        Path.GetFullPath(Path.Combine(ausgabe, "bilder", fallId))]) { RedirectStandardOutput = true };
    using var prozess = Process.Start(start)!;
    var namen = prozess.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    prozess.WaitForExit();
    if (prozess.ExitCode != 0 || namen.Length == 0) throw new InvalidOperationException($"Seitenbilder für {fallId} fehlgeschlagen");
    return new JsonArray([.. namen.Select(n => JsonValue.Create("bilder/" + n))]);
}

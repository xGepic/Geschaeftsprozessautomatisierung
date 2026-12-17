using System.Text.Json;
using System.Text.Json.Nodes;
using Eingangsrechnungen.ErpMock;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddSqlServerDbContext<ErpDb>("erpdb");

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ErpDb>();
    await db.Database.MigrateAsync();
    // Seed-Import aus dem Testdatengenerator, nur in eine leere Datenbank; ersetzen geht per PUT /stammdaten.
    if (app.Configuration["Stammdaten:Pfad"] is { } pfad && File.Exists(pfad) && !await db.Lieferanten.AnyAsync())
    {
        var stammdaten = JsonSerializer.Deserialize<Stammdaten>(await File.ReadAllTextAsync(pfad), JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException($"{pfad} enthält keine Stammdaten.");
        if (stammdaten.Fehler().FirstOrDefault() is { } fehler) throw new InvalidOperationException($"{pfad}: {fehler}");
        await db.StammdatenErsetzenAsync(stammdaten, CancellationToken.None);
        if (app.Logger.IsEnabled(LogLevel.Information))
            app.Logger.LogInformation("Stammdaten aus {Pfad} importiert: {Lieferanten} Lieferanten, {Bestellungen} Bestellungen",
            pfad, stammdaten.Lieferanten.Count, stammdaten.Bestellungen.Count);
    }
}

app.MapDefaultEndpoints();

// Die Endpunkte, die der Kern aufruft, lassen sich per Einstellung stören; der Stammdatenimport nicht.
var stoerbar = app.MapGroup("").AddEndpointFilter(async (aufruf, weiter) =>
{
    var config = aufruf.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
    if (config.GetValue("Stoerung:VerzoegerungMs", 0) is var ms and > 0)
        await Task.Delay(ms, aufruf.HttpContext.RequestAborted);
    if (Random.Shared.NextDouble() < config.GetValue("Stoerung:Fehlerquote", 0.0))
        return Results.Problem("Simulierter Ausfall des Zielsystems.", statusCode: 503);
    var ergebnis = await weiter(aufruf);
    // Die Buchung ist gespeichert, aber der Aufrufer erfährt es nicht.
    if (HttpMethods.IsPost(aufruf.HttpContext.Request.Method)
        && Random.Shared.NextDouble() < config.GetValue("Stoerung:AntwortVerloren", 0.0))
        return Results.Problem("Simulierter Verbindungsabbruch nach der Verarbeitung.", statusCode: 503);
    return ergebnis;
});

stoerbar.MapGet("/lieferanten", (ErpDb db) => db.Lieferanten.AsNoTracking().ToListAsync());
stoerbar.MapGet("/bestellungen", (ErpDb db) => db.Bestellungen.AsNoTracking().ToListAsync());
app.MapPut("/stammdaten", async (Stammdaten stammdaten, ErpDb db, CancellationToken ct) =>
{
    var fehler = stammdaten.Fehler().ToArray();
    if (fehler.Length > 0) return Results.ValidationProblem(new Dictionary<string, string[]> { ["stammdaten"] = fehler });
    await db.StammdatenErsetzenAsync(stammdaten, ct);
    return Results.NoContent();
});
// Header Mandant: fehlt er, gilt der Betrieb (leer). Ein Evaluationslauf bucht unter seiner ID.
stoerbar.MapGet("/buchungen", async (string? lieferant, string? rechnungsnummer, [FromHeader(Name = "Mandant")] string? mandant, ErpDb db) =>
{
    var abfrage = db.Buchungen.AsNoTracking().Where(b => b.Mandant == (mandant ?? ""));
    if (Buchung.Schluessel(lieferant) is { } schluessel) abfrage = abfrage.Where(b => b.LieferantSchluessel == schluessel);
    if (rechnungsnummer is not null) abfrage = abfrage.Where(b => b.Rechnungsnummer == rechnungsnummer);
    return (await abfrage.OrderBy(b => b.Id).ToListAsync()).Select(Darstellung);
});

stoerbar.MapPost("/buchungen", async ([FromHeader(Name = "Idempotency-Key")] string? key, [FromHeader(Name = "Mandant")] string? mandant,
    JsonObject rechnung, ErpDb db) =>
{
    mandant ??= "";
    if (string.IsNullOrWhiteSpace(key))
        return Results.Problem("Header Idempotency-Key fehlt.", statusCode: 400);
    if (Text(rechnung["dokumenttyp"]) is not { } dokumenttyp || !Buchung.BuchbareDokumenttypen.Contains(dokumenttyp))
        return Results.Problem($"Dokumenttyp „{Text(rechnung["dokumenttyp"])}“ ist nicht buchbar, nur {string.Join(" oder ", Buchung.BuchbareDokumenttypen)}.", statusCode: 400);
    var kopf = rechnung["kopfdaten"];
    var lieferant = Text(kopf?["lieferant"]?["name"]);
    var nummer = Text(kopf?["rechnungsnummer"]);

    async Task<IResult?> Bestehende()
    {
        if (await db.Buchungen.AsNoTracking().SingleOrDefaultAsync(b => b.IdempotenzKey == key) is { } wiederholt)
            return Results.Ok(Darstellung(wiederholt));
        if (Buchung.Schluessel(lieferant) is { } schluessel && nummer is not null
            && await db.Buchungen.AnyAsync(b => b.Mandant == mandant && b.LieferantSchluessel == schluessel && b.Rechnungsnummer == nummer))
            return Results.Problem($"Eingangsrechnung {nummer} von {lieferant} ist bereits gebucht.", statusCode: 409);
        return null;
    }

    if (await Bestehende() is { } ergebnis) return ergebnis;
    var buchung = Buchung.Neu(key, mandant, dokumenttyp, lieferant, nummer,
        kopf?["bruttobetrag"] is JsonValue b && b.TryGetValue<decimal>(out var betrag) ? betrag : null, rechnung.ToJsonString());
    db.Buchungen.Add(buchung);
    try
    {
        await db.SaveChangesAsync();
    }
    catch (DbUpdateException)
    {
        // Gleichzeitige Anfrage mit demselben Key oder derselben Rechnung war schneller: deren Ergebnis gilt.
        db.ChangeTracker.Clear();
        return await Bestehende() ?? throw new InvalidOperationException("Buchung weder gespeichert noch vorhanden.");
    }
    return Results.Created($"/buchungen/{buchung.Id}", Darstellung(buchung));
});

app.Run();

static string? Text(JsonNode? knoten) => knoten is JsonValue wert && wert.TryGetValue<string>(out var text) ? text : null;

static object Darstellung(Buchung b) => new
{
    b.Buchungsnummer, b.IdempotenzKey, b.Mandant, b.Dokumenttyp, b.Lieferant, b.Rechnungsnummer, b.Bruttobetrag, b.GebuchtAm,
};

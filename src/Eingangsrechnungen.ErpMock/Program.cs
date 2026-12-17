using System.Text.Json.Nodes;
using Eingangsrechnungen.ErpMock;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddSqlServerDbContext<ErpDb>("erpdb");

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
    await scope.ServiceProvider.GetRequiredService<ErpDb>().Database.MigrateAsync();

app.MapDefaultEndpoints();

app.MapGet("/lieferanten", (ErpDb db) => db.Lieferanten.AsNoTracking().ToListAsync());
app.MapGet("/bestellungen", (ErpDb db) => db.Bestellungen.AsNoTracking().ToListAsync());
app.MapGet("/buchungen", async (ErpDb db) =>
    (await db.Buchungen.AsNoTracking().OrderBy(b => b.Id).ToListAsync()).Select(Darstellung));

app.MapPost("/buchungen", async ([FromHeader(Name = "Idempotency-Key")] string? key, JsonObject rechnung, ErpDb db) =>
{
    if (string.IsNullOrWhiteSpace(key))
        return Results.Problem("Header Idempotency-Key fehlt.", statusCode: 400);
    var kopf = rechnung["kopfdaten"];
    var lieferant = Text(kopf?["lieferant"]?["name"]);
    var nummer = Text(kopf?["rechnungsnummer"]);

    async Task<IResult?> Bestehende()
    {
        if (await db.Buchungen.AsNoTracking().SingleOrDefaultAsync(b => b.IdempotenzKey == key) is { } wiederholt)
            return Results.Ok(Darstellung(wiederholt));
        if (lieferant is not null && nummer is not null
            && await db.Buchungen.AnyAsync(b => b.Lieferant == lieferant && b.Rechnungsnummer == nummer))
            return Results.Problem($"Eingangsrechnung {nummer} von {lieferant} ist bereits gebucht.", statusCode: 409);
        return null;
    }

    if (await Bestehende() is { } ergebnis) return ergebnis;
    var buchung = new Buchung
    {
        IdempotenzKey = key, Lieferant = lieferant, Rechnungsnummer = nummer,
        Bruttobetrag = kopf?["bruttobetrag"] is JsonValue b && b.TryGetValue<decimal>(out var betrag) ? betrag : null,
        Rechnung = rechnung.ToJsonString(),
    };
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
    b.Buchungsnummer, b.IdempotenzKey, b.Lieferant, b.Rechnungsnummer, b.Bruttobetrag, b.GebuchtAm,
};

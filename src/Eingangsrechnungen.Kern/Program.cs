using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Eingangsrechnungen.Kern.Components;
using Eingangsrechnungen.Kern.Evaluation;
using Eingangsrechnungen.Kern.Extraktion;
using Eingangsrechnungen.Kern.Pruefung;
using Eingangsrechnungen.Kern.Vorgaenge;
using Eingangsrechnungen.Kern.Zielsystem;
using Hangfire;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddSqlServerDbContext<KernDb>("kerndb");

// Wiederholungen gescheiterter Schritte; ohne Wartezeit gelten Hangfires wachsende Abstände (Sekunden bis Stunden).
var wartezeit = builder.Configuration.GetValue<int?>("Hangfire:WartezeitSekunden");
builder.Services.AddHangfire((sp, hangfire) =>
{
    hangfire
        .UseRecommendedSerializerSettings()
        .UseSqlServerStorage(sp.GetRequiredService<IConfiguration>().GetConnectionString("hangfiredb"));
    // shortcut: Hangfire hält Filter prozessweit (GlobalJobFilters), nicht je Host; ausbauen, sobald Queues eigene Wiederholungsregeln brauchen.
    // Erst hier anlegen: Der Filter holt sich im Konstruktor einen Logger des gerade laufenden Hosts.
    var wiederholung = new AutomaticRetryAttribute { Attempts = Schritte.Wiederholungen(builder.Configuration) };
    if (wartezeit is { } sekunden) wiederholung.DelaysInSeconds = [sekunden];
    GlobalJobFilters.Filters.Remove(typeof(AutomaticRetryAttribute));
    hangfire.UseFilter(wiederholung);
});
// Fällige Wiederholungen holt Hangfire alle 15 s ab; bei kurzer Wartezeit entsprechend öfter.
var abfrage = TimeSpan.FromSeconds(Math.Min(wartezeit ?? 15, 15));
builder.Services.AddHangfireServer(o =>
{
    o.Queues = ["default"];
    o.SchedulePollingInterval = abfrage;
});
// Eine GPU: Der Extraktionsdienst bekommt höchstens so viele Aufrufe gleichzeitig wie hier Worker laufen.
builder.Services.AddHangfireServer(o =>
{
    o.SchedulePollingInterval = abfrage;
    o.ServerName = $"{Environment.MachineName}:extraktion";
    o.Queues = [Schritte.ExtraktionsQueue];
    o.WorkerCount = builder.Configuration.GetValue("Extraktion:Parallelitaet", 1);
});

#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers ist experimentell, aber der dokumentierte Weg, den Standard-Handler zu ersetzen
builder.Services.AddHttpClient<Extraktionsdienst>(http =>
    {
        http.BaseAddress = new("https+http://extraktion");
        http.Timeout = Timeout.InfiniteTimeSpan;  // die Zeitgrenzen setzt der Resilience-Handler
    })
    .RemoveAllResilienceHandlers()
    .AddStandardResilienceHandler(o =>
    {
        // Großes Modell plus Ladezeit dauert leicht Minuten; der Standard bricht nach 30 s ab.
        o.AttemptTimeout.Timeout = TimeSpan.FromMinutes(5);
        o.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(11);
        o.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(10);
        o.Retry.MaxRetryAttempts = 1;  // weitere Wiederholungen übernimmt Hangfire
    });
builder.Services.AddHttpClient<IZielsystem, ErpMockAdapter>(http => http.BaseAddress = new("https+http://erp"))
    .RemoveAllResilienceHandlers()
    .AddStandardResilienceHandler(o => o.Retry.MaxRetryAttempts = 1);  // weitere Wiederholungen übernimmt Hangfire
#pragma warning restore EXTEXP0001
builder.Services.AddSingleton<Originale>();
builder.Services.AddScoped<VorgangService>();
builder.Services.AddScoped<Einstellungsquelle>();
builder.Services.AddScoped<Laeufe>();
builder.Services.AddScoped<Schritte>();
builder.Services.AddScoped<FachlichePruefung>();
builder.Services.AddScoped<Regelpruefung>();
builder.Services.AddSingleton<AuslesebedingtePruefung>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
    await scope.ServiceProvider.GetRequiredService<KernDb>().Database.MigrateAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapDefaultEndpoints();
app.UseHangfireDashboard("/hangfire");

// Die API antwortet selbst; die Statusseite der Oberfläche würde einen 404 auf POST sonst als Formular neu ausführen (400 Antiforgery).
var api = app.MapGroup("/api/vorgaenge").WithMetadata(new Microsoft.AspNetCore.Mvc.SkipStatusCodePagesAttribute());
api.MapPost("/", async (IFormFileCollection dokumente, VorgangService vorgaenge, CancellationToken ct) =>
{
    var ergebnisse = new List<object>();
    foreach (var datei in dokumente)
    {
        using var puffer = new MemoryStream();
        await datei.CopyToAsync(puffer, ct);
        var (vorgang, bestehend) = await vorgaenge.EinreichenAsync(datei.FileName, datei.ContentType, puffer.ToArray(), null, ct);
        ergebnisse.Add(new { vorgang.Id, vorgang.Zustand, Bestehend = bestehend });
    }
    return ergebnisse;
}).DisableAntiforgery();
api.MapPost("/import", (Ordnerangabe angabe, Laeufe laeufe, CancellationToken ct) =>
    Antworten(async () => (await laeufe.ImportierenAsync(angabe.Ordner, ct)).Select(e => new { e.Vorgang.Id, e.Vorgang.Zustand, e.Bestehend }).ToList(), e => e));
api.MapGet("/", async (VorgangService vorgaenge, CancellationToken ct) =>
    (await vorgaenge.ListeAsync(ct)).Select(v => new
    {
        v.Id, v.Dateiname, v.Zustand, v.EingegangenAm, v.Buchungsnummer, Pruefgruende = Json(v.Pruefgruende), v.Betrugsverdacht,
    }));
api.MapGet("/{id:guid}", async (Guid id, VorgangService vorgaenge, CancellationToken ct) =>
    await vorgaenge.LadenAsync(id, ct) is { } v
        ? Results.Ok(new
        {
            v.Id, v.Dateiname, v.Zustand, v.EingegangenAm, v.Buchungsnummer, Pruefgruende = Json(v.Pruefgruende), v.Betrugsverdacht,
            v.Pipeline,
            Rechnung = v.Extraktion is null ? null : v.Rechnung(),
            Ereignisse = v.Ereignisse.Select(e => new { e.Zeitpunkt, e.Art, Daten = Json(e.Daten) }),
        })
        : Results.NotFound());
api.MapPost("/{id:guid}/freigabe", (Guid id, Freigabe? freigabe, VorgangService vorgaenge, CancellationToken ct) =>
    Antworten(() => vorgaenge.FreigebenAsync(id, Sekunden(freigabe?.BearbeitungszeitSekunden), ct), v => new { v.Id, v.Zustand }));
api.MapPost("/{id:guid}/ablehnung", (Guid id, Ablehnung ablehnung, VorgangService vorgaenge, CancellationToken ct) =>
    Antworten(() => vorgaenge.AblehnenAsync(id, ablehnung.Begruendung, Sekunden(ablehnung.BearbeitungszeitSekunden), ct), v => new { v.Id, v.Zustand }));
api.MapPost("/{id:guid}/korrektur/pruefung", (Guid id, Korrektur korrektur, VorgangService vorgaenge, CancellationToken ct) =>
    Antworten(() => vorgaenge.KorrekturPruefenAsync(id, korrektur.Rechnung, ct), verstoesse => new { Verstoesse = verstoesse }));
api.MapPost("/{id:guid}/korrektur", (Guid id, Korrektur korrektur, VorgangService vorgaenge, CancellationToken ct) =>
    Antworten(() => vorgaenge.KorrigierenUndFreigebenAsync(id, korrektur.Rechnung, Sekunden(korrektur.BearbeitungszeitSekunden), ct), v => new { v.Id, v.Zustand }));
// Lernschleife: jede Korrektur mit Lieferant, ausgelesenen und korrigierten Werten, Pipeline und Modell.
app.MapGet("/api/korrekturen", async (string? lieferant, VorgangService vorgaenge, CancellationToken ct) =>
    (await vorgaenge.KorrekturenAsync(lieferant, ct)).Select(v =>
    {
        var korrigiert = JsonNode.Parse(v.Ereignisse.Last(e => e.Art == Vorgang.KorrigiertEreignis).Daten)!;
        return new
        {
            VorgangId = v.Id, v.LaufId, v.KorrigiertAm, Lieferant = (string?)v.Rechnung()["kopfdaten"]?["lieferant"]?["name"],
            Ausgelesen = v.AusgeleseneRechnung(), Korrigiert = v.Rechnung(),
            Pipeline = (string?)korrigiert["pipeline"], Modell = (string?)korrigiert["modell"], Aenderungen = korrigiert["aenderungen"],
        };
    })).WithMetadata(new Microsoft.AspNetCore.Mvc.SkipStatusCodePagesAttribute());
var laeufeApi = app.MapGroup("/api/laeufe").WithMetadata(new Microsoft.AspNetCore.Mvc.SkipStatusCodePagesAttribute());
laeufeApi.MapPost("/", (Laufanfrage anfrage, Laeufe laeufe, CancellationToken ct) =>
    Antworten(() => laeufe.StartenAsync(anfrage, ct)!, l => new { l.Id, l.Bezeichnung, Dokumente = l.Dokumente.Count }));
laeufeApi.MapPost("/{id:guid}/dokumente", (Guid id, Ordnerangabe angabe, Laeufe laeufe, CancellationToken ct) =>
    Antworten(() => laeufe.ErgaenzenAsync(id, angabe.Ordner, ct), l => new { l.Id, Dokumente = l.Dokumente.Count }));
laeufeApi.MapPost("/{id:guid}/kalibrierung", (Guid id, Laeufe laeufe, CancellationToken ct) =>
    Antworten(() => laeufe.KalibrierenAsync(id, ct), k => k));
laeufeApi.MapGet("/", async (Laeufe laeufe, CancellationToken ct) =>
    (await laeufe.ListeAsync(ct)).Select(l => new { l.Id, l.Bezeichnung, l.GestartetAm, Konfiguration = l.KonfigurationAlsJson() }));
laeufeApi.MapGet("/{id:guid}", async (Guid id, Laeufe laeufe, CancellationToken ct) =>
    await laeufe.LadenAsync(id, ct) is var (lauf, kennzahlen, dokumente)
        ? Results.Ok(new
        {
            lauf.Id, lauf.Bezeichnung, lauf.GestartetAm, Konfiguration = lauf.KonfigurationAlsJson(), Kalibrierung = Json(lauf.Kalibrierung),
            Kennzahlen = kennzahlen, Dokumente = dokumente,
        })
        : Results.NotFound());

// Nur Formate, die der Browser anzeigt und die kein Skript ausführen: Ein hochgeladenes SVG oder HTML liefe sonst im Origin des Kerns.
string[] anzeigbar = ["application/pdf", "image/png", "image/jpeg", "image/gif", "image/webp"];
api.MapGet("/{id:guid}/original", async (Guid id, VorgangService vorgaenge, HttpContext http, CancellationToken ct) =>
{
    if (await vorgaenge.OriginalAsync(id, ct) is not { } original) return Results.NotFound();
    if (!anzeigbar.Contains(original.Inhaltstyp))
        return Results.Problem($"Das Original ({original.Inhaltstyp}) lässt sich nicht im Browser anzeigen.", statusCode: StatusCodes.Status415UnsupportedMediaType);
    http.Response.Headers.XContentTypeOptions = "nosniff";
    return Results.File(original.Inhalt, original.Inhaltstyp);
});

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();

static JsonNode? Json(string? text) => text is null ? null : JsonNode.Parse(text);

static TimeSpan? Sekunden(double? sekunden) => sekunden is { } s ? TimeSpan.FromSeconds(s) : null;

// Aktionen im Prüffall: unbekannter Vorgang 404, ungültige Eingabe 400, falscher Zustand oder Dokumenttyp 409.
static async Task<IResult> Antworten<T>(Func<Task<T?>> entscheidung, Func<T, object> antwort) where T : class
{
    try
    {
        return await entscheidung() is { } ergebnis ? Results.Ok(antwort(ergebnis)) : Results.NotFound();
    }
    catch (ArgumentException fehler)
    {
        return Results.Problem(fehler.Message, statusCode: StatusCodes.Status400BadRequest);
    }
    catch (InvalidOperationException fehler)
    {
        return Results.Problem(fehler.Message, statusCode: StatusCodes.Status409Conflict);
    }
}

record Freigabe(double? BearbeitungszeitSekunden);
record Ordnerangabe(string? Ordner);
record Ablehnung(string? Begruendung, double? BearbeitungszeitSekunden);
record Korrektur(JsonObject Rechnung, double? BearbeitungszeitSekunden);

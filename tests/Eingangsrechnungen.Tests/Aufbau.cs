using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Eingangsrechnungen.ErpMock;
using Eingangsrechnungen.Kern.Vorgaenge;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Eingangsrechnungen.Tests;

/// <summary>Kern und ERP-Mock echt, mit eigenen Datenbanken; der Extraktionsdienst ist eine Attrappe.</summary>
public sealed class Aufbau(SqlServer sql) : IAsyncLifetime
{
    public const string Stichtag = "2026-12-15";

    public ExtraktionsAttrappe Extraktion { get; } = new();
    public HttpClient Kern { get; private set; } = null!;
    public HttpClient Erp { get; private set; } = null!;

    private WebApplicationFactory<ErpDb> _erp = null!;
    private WebApplicationFactory<KernDb> _kern = null!;
    private readonly string _originale = Directory.CreateTempSubdirectory("originale-").FullName;

    public async Task InitializeAsync()
    {
        var erpDb = await sql.NeueDatenbankAsync("erp");
        var kernDb = await sql.NeueDatenbankAsync("kern");
        var hangfireDb = await sql.NeueDatenbankAsync("hangfire");

        _erp = new WebApplicationFactory<ErpDb>().WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:erpdb", erpDb));
        Erp = _erp.CreateClient();
        _kern = new WebApplicationFactory<KernDb>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:kerndb", kernDb);
            b.UseSetting("ConnectionStrings:hangfiredb", hangfireDb);
            b.UseSetting("Originale:Pfad", _originale);
            b.UseSetting("services:extraktion:http:0", "http://extraktion");
            b.UseSetting("services:erp:http:0", "http://erp");
            b.UseSetting("Pruefung:Stichtag", Stichtag);  // Bezugsdatum für „Datum plausibel“, fest statt heute
            // Kurze Wiederholungen: ein Fehlschlag wird nach einer Wiederholung zu Fehlgeschlagen.
            // Hangfire hält die Retry-Einstellung prozessweit, daher für alle Tests gleich.
            b.UseSetting("Hangfire:Wiederholungen", "1");
            b.UseSetting("Hangfire:WartezeitSekunden", "1");
            b.ConfigureTestServices(s =>
            {
                s.AddHttpClient<Kern.Extraktion.Extraktionsdienst>().ConfigurePrimaryHttpMessageHandler(() => Extraktion);
                s.AddHttpClient<Kern.Zielsystem.IZielsystem, Kern.Zielsystem.ErpMockAdapter>()
                    .ConfigurePrimaryHttpMessageHandler(() => _erp.Server.CreateHandler());
            });
        });
        Kern = _kern.CreateClient();
        (await Erp.PutAsJsonAsync("/stammdaten", Stammdaten)).EnsureSuccessStatusCode();
    }

    /// <summary>Stammdaten im Format des Testdatengenerators (stammdaten.json); passend zur Rechnung der Attrappe.</summary>
    public static readonly JsonObject Stammdaten = JsonNode.Parse("""
        {
          "lieferanten": [
            { "id": "L001", "name": "Muster Bürobedarf GmbH", "ustIdnr": "DE123456788", "iban": "DE89370400440532013000" },
            { "id": "L002", "name": "Andere Handels GmbH", "ustIdnr": "DE136695976", "iban": "DE02120300000000202051" },
            { "id": "L003", "name": "Alpen Handel GmbH", "ustIdnr": "ATU10000005", "iban": "AT611904300234573201" }
          ],
          "bestellungen": [
            { "nummer": "B-7781", "lieferantId": "L001", "betrag": 100.0 },
            { "nummer": "B-1000", "lieferantId": "L001", "betrag": 1000.0 },
            { "nummer": "B-0250", "lieferantId": "L001", "betrag": 210.08 },
            { "nummer": "B-9000", "lieferantId": "L002", "betrag": 100.0 },
            { "nummer": "B-2000", "lieferantId": "L003", "betrag": 10000.0 },
            { "nummer": "B-8333", "lieferantId": "L003", "betrag": 8333.33 },
            { "nummer": "B-0400", "lieferantId": "L003", "betrag": 333.33 }
          ]
        }
        """)!.AsObject();

    public async Task DisposeAsync()
    {
        await _kern.DisposeAsync();
        await _erp.DisposeAsync();
        Directory.Delete(_originale, recursive: true);
    }

    public async Task<JsonArray> EinreichenAsync(params (string Name, byte[] Inhalt)[] dateien)
    {
        using var formular = new MultipartFormDataContent();
        foreach (var (name, inhalt) in dateien)
        {
            var teil = new ByteArrayContent(inhalt);
            teil.Headers.ContentType = new(name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ? "application/xml" : "application/pdf");
            formular.Add(teil, "dokumente", name);
        }
        var antwort = await Kern.PostAsync("/api/vorgaenge", formular);
        antwort.EnsureSuccessStatusCode();
        return (await antwort.Content.ReadFromJsonAsync<JsonArray>())!;
    }

    /// <summary>Fragt den Vorgang ab, bis er einen der Zielzustände erreicht.</summary>
    public async Task<JsonObject> WarteAufAsync(string id, params string[] zustaende)
    {
        var frist = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var vorgang = (await Kern.GetFromJsonAsync<JsonObject>($"/api/vorgaenge/{id}"))!;
            if (zustaende.Contains((string)vorgang["zustand"]!)) return vorgang;
            if (DateTime.UtcNow > frist) throw new TimeoutException($"Vorgang {id} bleibt in {vorgang["zustand"]}.");
            await Task.Delay(200);
        }
    }

    /// <summary>Ändert eine Einstellung des laufenden ERP-Mocks, z. B. Stoerung:Fehlerquote.</summary>
    public void ErpEinstellen(string schluessel, string wert) => _erp.Services.GetRequiredService<IConfiguration>()[schluessel] = wert;

    public void KernEinstellen(string schluessel, string wert) => _kern.Services.GetRequiredService<IConfiguration>()[schluessel] = wert;

    /// <summary>Stößt alle fehlgeschlagenen Hangfire-Jobs erneut an, wie „Requeue“ im Dashboard. Wartet, bis es welche gibt:
    /// Der Vorgang wird Fehlgeschlagen, kurz bevor Hangfire den Job als fehlgeschlagen verbucht.</summary>
    public async Task FehlgeschlageneJobsNeuStartenAsync()
    {
        var hangfire = _kern.Services.GetRequiredService<JobStorage>().GetMonitoringApi();
        await WarteBisAsync(() => hangfire.FailedCount() > 0, "Kein fehlgeschlagener Hangfire-Job.");
        var client = _kern.Services.GetRequiredService<IBackgroundJobClient>();
        foreach (var (jobId, _) in hangfire.FailedJobs(0, 100))
            client.Requeue(jobId);
    }

    /// <summary>Wartet, bis Hangfire einen gescheiterten Job zur Wiederholung eingeplant hat.</summary>
    public Task WarteAufGeplanteWiederholungAsync()
    {
        var hangfire = _kern.Services.GetRequiredService<JobStorage>().GetMonitoringApi();
        return WarteBisAsync(() => hangfire.ScheduledCount() > 0, "Keine eingeplante Hangfire-Wiederholung.");
    }

    private static async Task WarteBisAsync(Func<bool> bedingung, string fehlermeldung)
    {
        var frist = DateTime.UtcNow.AddSeconds(30);
        while (!bedingung())
        {
            if (DateTime.UtcNow > frist) throw new TimeoutException(fehlermeldung);
            await Task.Delay(100);
        }
    }

    public static byte[] Pdf(string inhalt) => System.Text.Encoding.UTF8.GetBytes($"%PDF-1.7 {inhalt}");
}

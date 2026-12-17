var builder = DistributedApplication.CreateBuilder(args);

// Ollama läuft nativ unter Windows (einfachster GPU-Weg) und wird nur per URL eingebunden.
var modellApiUrl = builder.Configuration["ModellApiUrl"] ?? "http://localhost:11434/v1";
var daten = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "..", "daten"));
var originale = Path.Combine(daten, "originale");
// Seed des ERP-Mocks aus dem Testdatengenerator (cd generator && uv run testdaten); importiert nur in eine leere Datenbank.
var stammdaten = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "..", "daten", "testdaten", "stammdaten.json"));

var sql = builder.AddSqlServer("sql")
    .WithImageSHA256("aa8b3d8c1fcfbc2613c30c9f47df4cdb83cca7d1af3793809be23d9268dc8aff")  // = 2022-latest vom 17.12.2026, gepinnt
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);
var kernDb = sql.AddDatabase("kerndb", "kern");
var hangfireDb = sql.AddDatabase("hangfiredb", "hangfire");
var erpDb = sql.AddDatabase("erpdb", "erp");

var extraktion = builder.AddUvicornApp("extraktion", "../../extraktion", "extraktion.app:app")
    .WithUv()
    .WithEnvironment("MODELL_API_URL", modellApiUrl);

var erp = builder.AddDotnetProject("erp", "../Eingangsrechnungen.ErpMock")
    .WithReference(erpDb).WaitFor(erpDb)
    .WithEnvironment("Stammdaten__Pfad", stammdaten);

builder.AddDotnetProject("kern", "../Eingangsrechnungen.Kern")
    .WithReference(kernDb).WaitFor(kernDb)
    .WithReference(hangfireDb).WaitFor(hangfireDb)
    .WithReference(extraktion)
    .WithReference(erp).WaitFor(erp)
    .WithEnvironment("Originale__Pfad", originale)
    .WithEnvironment("Evaluation__Datenpfad", daten)  // Batch-Import und Evaluationsläufe lesen nur darunter
    .WithExternalHttpEndpoints();

builder.Build().Run();

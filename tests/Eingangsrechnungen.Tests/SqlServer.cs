using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace Eingangsrechnungen.Tests;

/// <summary>Ein SQL-Server-Container für alle Tests; jeder Aufbau bekommt eigene Datenbanken.</summary>
public sealed class SqlServer : IAsyncLifetime
{
    // Per Digest gepinnt (SPEC: reproduzierbare Messungen); entspricht 2022-latest vom 17.12.2026.
    private readonly MsSqlContainer _container = new MsSqlBuilder(
        "mcr.microsoft.com/mssql/server@sha256:aa8b3d8c1fcfbc2613c30c9f47df4cdb83cca7d1af3793809be23d9268dc8aff").Build();

    public async Task InitializeAsync() => await _container.StartAsync();

    public async Task DisposeAsync() => await _container.DisposeAsync();

    public async Task<string> NeueDatenbankAsync(string name)
    {
        var datenbank = $"{name}_{Guid.NewGuid():N}";
        await using var verbindung = new SqlConnection(_container.GetConnectionString());
        await verbindung.OpenAsync();
        await using var befehl = new SqlCommand($"CREATE DATABASE [{datenbank}]", verbindung);
        await befehl.ExecuteNonQueryAsync();
        return new SqlConnectionStringBuilder(_container.GetConnectionString()) { InitialCatalog = datenbank }.ConnectionString;
    }
}

[CollectionDefinition(nameof(SqlServer))]
public sealed class SqlServerSammlung : ICollectionFixture<SqlServer>;

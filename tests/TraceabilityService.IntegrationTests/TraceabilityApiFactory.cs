using System.Text;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;

namespace TraceabilityService.IntegrationTests;

/// <summary>
/// Starts a throwaway PostgreSQL 17 container and runs the real API against it.
/// EF Core migrations are applied by the app on startup (Development), so every
/// integration test also proves the migrations run cleanly against an empty database.
/// </summary>
public class TraceabilityApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SigningKey = "traceability-tests-signing-key-not-used-anywhere-else";
    public const string Issuer = "wonrich-auth";
    public const string Audience = "wonrich-services";

    private const string DatabaseUser = "trc_app";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("wonrich")
        .WithUsername(DatabaseUser)
        .WithPassword("trc_test_pwd")
        .Build();

    public async Task InitializeAsync() => await _postgres.StartAsync();

    /// <summary>
    /// Runs a SQL script with psql inside the container against <paramref name="database"/>
    /// (created if missing), stopping at the first error: the way the pipeline applies the
    /// migration script to production.
    /// </summary>
    public async Task<ExecResult> RunScriptAsync(string database, string script)
    {
        var path = $"/tmp/{Guid.NewGuid():N}.sql";
        await _postgres.CopyAsync(Encoding.UTF8.GetBytes(script), path);
        return await _postgres.ExecAsync(
        [
            "sh", "-c",
            $"{{ psql -U {DatabaseUser} -d postgres -tAc \"SELECT 1 FROM pg_database WHERE datname = '{database}'\" | grep -q 1 "
            + $"|| psql -U {DatabaseUser} -d postgres -c 'CREATE DATABASE {database}'; }} "
            + $"&& psql -U {DatabaseUser} -d {database} -v ON_ERROR_STOP=1 -q -f {path}",
        ]);
    }

    /// <summary>Runs SQL with psql against <paramref name="database"/>, for checking what a script left. One line per row.</summary>
    public Task<ExecResult> QueryAsync(string database, string sql) =>
        _postgres.ExecAsync(["psql", "-U", DatabaseUser, "-d", database, "-v", "ON_ERROR_STOP=1", "-tA", "-c", sql]);

    async Task IAsyncLifetime.DisposeAsync() => await _postgres.DisposeAsync().AsTask();

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(config =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                // The host with only this module: the other modules' controllers and services are not loaded.
                ["Modules:Enabled"] = TraceabilityModule.Name,
                ["ConnectionStrings:Wonrich"] = _postgres.GetConnectionString(),
                // No broker in CI: the Kafka check reports Degraded, which is expected.
                ["Kafka:BootstrapServers"] = "localhost:1",
                // Nor should the consumers try to read from it; the handlers are tested directly.
                ["Kafka:Consumers:Enabled"] = "false",
                ["Auth:SigningKey"] = SigningKey,
                ["Auth:Issuer"] = Issuer,
                ["Auth:Audience"] = Audience,
            }));

        return base.CreateHost(builder);
    }
}

/// <summary>One PostgreSQL container shared by every test class in the collection.</summary>
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<TraceabilityApiFactory>
{
    public const string Name = "api";
}

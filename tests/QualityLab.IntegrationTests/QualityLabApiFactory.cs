using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
using QualityLab.Api;

namespace QualityLab.IntegrationTests;

/// <summary>
/// Starts a throwaway PostgreSQL 17 container and runs the real API against it.
/// EF Core migrations are applied by the app on startup, so every integration test
/// also proves the migrations run cleanly against an empty database.
/// </summary>
public class QualityLabApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("wonrich")
        .WithUsername("qls_app")
        .WithPassword("qls_test_pwd")
        .Build();

    public async Task InitializeAsync() => await _postgres.StartAsync();

    async Task IAsyncLifetime.DisposeAsync() => await _postgres.DisposeAsync().AsTask();

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(config =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                // The host with only this module: the other modules' controllers and services are not loaded.
                ["Modules:Enabled"] = QualityLabModule.Name,
                ["ConnectionStrings:Wonrich"] = _postgres.GetConnectionString(),
                // No broker in CI: the Kafka check reports Degraded, which is expected.
                ["Auth:SigningKey"] = "integration-tests-only-signing-key-0123456789abcdef0123456789",
                ["Kafka:BootstrapServers"] = "localhost:1",
                ["Kafka:Topics:BatchDeterminations"] = "wonrich.quality-lab.batch-determinations.v1",
                // The stage event listener would retry the missing broker for the whole test run.
                ["Kafka:StageEventListener:Enabled"] = "false"
            }));

        return base.CreateHost(builder);
    }
}

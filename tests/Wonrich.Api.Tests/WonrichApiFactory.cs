using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;

namespace Wonrich.Api.Tests;

/// <summary>
/// The whole host, all five modules, against a throwaway PostgreSQL 17 container. It starts in
/// Development, so every module applies its migrations to the empty database on startup.
/// </summary>
public sealed class WonrichApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SigningKey = "wonrich-api-tests-signing-key-0123456789abcdef";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("wonrich")
        .WithUsername("wonrich_app")
        .WithPassword("wonrich_test_pwd")
        .Build();

    public string ConnectionString => _postgres.GetConnectionString();

    public Task InitializeAsync() => _postgres.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(config =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Wonrich"] = _postgres.GetConnectionString(),
                ["Auth:SigningKey"] = SigningKey,
                // No broker: the producers fall back to their no-op versions, the Kafka checks report
                // Degraded, and nothing tries to consume.
                ["Kafka:BootstrapServers"] = "",
                ["Kafka:Consumers:Enabled"] = "false",
                ["Kafka:StageEventListener:Enabled"] = "false"
            }));

        return base.CreateHost(builder);
    }
}

/// <summary>One PostgreSQL container shared by every test class in the collection.</summary>
[CollectionDefinition(Name)]
public sealed class HostCollection : ICollectionFixture<WonrichApiFactory>
{
    public const string Name = "host";
}

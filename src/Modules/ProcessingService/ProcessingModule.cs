using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProcessingService.Api.Infrastructure;
using ProcessingService.Api.Infrastructure.Observability;
using ProcessingService.Application.Allocations;
using ProcessingService.Application.Kafka;
using ProcessingService.Application.MccDispatch;
using ProcessingService.Application.Outbox;
using ProcessingService.Application.ProcessingRuns;
using ProcessingService.Application.QualityTests;
using ProcessingService.Application.Stages;
using ProcessingService.Application.Tanks;
using ProcessingService.Infrastructure.Persistence;
using Wonrich.Hosting;
using Wonrich.Persistence;

namespace ProcessingService;

/// <summary>
/// The Processing module: factory tanks, tanker unloads, allocations, processing stages and holds.
/// </summary>
public static class ProcessingModule
{
    public const string Name = "processing";

    public static readonly WonrichModule Info = new(
        Name,
        "Processing",
        "Processing stage records for Wonrich Dairy production batches. Factory intake, lab panel, allocation, heating, cooling and product split.",
        typeof(ProcessingModule).Assembly);

    public static WebApplicationBuilder AddProcessingModule(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        services.AddWonrichModule(Info);

        // The processing schema of the shared Wonrich database. SCRUM-71: the module keeps its own
        // migration history in its schema. The host checks the connection string is set.
        var connectionString = configuration.GetConnectionString(WonrichDatabase.ConnectionStringName)!;
        services.AddDbContext<ProcessingDbContext>(options =>
            options.UseWonrichDatabase(connectionString, ProcessingDbContext.Schema));

        // SCRUM-56: most endpoints name their roles in [Authorize(Roles = ...)].
        services.AddProcessingAuthorization();

        services
            .AddOptions<FactoryOptions>()
            .Bind(configuration.GetSection(FactoryOptions.SectionName));

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IFactoryClock, FactoryClock>();

        // Domain services (SCRUM-61: tank management)
        services.AddScoped<ITankService, TankService>();
        services.AddScoped<ITankTemperatureLogService, TankTemperatureLogService>();

        // Validates dispatch notes against MCC & Intake's intake.dispatch_notes (a module query in Phase 3).
        services.AddScoped<IMccDispatchClient, RealMccDispatchClient>();

        // Processing runs: unload a bowser with dispatch validation, partial unloads via allocations.
        services.AddScoped<IProcessingRunService, ProcessingRunService>();

        // Polls intake.dispatch_notes every 30 s for the dispatch trace (read only).
        services.AddHostedService<MccDispatchSyncService>();

        // SCRUM-68: outbox pattern. The event is written to outbox_messages in the same transaction as
        // the record, then relayed to Kafka separately, so a rollback produces no event and a broker
        // outage does not fail the write.
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        if (string.IsNullOrWhiteSpace(configuration["Kafka:BootstrapServers"]))
        {
            // No Kafka: writes still succeed, and outbox rows stay Pending until Kafka is configured.
            services.AddSingleton<IKafkaProducer, NoOpKafkaProducer>();
        }
        else
        {
            services.AddSingleton<IKafkaProducer, KafkaProducer>();
        }

        // Relay: polls outbox_messages every 5 s, publishes to Kafka, retries, then marks Poisoned.
        services.AddHostedService<OutboxRelayService>();

        // Cleanup: daily delete of Processed rows past retention (Poisoned rows are kept for review).
        services.AddHostedService<OutboxCleanupService>();

        // Allocation from storing to mixing with batch code [day]-[product]-[letter].
        services.AddScoped<ITankAllocationService, TankAllocationService>();

        // Stages Heating -> Homogeniser -> Pasteuriser -> Cooling (SCRUM-65/66).
        services.AddScoped<IProcessingStageService, ProcessingStageService>();

        // Quality test mock until the Quality Lab module is queried directly (SCRUM-62/63), with the
        // 80 -> 75 -> 68 -> COB cascade.
        services.AddScoped<IQualityTestMockClient, MockQualityTestClient>();
        services.AddScoped<IQualityTestClient>(sp => sp.GetRequiredService<IQualityTestMockClient>());

        // Business metrics and correlation IDs on outgoing calls (SCRUM-90).
        services.AddProcessingObservability(configuration);

        services.AddHealthChecks()
            .AddWonrichDatabaseCheck<ProcessingDbContext>(Info)
            .AddCheck<KafkaConfigHealthCheck>(Info.KafkaCheckName());

        return builder;
    }

    /// <summary>
    /// Applies the module's migrations in Development and Staging (SCRUM-71). Production applies them
    /// before the deploy. Guarded on the provider, because the migrations are PostgreSQL-specific.
    /// </summary>
    public static WebApplication MapProcessingModule(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment() && !app.Environment.IsStaging())
        {
            return app;
        }

        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ProcessingDbContext>();
            if (db.Database.IsNpgsql())
            {
                db.Database.Migrate();
            }
        }
        catch (Exception ex)
        {
            app.Logger.LogWarning(ex, "Processing: auto-migrate skipped - database not reachable at startup. Apply with dotnet ef database update or restart when the database is reachable.");
        }

        return app;
    }
}

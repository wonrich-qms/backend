using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using QualityLab.Api.Application.Determinations;
using QualityLab.Api.Application.LabResults;
using QualityLab.Api.Application.Outbox;
using QualityLab.Api.Application.Panels;
using QualityLab.Api.Application.Sensory;
using QualityLab.Api.Application.Specs;
using QualityLab.Api.Health;
using QualityLab.Api.Infrastructure.Kafka;
using QualityLab.Api.Infrastructure.Persistence;
using QualityLab.Api.Infrastructure.Sync;
using QualityLab.Api.Observability;
using Wonrich.Hosting;
using Wonrich.Persistence;

namespace QualityLab.Api;

/// <summary>
/// The Quality Lab module: chemical panels, sensory evaluations, spec thresholds and the lab's final
/// determination for finished-product batches.
/// </summary>
public static class QualityLabModule
{
    public const string Name = "quality-lab";

    public static readonly WonrichModule Info = new(
        Name,
        "Quality Lab",
        "Wonrich Dairy — Quality Lab testing for finished-product batches.",
        typeof(QualityLabModule).Assembly);

    public static WebApplicationBuilder AddQualityLabModule(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        services.AddWonrichModule(Info);

        // The lab schema of the shared Wonrich database. The host checks the connection string is set.
        var connectionString = configuration.GetConnectionString(WonrichDatabase.ConnectionStringName)!;
        services.AddDbContext<QualityLabDbContext>(options =>
            options.UseWonrichDatabase(connectionString, QualityLabDbContext.Schema));

        services.TryAddSingleton(TimeProvider.System);

        // ── Application services ────────────────────────────────────────────────
        services.AddScoped<IChemicalPanelService, ChemicalPanelService>();
        services.AddScoped<ISensoryEvaluationService, SensoryEvaluationService>();
        services.AddScoped<ISpecThresholdService, SpecThresholdService>();
        services.AddScoped<IDeterminationService, DeterminationService>();
        services.AddScoped<ILabResultsService, LabResultsService>();

        // ── Kafka producer (SCRUM-24): BatchCleared / BatchFailed via transactional outbox ──
        services.AddHttpContextAccessor();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        if (string.IsNullOrWhiteSpace(configuration["Kafka:BootstrapServers"]))
            services.AddSingleton<IKafkaProducer, NoOpKafkaProducer>();
        else
            services.AddSingleton<IKafkaProducer, KafkaProducer>();
        services.AddHostedService<OutboxRelayService>();

        // ── Kafka consumer (ProcessingCompleted → work queue) ──────────────────
        services.AddHostedService<ProcessingCompletedConsumer>();

        // ── Processing DB sync (direct polling — works without Kafka) ───────────
        services.AddHostedService<ProcessingDbSyncService>();

        // ── Observability (SCRUM-111) ───────────────────────────────────────────
        // Passive listener on Processing's stage events: records correlation IDs across the
        // Kafka hop. Own consumer group, never commits offsets, so it takes no messages from
        // ProcessingCompletedConsumer. Disabled with Kafka:StageEventListener:Enabled=false.
        services.AddHostedService<StageEventListener>();

        // database failing = Unhealthy (deploy fails); Kafka failing = Degraded (deploy still passes).
        services.AddHealthChecks()
            .AddWonrichDatabaseCheck<QualityLabDbContext>(Info)
            .AddCheck<KafkaHealthCheck>(Info.KafkaCheckName(), failureStatus: HealthStatus.Degraded);

        return builder;
    }

    /// <summary>
    /// Applies the module's migrations in Development and Staging. Guarded on the provider, because
    /// the migrations are PostgreSQL-specific.
    /// </summary>
    public static WebApplication MapQualityLabModule(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment() && !app.Environment.IsStaging())
        {
            return app;
        }

        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<QualityLabDbContext>();
            if (db.Database.IsNpgsql())
            {
                db.Database.Migrate();
            }
        }
        catch (Exception ex)
        {
            app.Logger.LogWarning(ex, "Quality Lab: auto-migrate skipped — database not reachable at startup.");
        }

        return app;
    }
}

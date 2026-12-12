using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TraceabilityService.Api.Infrastructure;
using TraceabilityService.Api.Infrastructure.Persistence;
using TraceabilityService.Application;
using TraceabilityService.Health;
using TraceabilityService.Infrastructure.Kafka;
using Wonrich.Hosting;
using Wonrich.Persistence;

namespace TraceabilityService;

/// <summary>
/// The Traceability module: batch records, backward traces, the QC dashboard, batch search and the
/// consolidated audit trail, read from its own projection of the other modules' events.
/// </summary>
public static class TraceabilityModule
{
    public const string Name = "traceability";

    public static readonly WonrichModule Info = new(
        Name,
        "Traceability",
        "Batch records, backward traces and the QC dashboard for Wonrich Dairy, read from the Traceability read model.",
        typeof(TraceabilityModule).Assembly);

    public static WebApplicationBuilder AddTraceabilityModule(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        services.AddWonrichModule(Info);

        // The trace schema of the shared Wonrich database. One model per schema: a projection rebuild's
        // contexts map to its shadow schema (ProjectionTableScope), every other context to trace.
        // The host checks the connection string is set.
        var connectionString = configuration.GetConnectionString(WonrichDatabase.ConnectionStringName)!;
        services.AddDbContext<TraceabilityDbContext>(options =>
            options.UseWonrichDatabase(connectionString, TraceabilityDbContext.Schema)
                .ReplaceService<IModelCacheKeyFactory, TraceabilityModelCacheKeyFactory>());

        // ── Read model queries ───────────────────────────────────────────────────
        services.AddScoped<IBatchRecordService, BatchRecordService>();
        services.AddScoped<IBatchTraceService, BatchTraceService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IBatchSearchService, BatchSearchService>();
        services.AddScoped<IAuditTrailService, AuditTrailService>();
        services.AddScoped<IDeadLetterService, KafkaDeadLetterService>();
        services.AddScoped<IProjectionRebuildService, ProjectionRebuildService>();

        // ── Event consumers ──────────────────────────────────────────────────────
        // The other modules' events, delivered in this process from their outboxes. Each one: a
        // transaction per event with a duplicate check (EventProcessor). Handlers are per event type.
        services.AddLabDeterminationConsumer(configuration);
        services.AddProcessingConsumers(configuration);
        services.AddConsignmentTestedConsumer(configuration);

        // ── Upstream snapshots (MCC and Intake) ──────────────────────────────────
        // A new batch's snapshot is tried as soon as its event commits, then retried in the background
        // with backoff (Upstream), from the MCC and Intake module in this process. Idle in a host without it.
        services.AddUpstreamResolution(configuration);

        // "Today" for the dashboard is the date in Asia/Colombo.
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<FactoryCalendar>();

        // No token is 401; a valid token without the policy's role is 403.
        services.AddTraceabilityAuthorization();

        // database failing = Unhealthy (deploy fails); Kafka failing = Degraded (deploy still passes).
        services.AddHealthChecks()
            .AddWonrichDatabaseCheck<TraceabilityDbContext>(Info)
            .AddCheck<KafkaHealthCheck>(Info.KafkaCheckName(), failureStatus: HealthStatus.Degraded);

        return builder;
    }

    /// <summary>
    /// Applies the module's migrations in Development and Staging. Production applies the migration
    /// script from the pipeline before the deploy instead.
    /// </summary>
    public static WebApplication MapTraceabilityModule(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment() && !app.Environment.IsStaging())
        {
            return app;
        }

        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TraceabilityDbContext>();
            if (db.Database.IsNpgsql())
            {
                db.Database.Migrate();
            }
        }
        catch (Exception ex)
        {
            // Unreachable, or a migration failed. The exception says which.
            app.Logger.LogWarning(ex, "Traceability: auto-migrate failed: the database is unreachable or a migration could not be applied.");
        }

        return app;
    }
}

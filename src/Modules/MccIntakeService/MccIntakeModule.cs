using MccIntakeService.Api.Infrastructure;
using MccIntakeService.Application.Abstractions;
using MccIntakeService.Application.Consignments;
using MccIntakeService.Application.Dispatch;
using MccIntakeService.Application.Events;
using MccIntakeService.Application.Factory;
using MccIntakeService.Application.QualityTests;
using MccIntakeService.Application.Societies;
using MccIntakeService.Application.Sync;
using MccIntakeService.Application.Tanks;
using MccIntakeService.Application.Traceability;
using MccIntakeService.Configuration;
using MccIntakeService.Domain.Outbox;
using MccIntakeService.Infrastructure.Kafka;
using MccIntakeService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wonrich.Auth;
using Wonrich.Auth.Authorization;
using Wonrich.Events;
using Wonrich.Hosting;
using Wonrich.MccIntake.Contracts.Queries;
using Wonrich.Persistence;
using Wonrich.QualityPanel;

namespace MccIntakeService;

/// <summary>
/// The MCC and Intake module: societies, consignments, gate quality tests, chilling tanks, dispatch
/// notes and factory intake.
/// </summary>
public static class MccIntakeModule
{
    public const string Name = "mcc-intake";

    public static readonly WonrichModule Info = new(
        Name,
        "MCC & Intake",
        "Raw milk quality metrics, bowser dispatch notes, and factory-intake condition logging for Wonrich Dairy.",
        typeof(MccIntakeModule).Assembly);

    public static WebApplicationBuilder AddMccIntakeModule(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        services.AddWonrichModule(Info);

        // Centre operating parameters: daily intake cutoff and the zone its wall clock runs in (SCRUM-6).
        services
            .AddOptions<IntakeOptions>()
            .Bind(configuration.GetSection(IntakeOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Persistence (SCRUM-36): the intake schema of the shared Wonrich database. The host checks the
        // connection string is set.
        var connectionString = configuration.GetConnectionString(WonrichDatabase.ConnectionStringName)!;
        services.AddDbContext<MccIntakeDbContext>(options =>
            options.UseWonrichDatabase(connectionString, MccIntakeDbContext.Schema));

        services.AddScoped<IConsignmentReferenceGenerator, ConsignmentReferenceGenerator>();
        services.AddScoped<IConsignmentService, ConsignmentService>();
        services.AddScoped<ISocietyService, SocietyService>();
        services.AddScoped<IQualityTestService, QualityTestService>();
        services.AddScoped<ITankService, TankService>();
        services.AddScoped<IDispatchService, DispatchService>();
        // What the other modules read in the same process. Replace, not Add: a module registered
        // before this one may have put in the stand-in for a host without MCC and Intake.
        services.Replace(ServiceDescriptor.Scoped<IDispatchNoteQueries, DispatchNoteQueries>());
        services.Replace(ServiceDescriptor.Scoped<IFactoryBatchQueries, FactoryBatchQueries>());
        services.AddScoped<IFactoryIntakeService, FactoryIntakeService>();
        services.AddScoped<IBatchTraceService, BatchTraceService>();
        services.AddScoped<ISyncService, SyncService>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IIntakeClock, IntakeClock>();

        // Domain rule violations become ProblemDetails rather than 500s.
        services.AddExceptionHandler<DomainExceptionHandler>();

        // The roles behind the policies are the shared Wonrich set, so a token works across every module.
        services.AddWonrichAuthorization(policies => policies
            .Add(
                IntakePolicies.ManageSocieties,
                WonrichRoles.SystemAdministrator,
                WonrichRoles.MccManager)
            .Add(
                IntakePolicies.RegisterConsignments,
                WonrichRoles.SystemAdministrator,
                WonrichRoles.MccManager,
                WonrichRoles.IntakeOfficer)
            .Add(
                IntakePolicies.RecordQualityTests,
                WonrichRoles.SystemAdministrator,
                WonrichRoles.MccManager,
                WonrichRoles.IntakeOfficer,
                WonrichRoles.QualityAnalyst)
            .Add(
                // Tanks are plant. Adding one or taking it out of service is the manager's call, not the
                // gate officer's, who may still pour into the ones that are there.
                IntakePolicies.ManageTanks,
                WonrichRoles.SystemAdministrator,
                WonrichRoles.MccManager)
            .Add(
                IntakePolicies.PourToTanks,
                WonrichRoles.SystemAdministrator,
                WonrichRoles.MccManager,
                WonrichRoles.IntakeOfficer)
            .Add(
                // The bowser operator drives; the note is the manager's record of what left the centre.
                IntakePolicies.RecordDispatchNotes,
                WonrichRoles.SystemAdministrator,
                WonrichRoles.MccManager)
            .Add(
                IntakePolicies.ScreenFactoryArrivals,
                WonrichRoles.SystemAdministrator,
                WonrichRoles.FactoryIntakeOfficer,
                WonrichRoles.ProductionManager)
            .Add(
                IntakePolicies.TraceBatches,
                WonrichRoles.SystemAdministrator,
                WonrichRoles.ProductionManager,
                WonrichRoles.QualityAnalyst));

        // Quality test panel (SCRUM-50). Consumed from the shared library rather than reimplemented,
        // so the gate and the lab cannot reach different verdicts on the same readings.
        services.AddQualityPanel(configuration);

        // ConsignmentTested (SCRUM-141): every gate verdict is staged in outbox_messages in the same
        // SaveChanges as the verdict, and the host delivers it to the subscribing modules afterwards.
        services.AddHttpContextAccessor();
        services.TryAddSingleton(TimeProvider.System);
        services.Configure<ConsignmentTestedOptions>(configuration.GetSection(ConsignmentTestedOptions.SectionName));
        services.AddScoped<IConsignmentTestedOutbox, ConsignmentTestedOutbox>();
        services.AddOutboxRelay<MccIntakeDbContext, OutboxMessage>(Name, MccIntakeDbContext.Schema);
        if (string.IsNullOrWhiteSpace(configuration["Kafka:BootstrapServers"]))
        {
            services.AddSingleton<IKafkaProducer, NoOpKafkaProducer>();
        }
        else
        {
            services.AddSingleton<IKafkaProducer, KafkaProducer>();
        }

        services.AddHealthChecks().AddWonrichDatabaseCheck<MccIntakeDbContext>(Info);

        return builder;
    }

    /// <summary>
    /// Applies the module's migrations outside Production (SCRUM-36). Guarded on the provider: the
    /// migrations are PostgreSQL-specific, and the tests host the module over SQLite, where the schema
    /// is created directly.
    /// </summary>
    public static WebApplication MapMccIntakeModule(this WebApplication app)
    {
        if (app.Environment.IsProduction())
        {
            return app;
        }

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MccIntakeDbContext>();

        if (db.Database.IsNpgsql())
        {
            db.Database.Migrate();
        }

        return app;
    }
}

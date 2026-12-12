using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TraceabilityService.Api.Infrastructure.Persistence;
using TraceabilityService.Domain.Entities;
using Wonrich.Persistence;

namespace TraceabilityService.IntegrationTests;

/// <summary>
/// Runs the migrations down as well as up. Each test migrates its own database on the
/// shared PostgreSQL container, so rolling back never touches the one the API is using.
/// </summary>
[Collection(ApiCollection.Name)]
public class MigrationTests(TraceabilityApiFactory factory)
{
    private static readonly string[] AppendOnlyTriggers =
    [
        AuditEntriesAppendOnly.NoDeleteTrigger, AuditEntriesAppendOnly.NoTruncateTrigger, AuditEntriesAppendOnly.NoUpdateTrigger
    ];

    [Fact]
    public async Task Every_migration_rolls_back_with_data_present_and_reapplies()
    {
        await using var db = CreateContext("trc_down_all");
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync();

            // Rows in a child of a child, so Down has to drop the tables in foreign key order.
            await SeedBatchWithDeviationAsync(db);

            await migrator.MigrateAsync(Migration.InitialDatabase);

            // EF keeps its own history table; everything else must be gone, the trigger function too.
            Assert.Equal(["__EFMigrationsHistory"], await TablesAsync(db));
            Assert.Empty(await FunctionsAsync(db));
            Assert.Empty(await db.Database.GetAppliedMigrationsAsync());

            await migrator.MigrateAsync();

            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            Assert.Equal(AppendOnlyTriggers, await TriggersAsync(db));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task The_append_only_migration_rolls_back_on_its_own_and_reapplies()
    {
        await using var db = CreateContext("trc_down_append_only");
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync();
            Assert.Equal(AppendOnlyTriggers, await TriggersAsync(db));
            Assert.Equal([AuditEntriesAppendOnly.Function], await FunctionsAsync(db));

            // Back to the migration before it: the tables stay, the triggers and their function go.
            var migrations = db.Database.GetMigrations().ToList();
            var appendOnly = migrations.FindIndex(m => m.EndsWith("_MakeAuditEntriesAppendOnly", StringComparison.Ordinal));
            Assert.True(appendOnly > 0, "MakeAuditEntriesAppendOnly must come after the migration that creates audit_entries.");
            await migrator.MigrateAsync(migrations[appendOnly - 1]);

            Assert.Contains("audit_entries", await TablesAsync(db));
            Assert.Empty(await TriggersAsync(db));
            Assert.Empty(await FunctionsAsync(db));

            await migrator.MigrateAsync();

            Assert.Equal(AppendOnlyTriggers, await TriggersAsync(db));
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    /// <summary>A context on its own database, created by the first migration.</summary>
    private TraceabilityDbContext CreateContext(string database)
    {
        var appConnection = factory.Services.GetRequiredService<IConfiguration>()
            .GetConnectionString(WonrichDatabase.ConnectionStringName)
            ?? throw new InvalidOperationException("The factory did not set ConnectionStrings:Wonrich.");

        var connection = new NpgsqlConnectionStringBuilder(appConnection) { Database = database };

        var options = new DbContextOptionsBuilder<TraceabilityDbContext>()
            .UseWonrichDatabase(connection.ConnectionString, TraceabilityDbContext.Schema)
            .Options;

        return new TraceabilityDbContext(options);
    }

    private static async Task SeedBatchWithDeviationAsync(TraceabilityDbContext db)
    {
        var at = new DateTime(2026, 9, 19, 5, 40, 0, DateTimeKind.Utc);

        db.BatchRecords.Add(new BatchRecord
        {
            BatchId = "262-FM-B",
            ProductLine = "FM",
            Facility = "FACTORY-01",
            Status = BatchStatus.Failed,
            Completeness = TraceCompleteness.Complete,
            FirstEventAt = at,
            LastEventAt = at
        });

        var mcc = new TimelineEvent
        {
            BatchId = "262-FM-B",
            Checkpoint = Checkpoint.Mcc,
            EventType = "MccDispatchCreated",
            OccurredAt = at,
            IsDeviation = true,
            Payload = """{"temperatureC": 12.40}""",
            SourceEventId = Guid.NewGuid(),
            ContractVersion = "v1"
        };
        db.TimelineEvents.Add(mcc);
        await db.SaveChangesAsync();

        db.DeviationRecords.Add(new DeviationRecord
        {
            BatchId = "262-FM-B",
            TimelineEventId = mcc.Id,
            Checkpoint = Checkpoint.Mcc,
            OccurredAt = at,
            ReasonCode = "TemperatureHigh",
            Parameter = "TemperatureC",
            ObservedValue = 12.40m,
            Limit = 4.00m
        });
        await db.SaveChangesAsync();
    }

    private static Task<List<string>> TablesAsync(TraceabilityDbContext db) =>
        db.Database
            .SqlQuery<string>($"""
                SELECT table_name::text AS "Value"
                FROM information_schema.tables
                WHERE table_schema = {TraceabilityDbContext.Schema}
                ORDER BY table_name
                """)
            .ToListAsync();

    // Triggers the schema's tables have, leaving out the ones PostgreSQL makes for foreign keys.
    private static Task<List<string>> TriggersAsync(TraceabilityDbContext db) =>
        db.Database
            .SqlQuery<string>($"""
                SELECT t.tgname::text AS "Value"
                FROM pg_trigger AS t
                JOIN pg_class AS c ON c.oid = t.tgrelid
                JOIN pg_namespace AS n ON n.oid = c.relnamespace
                WHERE n.nspname = {TraceabilityDbContext.Schema} AND NOT t.tgisinternal
                ORDER BY t.tgname
                """)
            .ToListAsync();

    private static Task<List<string>> FunctionsAsync(TraceabilityDbContext db) =>
        db.Database
            .SqlQuery<string>($"""
                SELECT p.proname::text AS "Value"
                FROM pg_proc AS p
                JOIN pg_namespace AS n ON n.oid = p.pronamespace
                WHERE n.nspname = {TraceabilityDbContext.Schema}
                ORDER BY p.proname
                """)
            .ToListAsync();
}

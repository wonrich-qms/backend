using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using TraceabilityService.Api.Contracts;
using TraceabilityService.Api.Infrastructure.Persistence;
using TraceabilityService.Application;
using TraceabilityService.Domain.Entities;
using TraceabilityService.Infrastructure.Kafka;
using Wonrich.Persistence;
using Wonrich.Processing.Contracts.Events;

namespace TraceabilityService.IntegrationTests;

/// <summary>
/// A projection rebuild from events (SCRUM-140) against PostgreSQL: the shadow tables are built
/// in a schema of their own, the events are applied to them, aggregates included, and they change
/// places with the live tables. An app of its own on a database of its own, so the swap never
/// touches the tables the other tests use.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ProjectionRebuildTests(TraceabilityApiFactory factory)
{
    private const string Database = "trc_rebuild";
    private const string BatchId = "324-FM-R";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task A_rebuild_swaps_in_what_the_events_build_and_retires_the_old_tables()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString(WonrichDatabase.ConnectionStringName))
        {
            Database = Database,
        }.ConnectionString;

        try
        {
            await using var app = new RebuildApp(connectionString);

            // Starting the app migrates its database. One batch is there before the rebuild.
            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<TraceabilityDbContext>();
                var before = new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc);
                db.BatchRecords.Add(new BatchRecord
                {
                    BatchId = "305-FM-OLD", ProductLine = "FM", Facility = ProcessingEventApplier.DefaultFacility,
                    Status = BatchStatus.Processing, Completeness = TraceCompleteness.Partial,
                    FirstEventAt = before, LastEventAt = before,
                });
                await db.SaveChangesAsync();
            }

            var at = new DateTime(2026, 11, 20, 3, 0, 0, DateTimeKind.Utc);
            var allocated = new MilkAllocatedToMixingTankEvent
            {
                BatchId = BatchId, BatchCode = BatchId, DispatchNumber = "DN-TEST-REBUILD", AllocatedAtUtc = at, AllocatedBy = "tech-1",
            };

            ProjectionRebuildResultDto result;
            using (var scope = app.Services.CreateScope())
            {
                result = await scope.ServiceProvider.GetRequiredService<IProjectionRebuildService>().RebuildFromEventsAsync(
                    [StageEvent(allocated, at)],
                    new ProjectionRebuildRequest { ResolveUpstreamSnapshots = false },
                    new AuditRequester("admin", "SystemAdministrator", "test-rebuild"));
            }

            Assert.True(result.SwitchedOver);
            Assert.Equal((1, 1), (result.EventsProcessed, result.BatchesCount));
            Assert.StartsWith($"{TraceabilityDbContext.Schema}_old", result.RetiredSchema);

            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<TraceabilityDbContext>();

                // Live now: what the event built, its aggregate row and its processed message too.
                Assert.Equal([BatchId], await db.BatchRecords.Select(b => b.BatchId).ToListAsync());
                var counts = await db.DailyQualityAggregates.SingleAsync();
                Assert.Equal((1, 1), (counts.BatchCount, counts.PendingCount));
                Assert.Equal(1, await db.ProcessedMessages.CountAsync());

                // audit_entries never moved, and records the rebuild.
                Assert.Contains(AuditActions.ProjectionRebuilt, await db.AuditEntries.Select(a => a.Action).ToListAsync());

                // The old tables are kept in the retired schema; the shadow schema is gone.
                var retiredSchema = result.RetiredSchema!;
#pragma warning disable EF1002 // The schema name comes from the rebuild, not from input.
                var retired = await db.Database
                    .SqlQueryRaw<string>($"""SELECT "BatchId" AS "Value" FROM "{retiredSchema}".batch_records""")
                    .ToListAsync();
#pragma warning restore EF1002
                Assert.Equal(["305-FM-OLD"], retired);

                var schemas = await db.Database
                    .SqlQueryRaw<string>("SELECT nspname::text AS \"Value\" FROM pg_namespace WHERE nspname LIKE 'trace%' ORDER BY 1")
                    .ToListAsync();
                Assert.Equal([TraceabilityDbContext.Schema, retiredSchema], schemas);

                // A moved table keeps its index names, so later migrations still find them.
                var indexes = await db.Database
                    .SqlQueryRaw<string>("SELECT indexname::text AS \"Value\" FROM pg_indexes WHERE schemaname = 'trace' AND tablename = 'batch_records' ORDER BY 1")
                    .ToListAsync();
                Assert.Contains("IX_batch_records_DispatchRef", indexes);
                Assert.Contains("PK_batch_records", indexes);
            }
        }
        finally
        {
            await factory.QueryAsync("postgres", $"DROP DATABASE IF EXISTS {Database} WITH (FORCE)");
        }
    }

    // As Processing's relay sends it: the event type and ID as headers, the event as JSON.
    private static ConsumeResult<string, string> StageEvent(ProcessingEventBase processingEvent, DateTime at) => new()
    {
        Topic = "wonrich.processing.stage-events.v1",
        Partition = new Partition(0),
        Offset = new Offset(0),
        Message = new Message<string, string>
        {
            Key = processingEvent.BatchId,
            Value = JsonSerializer.Serialize(processingEvent, processingEvent.GetType(), Json),
            Timestamp = new Timestamp(at, TimestampType.CreateTime),
            Headers = new Headers
            {
                { ConsumedEvent.EventTypeHeader, Encoding.UTF8.GetBytes(processingEvent.GetType().Name) },
                { ConsumedEvent.EventIdHeader, Encoding.UTF8.GetBytes(processingEvent.EventId.ToString()) },
            },
        },
    };

    private sealed class RebuildApp(string connectionString) : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Modules:Enabled"] = TraceabilityModule.Name,
                    ["ConnectionStrings:Wonrich"] = connectionString,
                    ["Kafka:BootstrapServers"] = "localhost:1",
                    // A rebuild runs only with the consumers stopped.
                    ["Kafka:Consumers:Enabled"] = "false",
                    ["Auth:SigningKey"] = TraceabilityApiFactory.SigningKey,
                    ["Auth:Issuer"] = TraceabilityApiFactory.Issuer,
                    ["Auth:Audience"] = TraceabilityApiFactory.Audience,
                }));

            return base.CreateHost(builder);
        }
    }
}

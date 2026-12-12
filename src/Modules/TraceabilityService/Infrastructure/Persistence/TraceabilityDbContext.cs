using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TraceabilityService.Domain.Entities;
using Wonrich.Persistence;

namespace TraceabilityService.Api.Infrastructure.Persistence;

/// <summary>
/// The service's database context. Entity configurations live in the Configurations folder,
/// which OnModelCreating picks up automatically.
/// </summary>
public class TraceabilityDbContext(DbContextOptions<TraceabilityDbContext> options) : DbContext(options)
{
    /// <summary>The PostgreSQL schema holding this module's tables and migration history.</summary>
    public const string Schema = "trace";

    public DbSet<BatchRecord> BatchRecords => Set<BatchRecord>();
    public DbSet<TimelineEvent> TimelineEvents => Set<TimelineEvent>();
    public DbSet<UpstreamSnapshot> UpstreamSnapshots => Set<UpstreamSnapshot>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();
    public DbSet<DeviationRecord> DeviationRecords => Set<DeviationRecord>();
    public DbSet<LabDetermination> LabDeterminations => Set<LabDetermination>();
    public DbSet<PendingDispatchEvent> PendingDispatchEvents => Set<PendingDispatchEvent>();
    public DbSet<DailyQualityAggregate> DailyQualityAggregates => Set<DailyQualityAggregate>();
    public DbSet<DailyReasonCodeAggregate> DailyReasonCodeAggregates => Set<DailyReasonCodeAggregate>();
    public DbSet<DailySocietyAggregate> DailySocietyAggregates => Set<DailySocietyAggregate>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // A projection rebuild builds its tables in a schema of its own (ProjectionTableScope);
        // every other context uses trace.
        modelBuilder.HasDefaultSchema(ProjectionTableScope.Schema ?? Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TraceabilityDbContext).Assembly);

        if (!ProjectionTableScope.IncludeAuditEntries)
        {
            modelBuilder.Ignore<AuditEntry>();
        }
    }

    // audit_entries is append-only (SCRUM-138): an entry is added and never changed or removed.
    // Refused here for anything going through the change tracker; the table's triggers refuse
    // the rest (ExecuteUpdate, ExecuteDelete, raw SQL), so neither layer relies on the other.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RefuseAuditEntryChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RefuseAuditEntryChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void RefuseAuditEntryChanges()
    {
        var changed = ChangeTracker.Entries<AuditEntry>()
            .FirstOrDefault(e => e.State is EntityState.Modified or EntityState.Deleted);
        if (changed is not null)
        {
            throw new AuditEntryImmutableException(changed.Entity.Id, changed.State);
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Every timestamp is stored as UTC in a timestamp with time zone column. Npgsql writes
        // only UTC values to that type, so a value without a kind is taken as UTC. Read back, it
        // is marked UTC, so the API writes it with a Z, consistent with the timestamps parsed
        // from JSON payloads, which carry one. (The other modules leave theirs unmarked.)
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcConverter>();
    }

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => UtcDateTimeConverter.ToUtc(v),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}

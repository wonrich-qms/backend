using MccIntakeService.Domain.Consignments;
using MccIntakeService.Domain.Dispatch;
using MccIntakeService.Domain.Factory;
using MccIntakeService.Domain.Outbox;
using MccIntakeService.Domain.QualityTests;
using MccIntakeService.Domain.Societies;
using MccIntakeService.Domain.Sync;
using MccIntakeService.Domain.Tanks;
using MccIntakeService.Models;
using Microsoft.EntityFrameworkCore;
using Wonrich.Persistence;

namespace MccIntakeService.Infrastructure.Persistence;

/// <summary>Entity Framework context for the MCC &amp; Intake Service datastore (SCRUM-36).</summary>
public class MccIntakeDbContext : DbContext
{
    /// <summary>The PostgreSQL schema holding this module's tables and migration history.</summary>
    public const string Schema = "intake";

    public MccIntakeDbContext(DbContextOptions<MccIntakeDbContext> options) : base(options)
    {
    }

    public DbSet<Society> Societies => Set<Society>();

    public DbSet<Consignment> Consignments => Set<Consignment>();

    public DbSet<ConsignmentCan> ConsignmentCans => Set<ConsignmentCan>();

    /// <summary>Gate quality test panels (SCRUM-7); one per consignment.</summary>
    public DbSet<QualityTest> QualityTests => Set<QualityTest>();

    /// <summary>The centre's chilling tanks (SCRUM-52).</summary>
    public DbSet<ChillingTank> ChillingTanks => Set<ChillingTank>();

    /// <summary>Accepted consignments poured into tanks (SCRUM-52).</summary>
    public DbSet<TankPour> TankPours => Set<TankPour>();

    /// <summary>Temperature readings taken against the chilling tanks (SCRUM-52).</summary>
    public DbSet<TankTemperatureReading> TankTemperatureReadings => Set<TankTemperatureReading>();

    /// <summary>Bowser dispatch notes (SCRUM-8).</summary>
    public DbSet<DispatchNote> DispatchNotes => Set<DispatchNote>();

    /// <summary>The per-tank quantities each dispatch note drew.</summary>
    public DbSet<DispatchSource> DispatchSources => Set<DispatchSource>();

    /// <summary>Factory arrival screenings (SCRUM-9), recorded whether accepted or rejected.</summary>
    public DbSet<ArrivalScreening> ArrivalScreenings => Set<ArrivalScreening>();

    /// <summary>Production batches created by a passing arrival screening (SCRUM-9).</summary>
    public DbSet<Batch> Batches => Set<Batch>();

    /// <summary>Offline records already uploaded, so a replayed queue applies once (SCRUM-10).</summary>
    public DbSet<SyncedRecord> SyncedRecords => Set<SyncedRecord>();

    /// <summary>Events waiting to be relayed to Kafka, written with the record they describe (SCRUM-141).</summary>
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <summary>
    /// Chilling centres registered in the system (SCRUM-36). Distinct from <see cref="Society"/>:
    /// a centre is where milk is received, a society is who supplies it.
    /// </summary>
    public DbSet<MilkCollectionCenter> MilkCollectionCenters => Set<MilkCollectionCenter>();

    /// <summary>
    /// Instants (…AtUtc) are stored as UTC. A <see cref="DateOnly"/> needs nothing: PostgreSQL has
    /// a date type and Npgsql reads one back as a DateOnly.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.StoreDateTimesAsUtc();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MccIntakeDbContext).Assembly);

        // Brought over from the SCRUM-36 context this one replaced.
        modelBuilder.Entity<MilkCollectionCenter>(entity =>
        {
            entity.HasKey(centre => centre.Id);
            entity.Property(centre => centre.Name).IsRequired().HasMaxLength(200);
            entity.Property(centre => centre.Location).HasMaxLength(500);
            entity.Property(centre => centre.ContactNumber).HasMaxLength(20);
            entity.HasIndex(centre => centre.Code).IsUnique();
        });

        // Arrival and dispatch times are the factory's wall clock (…AtLocal), not instants.
        modelBuilder.StoreLocalTimesAsWallClock();
    }
}

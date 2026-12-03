using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Wonrich.Persistence;

/// <summary>
/// How DateTime values are stored in PostgreSQL.
/// <para>
/// An instant (CreatedAtUtc, TestedAtUtc) goes in a timestamp with time zone column as UTC.
/// Npgsql writes only UTC values to that type, so a value without a kind, such as a browser time
/// without a Z or a date from a query string, is taken as UTC, and a local one is converted.
/// </para>
/// <para>
/// A wall-clock time (ArrivedAtLocal) goes in a timestamp without time zone column unchanged.
/// </para>
/// <para>
/// Both come back without a kind, as they did from MySQL: UTC by name, not by a Z suffix. The
/// JSON the API returns keeps the format the frontend and the other modules already read.
/// </para>
/// </summary>
public static class UtcDateTimeConventions
{
    /// <summary>Call from <see cref="DbContext.ConfigureConventions" /> in each module's DbContext.</summary>
    public static ModelConfigurationBuilder StoreDateTimesAsUtc(this ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
        return configurationBuilder;
    }

    /// <summary>
    /// Keeps every DateTime whose name ends in "Local" as a wall-clock time. Call at the end of
    /// <see cref="DbContext.OnModelCreating" />, after the entities are configured.
    /// </summary>
    public static ModelBuilder StoreLocalTimesAsWallClock(this ModelBuilder modelBuilder)
    {
        var localTimes = modelBuilder.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetDeclaredProperties())
            .Where(property => property.Name.EndsWith("Local", StringComparison.Ordinal));

        foreach (var property in localTimes)
        {
            if (property.ClrType == typeof(DateTime))
            {
                property.SetValueConverter(new WallClockDateTimeConverter());
            }
            else if (property.ClrType == typeof(DateTime?))
            {
                property.SetValueConverter(new NullableWallClockDateTimeConverter());
            }
            else
            {
                continue;
            }

            property.SetColumnType("timestamp without time zone");
        }

        return modelBuilder;
    }
}

/// <summary>Writes an instant as UTC; reads it back without a kind.</summary>
public sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(value => ToUtc(value), value => DateTime.SpecifyKind(value, DateTimeKind.Unspecified))
    {
    }

    /// <summary>UTC as is, local converted, and a value without a kind taken as UTC.</summary>
    public static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };
}

/// <summary>The nullable form of <see cref="UtcDateTimeConverter" />.</summary>
public sealed class NullableUtcDateTimeConverter : ValueConverter<DateTime?, DateTime?>
{
    public NullableUtcDateTimeConverter()
        : base(
            value => value.HasValue ? (DateTime?)UtcDateTimeConverter.ToUtc(value.Value) : null,
            value => value.HasValue ? (DateTime?)DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified) : null)
    {
    }
}

/// <summary>Writes a wall-clock time without a kind, so Npgsql accepts it for timestamp without time zone.</summary>
public sealed class WallClockDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public WallClockDateTimeConverter()
        : base(value => DateTime.SpecifyKind(value, DateTimeKind.Unspecified), value => value)
    {
    }
}

/// <summary>The nullable form of <see cref="WallClockDateTimeConverter" />.</summary>
public sealed class NullableWallClockDateTimeConverter : ValueConverter<DateTime?, DateTime?>
{
    public NullableWallClockDateTimeConverter()
        : base(
            value => value.HasValue ? (DateTime?)DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified) : null,
            value => value)
    {
    }
}

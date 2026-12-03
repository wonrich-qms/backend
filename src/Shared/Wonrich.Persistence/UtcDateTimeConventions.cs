using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Wonrich.Persistence;

/// <summary>
/// Every DateTime is stored as UTC in a timestamp with time zone column. Npgsql writes only UTC
/// values to that type, so a value without a kind (a browser time without a Z, a date from a
/// query string) is taken as UTC and a local one is converted. Values read back are marked UTC.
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
}

/// <summary>Marks a DateTime as UTC on its way to and from the database.</summary>
public sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(value => ToUtc(value), value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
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
            value => value.HasValue ? UtcDateTimeConverter.ToUtc(value.Value) : value,
            value => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : value)
    {
    }
}

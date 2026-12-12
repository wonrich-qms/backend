using MccIntakeService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Wonrich.Persistence;

namespace MccIntakeService.Tests.Infrastructure;

/// <summary>
/// The rest of the suite runs on SQLite, which has no date or time types of its own and accepts a
/// DateTime of any kind. PostgreSQL, which every environment runs on, is strict: a timestamp with
/// time zone takes only UTC values, and a factory wall-clock time must not be shifted into one.
/// Building the model against Npgsql needs no server, so the column types are checked here rather
/// than left to QA.
/// </summary>
public class PostgreSqlMappingTests
{
    [Fact]
    public void Every_date_is_a_date_column()
    {
        var dates = Properties(typeof(DateOnly));

        Assert.NotEmpty(dates);
        Assert.All(dates, date => Assert.Equal("date", date.GetColumnType()));
    }

    [Fact]
    public void Every_wall_clock_time_is_a_timestamp_without_time_zone()
    {
        var localTimes = Properties(typeof(DateTime)).Where(IsWallClock).ToList();

        Assert.NotEmpty(localTimes);
        Assert.All(localTimes, time =>
        {
            Assert.Equal("timestamp without time zone", time.GetColumnType());
            Assert.True(
                time.GetValueConverter() is WallClockDateTimeConverter or NullableWallClockDateTimeConverter,
                $"{time.DeclaringType.DisplayName()}.{time.Name} would be shifted as if it were UTC.");
        });
    }

    [Fact]
    public void Every_other_DateTime_is_stored_as_UTC()
    {
        var instants = Properties(typeof(DateTime)).Where(property => !IsWallClock(property)).ToList();

        Assert.NotEmpty(instants);
        Assert.All(instants, instant =>
        {
            Assert.Equal("timestamp with time zone", instant.GetColumnType());
            Assert.True(
                instant.GetValueConverter() is UtcDateTimeConverter or NullableUtcDateTimeConverter,
                $"{instant.DeclaringType.DisplayName()}.{instant.Name} is not converted to UTC, "
                + "so Npgsql rejects any value without a kind.");
        });
    }

    private static bool IsWallClock(IProperty property) =>
        property.Name.EndsWith("Local", StringComparison.Ordinal);

    /// <summary>
    /// The model is built, not connected to: the connection string is never used. A real server would
    /// tie these tests to one being up.
    /// </summary>
    private static List<IProperty> Properties(Type clrType)
    {
        var options = new DbContextOptionsBuilder<MccIntakeDbContext>()
            .UseWonrichDatabase(WonrichDatabase.DesignTimeConnectionString, MccIntakeDbContext.Schema)
            .Options;

        using var context = new MccIntakeDbContext(options);

        return context.Model
            .GetEntityTypes()
            .SelectMany(entity => entity.GetProperties())
            .Where(property => (Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == clrType)
            .ToList();
    }
}

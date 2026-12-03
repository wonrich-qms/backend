namespace ProcessingService.Api.Infrastructure;

/// <summary>The factory's time zone, for its wall-clock dates (section Factory).</summary>
public sealed class FactoryOptions
{
    public const string SectionName = "Factory";
    public string TimeZoneId { get; set; } = "Asia/Colombo";
}

public interface IFactoryClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class FactoryClock : IFactoryClock
{
    private readonly TimeProvider _timeProvider;
    public FactoryClock(TimeProvider timeProvider) => _timeProvider = timeProvider;
    public DateTimeOffset UtcNow => _timeProvider.GetUtcNow();
}

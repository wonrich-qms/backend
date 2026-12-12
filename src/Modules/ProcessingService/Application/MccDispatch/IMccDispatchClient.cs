namespace ProcessingService.Application.MccDispatch;

/// <summary>
/// The MCC dispatch notes Processing unloads bowsers against: a dispatch must exist in MCC and Intake,
/// or the unload is refused. Read from the MCC and Intake module in the same process.
/// </summary>
public interface IMccDispatchClient
{
    Task<bool> ExistsAsync(string dispatchNumber, CancellationToken cancellationToken);
    Task<MccDispatchDto?> GetAsync(string dispatchNumber, CancellationToken cancellationToken);

    /// <summary>The newest dispatches that still have milk left to unload, for the unload screen's list.</summary>
    Task<IReadOnlyList<MccDispatchDto>> ListRecentAsync(int take, CancellationToken cancellationToken);
}

public sealed class MccDispatchDto
{
    public string Reference { get; set; } = string.Empty;
    public string BowserRegistration { get; set; } = string.Empty;
    public string DispatchDate { get; set; } = string.Empty;
    public decimal TotalQuantityLitres { get; set; }
    public string DispatchedBy { get; set; } = string.Empty;
    public DateTime RecordedAtUtc { get; set; }
}

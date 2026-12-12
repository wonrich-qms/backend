using MccIntakeService.Application.Dispatch;
using MccIntakeService.Application.Traceability;
using Microsoft.Extensions.DependencyInjection;
using ProcessingService.Application.MccDispatch;
using Wonrich.MccIntake.Contracts.Queries;

namespace Wonrich.Api.Tests;

/// <summary>
/// The modules read each other through queries in the same process (Phase 3 Stage 2), against
/// PostgreSQL, not through each other's tables or over HTTP.
/// </summary>
[Collection(HostCollection.Name)]
public sealed class ModuleQueryTests(WonrichApiFactory factory)
{
    [Fact]
    public async Task Processing_checks_dispatch_notes_with_the_mcc_and_intake_module()
    {
        await using var scope = factory.Services.CreateAsyncScope();

        Assert.IsType<DispatchNoteQueries>(scope.ServiceProvider.GetRequiredService<IDispatchNoteQueries>());
        Assert.False(await scope.ServiceProvider.GetRequiredService<IMccDispatchClient>()
            .ExistsAsync("DN-20260101-99", CancellationToken.None));
    }

    [Fact]
    public async Task Traceability_resolves_upstream_snapshots_with_the_mcc_and_intake_module()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var batches = scope.ServiceProvider.GetRequiredService<IFactoryBatchQueries>();

        Assert.IsType<FactoryBatchQueries>(batches);
        Assert.Empty(await batches.FindByDispatchNoteAsync("DN-20260101-99", CancellationToken.None));
        Assert.Null(await batches.TraceAsync("WR-20260101-99", CancellationToken.None));
    }
}

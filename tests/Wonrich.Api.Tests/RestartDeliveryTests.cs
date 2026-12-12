using Microsoft.AspNetCore.Hosting;
using Wonrich.Events;

namespace Wonrich.Api.Tests;

/// <summary>
/// Events saved but not yet delivered when the app stops are delivered when it starts again (Phase 3
/// done-when). A database of its own, so no other running host delivers them first.
/// </summary>
public sealed class RestartDeliveryTests(WonrichApiFactory factory) : IClassFixture<WonrichApiFactory>
{
    [Fact]
    public async Task Events_left_pending_when_the_app_stops_are_delivered_when_it_starts_again()
    {
        var flow = new EventFlow(dayOfYear: 312);

        // With delivery off, the app stands for one that stopped before delivering: the events are
        // saved with the run, and wait in the outbox. A stop part-way through a pass leaves them the
        // same, because the pass's transaction is rolled back.
        await using (var stopped = factory.WithWebHostBuilder(host => host.UseSetting("Outbox:RelayEnabled", "false")))
        {
            await flow.CompleteProcessingRunAsync(stopped.Services);
            Assert.Equal([OutboxMessageStatus.Pending, OutboxMessageStatus.Pending], await flow.ProcessingOutboxAsync(stopped.Services));
        }

        // Starting the app runs the poll's first pass at once.
        await using var restarted = factory.WithWebHostBuilder(_ => { });
        var services = restarted.Services;

        await EventFlow.EventuallyAsync(
            async () => (await flow.ProcessingOutboxAsync(services)).All(status => status == OutboxMessageStatus.Processed),
            "the pending events delivered");
        Assert.NotNull(await flow.WorkItemAsync(services));
        Assert.NotNull(await flow.TraceAsync(services));
    }
}

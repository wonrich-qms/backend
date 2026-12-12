using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Wonrich.Events;

/// <summary>
/// The poll: every PollSeconds each module's outbox is delivered, so an event the delivery after a
/// write missed (a subscriber failed, the app stopped, or nothing was written through a request)
/// still goes out. It also runs as the app starts, so events left pending by a stop are delivered
/// as soon as the app is back. A module whose outbox cannot be read, because the database is down
/// or its migrations are not applied yet, is tried less and less often, up to MaxRetryDelaySeconds.
/// </summary>
public sealed class OutboxDeliveryService(
    IEnumerable<IOutboxRelay> relays,
    IOptions<OutboxRelayOptions> options,
    TimeProvider time,
    ILogger<OutboxDeliveryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var all = relays.ToArray();
        if (all.Length == 0)
        {
            return;
        }

        var poll = TimeSpan.FromSeconds(Math.Max(1, options.Value.PollSeconds));
        var maxWait = Math.Max(poll.TotalSeconds, options.Value.MaxRetryDelaySeconds);
        var failures = new int[all.Length];
        var nextTry = new DateTimeOffset[all.Length];

        while (!stoppingToken.IsCancellationRequested)
        {
            for (var i = 0; i < all.Length; i++)
            {
                if (time.GetUtcNow() < nextTry[i])
                {
                    continue;
                }

                try
                {
                    await all[i].DeliverPendingAsync(stoppingToken);
                    failures[i] = 0;
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    failures[i]++;
                    var wait = TimeSpan.FromSeconds(Math.Min(poll.TotalSeconds * Math.Pow(2, Math.Min(failures[i] - 1, 16)), maxWait));
                    nextTry[i] = time.GetUtcNow() + wait;
                    logger.LogWarning(ex, "The {Module} outbox could not be delivered; trying again in {Seconds} s",
                        all[i].Module, wait.TotalSeconds);
                }
            }

            try
            {
                await Task.Delay(poll, time, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}

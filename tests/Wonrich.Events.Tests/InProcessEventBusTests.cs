using Microsoft.Extensions.Logging.Abstractions;

namespace Wonrich.Events.Tests;

/// <summary>
/// The bus hands an event to every subscriber that takes it; one failing never keeps it from the
/// others, and the delivery is rejected only when no retry could help.
/// </summary>
public sealed class InProcessEventBusTests
{
    private static readonly EventMessage Completed = new(
        "wonrich.processing.stage-events.v1", "265-FM-A", "ProcessingCompletedEvent", "{}",
        new Dictionary<string, string> { ["eventType"] = "ProcessingCompletedEvent" }, "corr-1");

    [Fact]
    public async Task Every_subscriber_that_takes_the_event_gets_it_and_no_other_does()
    {
        var lab = new Subscriber("lab", takes: true);
        var trace = new Subscriber("trace", takes: true);
        var other = new Subscriber("other", takes: false);

        var result = await Bus(lab, trace, other).PublishAsync(Completed, CancellationToken.None);

        Assert.Equal(DeliveryResult.Success, result);
        Assert.Equal((1, 1, 0), (lab.Handled, trace.Handled, other.Handled));
    }

    [Fact]
    public async Task One_subscriber_failing_fails_the_delivery_but_the_others_still_get_the_event()
    {
        var lab = new Subscriber("lab", takes: true, fails: new InvalidOperationException("database down"));
        var trace = new Subscriber("trace", takes: true);

        var result = await Bus(lab, trace).PublishAsync(Completed, CancellationToken.None);

        Assert.False(result.Delivered);
        Assert.False(result.Rejected);
        Assert.Equal("lab: InvalidOperationException: database down", result.Error);
        Assert.Equal(1, trace.Handled);
    }

    [Fact]
    public async Task It_is_rejected_only_when_every_subscriber_that_failed_rejected_it()
    {
        var rejects = new Subscriber("trace", takes: true, fails: new EventRejectedException("not JSON"));
        var down = new Subscriber("lab", takes: true, fails: new TimeoutException("slow"));

        var rejected = await Bus(rejects).PublishAsync(Completed, CancellationToken.None);
        var retried = await Bus(rejects, down).PublishAsync(Completed, CancellationToken.None);

        Assert.Equal((false, true), (rejected.Delivered, rejected.Rejected));
        Assert.Equal("trace rejected it: not JSON", rejected.Error);
        Assert.Equal((false, false), (retried.Delivered, retried.Rejected));
    }

    [Fact]
    public async Task An_event_no_subscriber_takes_is_delivered()
    {
        var result = await Bus(new Subscriber("other", takes: false)).PublishAsync(Completed, CancellationToken.None);

        Assert.True(result.Delivered);
    }

    private static InProcessEventBus Bus(params IEventSubscriber[] subscribers) =>
        new(subscribers, NullLogger<InProcessEventBus>.Instance);

    private sealed class Subscriber(string name, bool takes, Exception? fails = null) : IEventSubscriber
    {
        public int Handled { get; private set; }

        public string Name => name;

        public bool Handles(EventMessage message) => takes;

        public Task HandleAsync(EventMessage message, CancellationToken cancellationToken)
        {
            if (fails is not null)
            {
                throw fails;
            }

            Handled++;
            return Task.CompletedTask;
        }
    }
}

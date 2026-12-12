using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wonrich.Auth.Authorization;
using Wonrich.Events;

namespace Wonrich.Api.Admin;

/// <summary>
/// Events their subscribers could not take: after Outbox:MaxRetries failures, or at once when a
/// subscriber rejected one, an event is marked Poisoned in the outbox of the module that published
/// it, and holds nothing else up. Once the cause is fixed, requeue it and it is delivered again;
/// subscribers skip what they have already handled. System Administrators only.
/// </summary>
[ApiController]
[Route("api/admin/events/poisoned")]
[Authorize(Roles = WonrichRoles.SystemAdministrator)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class PoisonedEventsController(
    IEnumerable<IOutbox> outboxes,
    IEnumerable<IOutboxRelay> relays,
    ILogger<PoisonedEventsController> logger) : ControllerBase
{
    private const string ProblemJson = "application/problem+json";

    /// <summary>Lists the Poisoned events of every publishing module, or of one, most recently given up on first.</summary>
    /// <param name="module">Only this module's, e.g. processing.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">The Poisoned events, with why the last attempt failed.</response>
    /// <response code="404">No module of that name publishes events.</response>
    [HttpGet]
    [ProducesResponseType(typeof(List<PoisonedEvent>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, ProblemJson)]
    public async Task<ActionResult<List<PoisonedEvent>>> List([FromQuery] string? module, CancellationToken cancellationToken)
    {
        var selected = outboxes.Where(outbox => module is null || outbox.Module == module).ToList();
        if (selected.Count == 0 && module is not null)
        {
            return NoSuchModule(module);
        }

        var poisoned = new List<PoisonedEvent>();
        foreach (var outbox in selected)
        {
            poisoned.AddRange(await outbox.ListPoisonedAsync(cancellationToken));
        }

        return poisoned.OrderByDescending(e => e.FailedAtUtc).ToList();
    }

    /// <summary>
    /// Puts a Poisoned event back in its module's outbox with its attempts reset, and delivers it at
    /// once. The answer says how that went; if it failed, it is retried as any new event is.
    /// </summary>
    /// <param name="module">The module that published it, e.g. processing.</param>
    /// <param name="id">The event's outbox ID, from the list.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <response code="200">Requeued: the event's status after the delivery.</response>
    /// <response code="404">No such module, or no Poisoned event with that ID in its outbox.</response>
    [HttpPost("{module}/{id:guid}/requeue")]
    [ProducesResponseType(typeof(RequeueResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, ProblemJson)]
    public async Task<ActionResult<RequeueResult>> Requeue(string module, Guid id, CancellationToken cancellationToken)
    {
        var outbox = outboxes.FirstOrDefault(outbox => outbox.Module == module);
        if (outbox is null)
        {
            return NoSuchModule(module);
        }

        if (!await outbox.RequeueAsync(id, cancellationToken))
        {
            return Problem(
                title: "Poisoned event not found",
                detail: $"There is no Poisoned event {id} in the {module} outbox.",
                statusCode: StatusCodes.Status404NotFound);
        }

        logger.LogInformation("{User} requeued {Module} event {Id}", User.Identity?.Name, module, id);

        try
        {
            if (relays.FirstOrDefault(relay => relay.Module == module) is { } relay)
            {
                await relay.DeliverPendingAsync(cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Requeued all the same: the poll delivers it.
            logger.LogWarning(ex, "The {Module} outbox could not be delivered after requeuing {Id}", module, id);
        }

        var state = await outbox.FindAsync(id, cancellationToken);
        return new RequeueResult(module, id, state?.Status ?? OutboxMessageStatus.Pending, state?.Attempts ?? 0, state?.LastError);
    }

    private ObjectResult NoSuchModule(string module) => Problem(
        title: "Module not found",
        detail: $"No module named '{module}' publishes events. Those that do: {string.Join(", ", outboxes.Select(o => o.Module))}.",
        statusCode: StatusCodes.Status404NotFound);
}

/// <summary>A requeued event, after the delivery that followed.</summary>
/// <param name="Module">The module that published it.</param>
/// <param name="Id">The event's outbox ID.</param>
/// <param name="Status">Processed when every subscriber took it; Pending when one failed again and it will be retried.</param>
/// <param name="Attempts">Failed deliveries since it was requeued.</param>
/// <param name="LastError">Why the last attempt failed, if one did.</param>
public sealed record RequeueResult(string Module, Guid Id, string Status, int Attempts, string? LastError);

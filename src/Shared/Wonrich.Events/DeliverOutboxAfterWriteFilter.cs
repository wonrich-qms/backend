using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging;

namespace Wonrich.Events;

/// <summary>
/// Delivers every module's outbox as soon as a write succeeds, before its response is sent. The other
/// modules are then up to date when the caller reads them back, and nothing depends on a background
/// poll, which a host may pause between requests. A delivery that fails is logged and left to the
/// poll; it never fails the write, which is already committed.
/// </summary>
internal sealed class DeliverOutboxAfterWriteFilter(
    IEnumerable<IOutboxRelay> relays,
    ILogger<DeliverOutboxAfterWriteFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();

        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method)
            || (executed.Exception is not null && !executed.ExceptionHandled)
            || !Succeeded(executed.Result))
        {
            return;
        }

        var aborted = context.HttpContext.RequestAborted;
        foreach (var relay in relays)
        {
            try
            {
                await relay.DeliverPendingAsync(aborted);
            }
            catch (OperationCanceledException) when (aborted.IsCancellationRequested)
            {
                // The caller has gone; the poll delivers the rest.
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "The {Module} outbox could not be delivered after the write; the poll tries again", relay.Module);
            }
        }
    }

    // The status the result will send. A result without one, such as Ok(value), sends 200.
    private static bool Succeeded(IActionResult? result) => result is not IStatusCodeActionResult { StatusCode: >= 400 };
}

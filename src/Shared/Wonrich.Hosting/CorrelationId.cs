using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Wonrich.Hosting;

/// <summary>
/// The correlation ID every request carries in the <see cref="HeaderName"/> header. The host's
/// <see cref="CorrelationIdMiddleware"/> sets it once per request; modules read it with
/// <see cref="Of"/> to pass it on to outbox events and outgoing calls.
/// </summary>
public static partial class CorrelationId
{
    public const string HeaderName = "X-Correlation-ID";

    /// <summary>
    /// Whether a caller's value is safe to reuse: 1 to 64 letters, digits, hyphens or underscores.
    /// A header value ends up verbatim in every log line, so arbitrary text could forge or break entries.
    /// </summary>
    public static bool IsSafe(string? value) => value is not null && SafeId().IsMatch(value);

    /// <summary>The correlation ID of the request in <paramref name="context"/>, or null outside a request.</summary>
    public static string? Of(HttpContext? context) => context?.Items[HeaderName] as string;

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex SafeId();
}

/// <summary>
/// Gives every request a correlation ID: the caller's, if <see cref="CorrelationId.IsSafe"/>, otherwise
/// a new one. Stores it in <c>HttpContext.Items</c>, puts it on the logging scope of everything the
/// request logs, and returns it in the response header.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[CorrelationId.HeaderName].FirstOrDefault();

        var correlationId = CorrelationId.IsSafe(incoming) ? incoming! : Guid.NewGuid().ToString("N");

        context.Items[CorrelationId.HeaderName] = correlationId;

        // Set as the response starts rather than now: the exception handler clears the response
        // headers before writing its 500, and that is the response a caller most needs the ID on.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationId.HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(context);
        }
    }
}

public static class CorrelationIdApplicationBuilderExtensions
{
    /// <summary>Adds <see cref="CorrelationIdMiddleware"/>. Call first, so every later log line carries the ID.</summary>
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app) =>
        app.UseMiddleware<CorrelationIdMiddleware>();
}

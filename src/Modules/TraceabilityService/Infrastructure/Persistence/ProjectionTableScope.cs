using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace TraceabilityService.Api.Infrastructure.Persistence;

/// <summary>
/// Routes DbContexts created in the current async flow to a shadow projection, in a schema of
/// its own. Live requests have no scope and continue to use the trace schema.
/// </summary>
public static class ProjectionTableScope
{
    private sealed record ScopeState(string Schema, bool IncludeAuditEntries);
    private static readonly AsyncLocal<ScopeState?> Current = new();

    internal static string? Schema => Current.Value?.Schema;
    internal static bool IncludeAuditEntries => Current.Value?.IncludeAuditEntries ?? true;

    public static IDisposable Enter(string schema, bool includeAuditEntries = true)
    {
        var previous = Current.Value;
        Current.Value = new ScopeState(schema, includeAuditEntries);
        return new ScopeLease(previous);
    }

    private sealed class ScopeLease(ScopeState? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Current.Value = previous;
            _disposed = true;
        }
    }
}

/// <summary>EF must cache one model per schema; otherwise a scoped shadow context could use the live tables.</summary>
public sealed class TraceabilityModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime) => context is TraceabilityDbContext
        ? (context.GetType(), ProjectionTableScope.Schema, ProjectionTableScope.IncludeAuditEntries, designTime)
        : (object)(context.GetType(), designTime);
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Wonrich.Hosting;

/// <summary>
/// A module's database check (SCRUM-56, SCRUM-72): reachable, and its schema matches this build.
/// </summary>
/// <remarks>
/// <para>
/// Connectivity alone is not enough to call a module healthy. Production does not apply migrations
/// on startup, so a freshly provisioned environment can open a connection to a database that has none
/// of this build's tables in it. Reporting that as healthy would let a deployment gate pass over a
/// schema that cannot serve a single request.
/// </para>
/// <para>
/// Pending migrations are reported as Degraded rather than Unhealthy: the process is alive and the
/// database is reachable, so restarting it would not help; someone has to apply the migrations.
/// Degraded still returns HTTP 200, so a container probe does not begin a restart loop, while the
/// body says <c>"status":"Degraded"</c> and the deployment check looks for <c>"status":"Healthy"</c>.
/// </para>
/// </remarks>
public sealed class DatabaseHealthCheck<TContext>(IServiceScopeFactory scopes) : IHealthCheck
    where TContext : DbContext
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TContext>();

            if (!await db.Database.CanConnectAsync(cancellationToken))
            {
                return new HealthCheckResult(context.Registration.FailureStatus, "Database not reachable");
            }

            // Only a relational provider tracks migrations; some tests run on InMemory.
            if (!db.Database.IsRelational())
            {
                return HealthCheckResult.Healthy("Database reachable");
            }

            var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToArray();
            if (pending.Length > 0)
            {
                return HealthCheckResult.Degraded(
                    $"Database reachable, but {pending.Length} migration(s) have not been applied: {string.Join(", ", pending)}");
            }

            return HealthCheckResult.Healthy("Database reachable and schema up to date");
        }
        catch (Exception ex)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, "Database check failed", ex);
        }
    }
}

public static class DatabaseHealthCheckBuilderExtensions
{
    /// <summary>Adds a module's database check, named after the module: <c>quality-lab-database</c>.</summary>
    public static IHealthChecksBuilder AddWonrichDatabaseCheck<TContext>(this IHealthChecksBuilder builder, WonrichModule module)
        where TContext : DbContext =>
        builder.AddCheck<DatabaseHealthCheck<TContext>>(module.DatabaseCheckName());
}

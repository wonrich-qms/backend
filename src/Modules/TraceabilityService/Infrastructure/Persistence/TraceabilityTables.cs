using Microsoft.EntityFrameworkCore;

namespace TraceabilityService.Api.Infrastructure.Persistence;

/// <summary>
/// Quoted, schema-qualified table names for raw SQL, read from the context's model. In a
/// projection rebuild (<see cref="ProjectionTableScope"/>) the model maps to the shadow schema,
/// so raw SQL on the event path (aggregates, batch locks) must name its tables with this to
/// reach the same tables as the handlers' LINQ. The read endpoints only ever see the live
/// tables, and name trace in their SQL directly.
/// </summary>
public static class TraceabilityTables
{
    public static string TableOf<TEntity>(this TraceabilityDbContext db) where TEntity : class
    {
        var entityType = db.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"{typeof(TEntity).Name} is not mapped by this context.");

        return $"{Quote(entityType.GetSchema() ?? TraceabilityDbContext.Schema)}.{Quote(entityType.GetTableName()!)}";
    }

    private static string Quote(string identifier) => $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}

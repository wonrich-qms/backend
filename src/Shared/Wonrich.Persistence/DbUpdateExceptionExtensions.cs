using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Wonrich.Persistence;

/// <summary>Reads PostgreSQL's reason out of a failed save.</summary>
public static class DbUpdateExceptionExtensions
{
    /// <summary>
    /// True when PostgreSQL refused the save because it would break the named unique index or
    /// constraint (SQLSTATE 23505). PostgreSQL reports a unique index under its own name.
    /// </summary>
    public static bool IsUniqueViolation(this DbUpdateException exception, string constraintName) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres
        && string.Equals(postgres.ConstraintName, constraintName, StringComparison.Ordinal);
}

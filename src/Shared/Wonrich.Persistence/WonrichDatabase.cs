using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Wonrich.Persistence;

/// <summary>
/// The one PostgreSQL database the modules share. Each module keeps its tables, and its own
/// migration history, in a schema named after it.
/// </summary>
public static class WonrichDatabase
{
    /// <summary>The connection string every module reads: <c>ConnectionStrings:Wonrich</c>.</summary>
    public const string ConnectionStringName = "Wonrich";

    /// <summary>
    /// For the EF tools. Adding a migration builds the model without connecting; <c>dotnet ef
    /// database update</c> uses it against a local PostgreSQL unless <c>--connection</c> is given.
    /// </summary>
    public const string DesignTimeConnectionString =
        "Host=localhost;Port=5432;Database=wonrich;Username=postgres";

    /// <summary>Uses PostgreSQL and keeps the module's migration history in its own schema.</summary>
    public static DbContextOptionsBuilder UseWonrichDatabase(
        this DbContextOptionsBuilder options, string connectionString, string schema) =>
        options.UseNpgsql(connectionString, npgsql =>
            npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema));

    /// <inheritdoc cref="UseWonrichDatabase(DbContextOptionsBuilder, string, string)" />
    public static DbContextOptionsBuilder<TContext> UseWonrichDatabase<TContext>(
        this DbContextOptionsBuilder<TContext> options, string connectionString, string schema)
        where TContext : DbContext =>
        options.UseNpgsql(connectionString, npgsql =>
            npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema));
}

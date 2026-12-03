using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Wonrich.Persistence;

namespace MccIntakeService.Infrastructure.Persistence;

/// <summary>
/// Used by <c>dotnet ef</c> to build a context outside the running host, so migrations can be
/// added without a PostgreSQL server being reachable. Pass <c>--connection</c> to
/// <c>dotnet ef database update</c> to reach a database other than the local one.
/// </summary>
public sealed class MccIntakeDbContextFactory : IDesignTimeDbContextFactory<MccIntakeDbContext>
{
    public MccIntakeDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MccIntakeDbContext>()
            .UseWonrichDatabase(WonrichDatabase.DesignTimeConnectionString, MccIntakeDbContext.Schema)
            .Options;

        return new MccIntakeDbContext(options);
    }
}

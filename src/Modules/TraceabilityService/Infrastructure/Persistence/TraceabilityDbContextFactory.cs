using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Wonrich.Persistence;

namespace TraceabilityService.Api.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for EF Core migrations. Adding a migration does not connect; the
/// design-time connection string holds no credentials. Pass <c>--connection</c> to
/// <c>dotnet ef database update</c> to reach a database other than the local one.
/// </summary>
public class TraceabilityDbContextFactory : IDesignTimeDbContextFactory<TraceabilityDbContext>
{
    public TraceabilityDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TraceabilityDbContext>()
            .UseWonrichDatabase(WonrichDatabase.DesignTimeConnectionString, TraceabilityDbContext.Schema)
            .Options;

        return new TraceabilityDbContext(options);
    }
}

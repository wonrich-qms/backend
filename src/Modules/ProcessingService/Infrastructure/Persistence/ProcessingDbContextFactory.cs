using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Wonrich.Persistence;

namespace ProcessingService.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for EF migrations (SCRUM-71: migrations configured independently).
/// EF only needs the provider to add a migration; it does not connect. Pass <c>--connection</c> to
/// <c>dotnet ef database update</c> to reach a database other than the local one. There is no
/// password here on purpose (SonarQube rule S6703, secrets in code).
/// </summary>
public sealed class ProcessingDbContextFactory : IDesignTimeDbContextFactory<ProcessingDbContext>
{
    public ProcessingDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ProcessingDbContext>()
            .UseWonrichDatabase(WonrichDatabase.DesignTimeConnectionString, ProcessingDbContext.Schema)
            .Options;

        return new ProcessingDbContext(options);
    }
}

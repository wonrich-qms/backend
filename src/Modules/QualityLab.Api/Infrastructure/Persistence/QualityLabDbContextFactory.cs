using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Wonrich.Persistence;

namespace QualityLab.Api.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for EF Core migrations. Adding a migration does not connect; the
/// design-time connection string holds no credentials (SCRUM-107 AC2). Pass <c>--connection</c>
/// to <c>dotnet ef database update</c> to reach a database other than the local one.
/// </summary>
public class QualityLabDbContextFactory : IDesignTimeDbContextFactory<QualityLabDbContext>
{
    public QualityLabDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<QualityLabDbContext>()
            .UseWonrichDatabase(WonrichDatabase.DesignTimeConnectionString, QualityLabDbContext.Schema)
            .Options;

        return new QualityLabDbContext(options);
    }
}

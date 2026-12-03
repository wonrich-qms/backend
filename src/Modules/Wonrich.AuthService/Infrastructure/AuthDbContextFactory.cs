using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Wonrich.Persistence;

namespace Wonrich.AuthService.Infrastructure;

/// <summary>
/// Builds a context for the EF tools, so migrations can be added without a running PostgreSQL
/// server and without the real connection string being present.
/// </summary>
public sealed class AuthDbContextFactory : IDesignTimeDbContextFactory<AuthDbContext>
{
    public AuthDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseWonrichDatabase(WonrichDatabase.DesignTimeConnectionString, AuthDbContext.Schema)
            .Options;

        return new AuthDbContext(options);
    }
}

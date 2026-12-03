using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Wonrich.Auth;
using Wonrich.Auth.Authorization;
using Wonrich.AuthService.Application;
using Wonrich.AuthService.Controllers;
using Wonrich.AuthService.Infrastructure;
using Wonrich.Hosting;
using Wonrich.Persistence;

namespace Wonrich.AuthService;

/// <summary>
/// The Auth module: sign-in, token renewal and user accounts. Tokens are validated by the host's
/// shared authentication (AddWonrichAuthentication); this module issues them.
/// </summary>
public static class AuthModule
{
    public const string Name = "auth";

    public static readonly WonrichModule Info = new(
        Name,
        "Wonrich Authentication",
        "Sign-in, token renewal and user accounts for the Wonrich Dairy system.",
        typeof(AuthModule).Assembly);

    public static WebApplicationBuilder AddAuthModule(this WebApplicationBuilder builder)
    {
        var services = builder.Services;

        services.AddWonrichModule(Info);

        // Accounts and refresh tokens live in their own schema of the shared Wonrich database, apart
        // from every other module's tables. The host checks the connection string is set.
        var connectionString = builder.Configuration.GetConnectionString(WonrichDatabase.ConnectionStringName)!;
        services.AddDbContext<AuthDbContext>(options =>
            options.UseWonrichDatabase(connectionString, AuthDbContext.Schema));

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddScoped<IUserService, UserService>();

        services
            .AddOptions<SeedOptions>()
            .Bind(builder.Configuration.GetSection(SeedOptions.SectionName));

        // Account administration is the System Administrator's alone (SCRUM-45).
        services.AddWonrichAuthorization(policies => policies
            .Add(AuthPolicies.ManageUsers, WonrichRoles.SystemAdministrator));

        services.AddHealthChecks().AddWonrichDatabaseCheck<AuthDbContext>(Info);

        return builder;
    }

    /// <summary>
    /// Outside Production, applies the module's migrations and seeds the starter accounts into an
    /// empty user table (SCRUM-45). Never in Production: an account whose password is written in
    /// configuration is a development convenience, not a way to open a real centre.
    /// </summary>
    public static async Task<WebApplication> MapAuthModuleAsync(this WebApplication app)
    {
        if (app.Environment.IsProduction())
        {
            return app;
        }

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var seedOptions = scope.ServiceProvider.GetRequiredService<IOptions<SeedOptions>>().Value;

        if (db.Database.IsNpgsql())
        {
            await db.Database.MigrateAsync();
        }

        var seeded = await AuthDbSeeder.SeedAsync(db, seedOptions);

        if (seeded.Count > 0)
        {
            app.Logger.LogInformation(
                "Seeded {Count} starter accounts: {Accounts}", seeded.Count, string.Join(", ", seeded));
        }

        return app;
    }
}

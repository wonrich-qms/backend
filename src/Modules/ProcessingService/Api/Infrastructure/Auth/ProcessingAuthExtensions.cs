using Wonrich.Auth;
using Wonrich.Auth.Authorization;

namespace ProcessingService.Api.Infrastructure;

/// <summary>
/// Authorization for Processing (SCRUM-56). Tokens are validated by the shared Wonrich setup
/// (AddWonrichAuthentication), the same as in every other module; most endpoints name their roles
/// directly in [Authorize(Roles = ...)].
/// </summary>
public static class ProcessingAuthExtensions
{
    public static IServiceCollection AddProcessingAuthorization(this IServiceCollection services) =>
        services.AddWonrichAuthorization(policies => policies
            // Proves policy-based authorization with the ProcessingTechnician role (PingController).
            .Add(
                "ProcessingTechnician",
                WonrichRoles.ProcessingTechnician,
                WonrichRoles.SystemAdministrator,
                WonrichRoles.ProductionManager));

    public static IServiceCollection AddProcessingCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                      ?? new[] { "http://localhost:5173", "http://127.0.0.1:5173" };

        services.AddCors(options =>
        {
            options.AddPolicy("ProcessingCors", policy =>
            {
                policy.WithOrigins(origins)
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowCredentials();
            });
        });

        return services;
    }

    public static IApplicationBuilder UseProcessingCors(this IApplicationBuilder app)
    {
        return app.UseCors("ProcessingCors");
    }
}

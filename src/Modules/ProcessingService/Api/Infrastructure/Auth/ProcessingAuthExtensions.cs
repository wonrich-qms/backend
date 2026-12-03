using Wonrich.Auth;
using Wonrich.Auth.Authorization;

namespace ProcessingService.Api.Infrastructure;

/// <summary>
/// Authorization for Processing (SCRUM-56). Tokens are validated by the host's shared
/// authentication (AddWonrichAuthentication); most endpoints name their roles directly in
/// [Authorize(Roles = ...)].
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
}

using Microsoft.AspNetCore.Authorization;
using Wonrich.Auth;
using Wonrich.Auth.Authorization;

namespace TraceabilityService.Api.Infrastructure
{
    /// <summary>
    /// Authorization for Traceability. Tokens are validated by the shared Wonrich setup
    /// (AddWonrichAuthentication), the same as in every other module.
    /// </summary>
    public static class TraceabilityAuthExtensions
    {
        public static IServiceCollection AddTraceabilityAuthorization(this IServiceCollection services)
        {
            // Deny by default: any endpoint without [Authorize]/[AllowAnonymous] still needs a valid token.
            // Anonymous endpoints (/health, /version) opt out explicitly with .AllowAnonymous().
            services.AddAuthorizationBuilder()
                .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

            // No token is still 401; a valid token without one of these roles is 403.
            return services.AddWonrichAuthorization(policies => policies
                .Add(TraceabilityPolicies.QualityControl, WonrichRoles.QualityControlOfficer, WonrichRoles.SystemAdministrator)
                .Add(TraceabilityPolicies.AuditTrail, WonrichRoles.SystemAdministrator, WonrichRoles.QualityControlOfficer)
                .Add(TraceabilityPolicies.AdminOnly, WonrichRoles.SystemAdministrator));
        }
    }
}

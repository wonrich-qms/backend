using Wonrich.Auth;
using Wonrich.Auth.Authorization;

namespace TraceabilityService.Api.Infrastructure
{
    /// <summary>
    /// Authorization policies for Traceability. Tokens are validated by the host's shared
    /// authentication (AddWonrichAuthentication), and the host denies anonymous callers by default:
    /// any endpoint without [Authorize] or [AllowAnonymous] still needs a valid token.
    /// </summary>
    public static class TraceabilityAuthExtensions
    {
        public static IServiceCollection AddTraceabilityAuthorization(this IServiceCollection services) =>
            // No token is still 401; a valid token without one of these roles is 403.
            services.AddWonrichAuthorization(policies => policies
                .Add(TraceabilityPolicies.QualityControl, WonrichRoles.QualityControlOfficer, WonrichRoles.SystemAdministrator)
                .Add(TraceabilityPolicies.AuditTrail, WonrichRoles.SystemAdministrator, WonrichRoles.QualityControlOfficer)
                .Add(TraceabilityPolicies.AdminOnly, WonrichRoles.SystemAdministrator));
    }
}

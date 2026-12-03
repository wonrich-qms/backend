using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Wonrich.Auth.Authorization;
using TraceabilityService.Api.Infrastructure;

namespace TraceabilityService.UnitTests;

public class TraceabilityAuthExtensionsTests
{
    [Fact]
    public async Task Quality_control_policy_requires_exactly_quality_control_officer_or_system_administrator()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTraceabilityAuthorization();
        var provider = services.BuildServiceProvider().GetRequiredService<IAuthorizationPolicyProvider>();

        var policy = await provider.GetPolicyAsync(TraceabilityPolicies.QualityControl);

        Assert.NotNull(policy);
        var roles = Assert.Single(policy.Requirements.OfType<RolesAuthorizationRequirement>());
        Assert.Equal(
            [WonrichRoles.QualityControlOfficer, WonrichRoles.SystemAdministrator],
            roles.AllowedRoles.Order());
    }

    [Fact]
    public async Task Admin_only_policy_requires_exactly_system_administrator()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTraceabilityAuthorization();
        var provider = services.BuildServiceProvider().GetRequiredService<IAuthorizationPolicyProvider>();

        var policy = await provider.GetPolicyAsync(TraceabilityPolicies.AdminOnly);

        Assert.NotNull(policy);
        var roles = Assert.Single(policy.Requirements.OfType<RolesAuthorizationRequirement>());
        Assert.Equal(
            [WonrichRoles.SystemAdministrator],
            roles.AllowedRoles.Order());
    }
}

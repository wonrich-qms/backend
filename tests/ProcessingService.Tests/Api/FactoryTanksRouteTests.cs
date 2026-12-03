using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ProcessingService.Tests.Support;
using Xunit;

namespace ProcessingService.Tests.Api;

/// <summary>
/// Factory tanks moved from api/tanks to api/factory-tanks, because api/tanks is MCC and Intake's
/// chilling tanks and both modules run in one host. Read from the routing table, so the answer does
/// not depend on whether the database is reachable or a token is sent.
/// </summary>
public sealed class FactoryTanksRouteTests : IClassFixture<ProcessingApiFactory>
{
    private readonly ProcessingApiFactory _factory;

    public FactoryTanksRouteTests(ProcessingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void Factory_tanks_are_routed_under_api_factory_tanks_and_nothing_under_api_tanks()
    {
        var routes = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText ?? string.Empty)
            .ToList();

        Assert.Contains("api/factory-tanks", routes);
        Assert.Contains("api/factory-tanks/{tankId:guid}/temperature-logs", routes);
        Assert.DoesNotContain(routes, route => route.StartsWith("api/tanks", StringComparison.OrdinalIgnoreCase));
    }
}

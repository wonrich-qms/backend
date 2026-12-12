using System.Net;
using Xunit;

namespace TraceabilityService.IntegrationTests;

/// <summary>
/// The endpoints that opt out of the deny-by-default policy: container probes carry no token.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AnonymousEndpointTests
{
    private readonly TraceabilityApiFactory _factory;

    public AnonymousEndpointTests(TraceabilityApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Health_without_token_returns_200()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Healthy", await response.Content.ReadAsStringAsync());
    }
}

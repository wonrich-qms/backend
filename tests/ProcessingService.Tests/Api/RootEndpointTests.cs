using ProcessingService.Tests.Support;
using System.Net;
using Xunit;

namespace ProcessingService.Tests.Api;

/// <summary>
/// SCRUM-105: staging root URL returned 404 because no route was mapped at "/".
/// Proves: GET / is anonymous, returns 200 and the host's descriptor, listing this module and pointing at /health.
/// </summary>
public sealed class RootEndpointTests : IClassFixture<ProcessingApiFactory>
{
    private readonly ProcessingApiFactory _factory;

    public RootEndpointTests(ProcessingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Root_without_token_returns_200_with_service_descriptor()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Wonrich QMS API", body);
        Assert.Contains("\"processing\"", body);
        Assert.Contains("/health", body);
    }
}

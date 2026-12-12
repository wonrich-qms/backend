namespace QualityLab.IntegrationTests;

/// <summary>SCRUM-111: correlation IDs, through the real HTTP pipeline.</summary>
public class ObservabilityTests(QualityLabApiFactory factory) : IClassFixture<QualityLabApiFactory>
{
    [Fact]
    public async Task Correlation_id_from_the_caller_is_echoed_back()
    {
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("X-Correlation-ID", "scrum111-test-0001");

        var response = await client.SendAsync(request);

        Assert.Equal("scrum111-test-0001", response.Headers.GetValues("X-Correlation-ID").Single());
    }

    [Fact]
    public async Task Correlation_id_is_generated_when_missing()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        var id = response.Headers.GetValues("X-Correlation-ID").Single();
        Assert.Matches("^[0-9a-f]{32}$", id);
    }

    [Fact]
    public async Task Malformed_correlation_id_is_replaced_not_trusted()
    {
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.TryAddWithoutValidation("X-Correlation-ID", "abc def <script>");

        var response = await client.SendAsync(request);

        var id = response.Headers.GetValues("X-Correlation-ID").Single();
        Assert.Matches("^[0-9a-f]{32}$", id);
    }
}

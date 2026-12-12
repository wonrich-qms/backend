using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Wonrich.Api.Admin;
using Wonrich.Auth.Authorization;
using Wonrich.Auth.Tokens;
using Wonrich.Events;

namespace Wonrich.Api.Tests;

/// <summary>
/// Events that could not be delivered (Phase 3 Stage 3): listed for a System Administrator across the
/// publishing modules, and requeued into delivery at once.
/// </summary>
[Collection(HostCollection.Name)]
public sealed class PoisonedEventsTests(WonrichApiFactory factory)
{
    private const string Poisoned = "/api/admin/events/poisoned";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Only_a_system_administrator_may_see_or_requeue_them()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Poisoned)).StatusCode);

        var officer = Client(WonrichRoles.QualityControlOfficer);
        Assert.Equal(HttpStatusCode.Forbidden, (await officer.GetAsync(Poisoned)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await officer.PostAsync($"{Poisoned}/processing/{Guid.NewGuid()}/requeue", null)).StatusCode);
    }

    [Fact]
    public async Task A_requeued_event_is_delivered_at_once_and_reaches_the_other_modules()
    {
        var flow = new EventFlow(dayOfYear: 313);
        await flow.CompleteProcessingRunAsync(factory.Services, poisoned: true);
        var admin = Client(WonrichRoles.SystemAdministrator);

        var mine = (await admin.GetFromJsonAsync<List<PoisonedEvent>>($"{Poisoned}?module=processing", Json))!
            .Where(e => e.Key == flow.BatchCode)
            .OrderBy(e => e.EventType == "MilkAllocatedToMixingTankEvent" ? 0 : 1)
            .ToList();
        Assert.Equal(["MilkAllocatedToMixingTankEvent", "ProcessingCompletedEvent"], mine.Select(e => e.EventType).ToList());
        Assert.All(mine, e => Assert.Equal(("processing", 20, EventFlow.SimulatedFailure), (e.Module, e.Attempts, e.LastError)));
        Assert.Null(await flow.WorkItemAsync(factory.Services));

        foreach (var poisoned in mine)
        {
            var response = await admin.PostAsync($"{Poisoned}/processing/{poisoned.Id}/requeue", null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var result = (await response.Content.ReadFromJsonAsync<RequeueResult>(Json))!;
            Assert.Equal((OutboxMessageStatus.Processed, 0), (result.Status, result.Attempts));
        }

        Assert.NotNull(await flow.WorkItemAsync(factory.Services));
        Assert.NotNull(await flow.TraceAsync(factory.Services));
        Assert.DoesNotContain(
            (await admin.GetFromJsonAsync<List<PoisonedEvent>>(Poisoned, Json))!,
            e => e.Key == flow.BatchCode);
    }

    [Fact]
    public async Task Requeuing_an_event_that_is_not_poisoned_or_in_an_unknown_module_is_not_found()
    {
        var admin = Client(WonrichRoles.SystemAdministrator);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"{Poisoned}/processing/{Guid.NewGuid()}/requeue", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"{Poisoned}/no-such-module/{Guid.NewGuid()}/requeue", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Poisoned}?module=auth")).StatusCode);
    }

    // A token from the host's own issuer, as Auth's login gives.
    private HttpClient Client(string role)
    {
        var token = factory.Services.GetRequiredService<IAccessTokenIssuer>()
            .Issue(new TokenSubject("events-test", "events.test", null, role)).AccessToken;
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Wonrich.Events.Tests;

/// <summary>
/// After a successful write, and before its response, every module's outbox is delivered; after a
/// read or a refused write, nothing is. A delivery that fails never fails the write.
/// </summary>
public sealed class DeliverOutboxAfterWriteFilterTests : IAsyncLifetime
{
    private readonly CountingRelay _relay = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers().AddApplicationPart(typeof(WritesController).Assembly);
        builder.Services.AddSingleton<IOutboxRelay>(_relay);
        builder.Services.AddWonrichEvents(builder.Configuration);

        // Only the delivery after a write is under test, not the poll.
        builder.Services.Remove(builder.Services.Single(service =>
            !service.IsKeyedService && service.ImplementationType == typeof(OutboxDeliveryService)));

        _app = builder.Build();
        _app.MapControllers();
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task A_successful_write_delivers_the_outbox_before_its_response()
    {
        var response = await _client.PostAsync("/writes", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, _relay.Calls);
    }

    [Fact]
    public async Task A_read_delivers_nothing()
    {
        var response = await _client.GetAsync("/writes");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, _relay.Calls);
    }

    [Fact]
    public async Task A_refused_write_delivers_nothing()
    {
        var response = await _client.PostAsync("/writes/refused", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, _relay.Calls);
    }

    [Fact]
    public async Task A_delivery_that_fails_leaves_the_write_successful()
    {
        _relay.Fails = true;

        var response = await _client.DeleteAsync("/writes");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(1, _relay.Calls);
    }

    private sealed class CountingRelay : IOutboxRelay
    {
        private int _calls;

        public int Calls => _calls;

        public bool Fails { get; set; }

        public string Module => "test";

        public Task<int> DeliverPendingAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            if (Fails)
            {
                throw new InvalidOperationException("The database is down.");
            }

            return Task.FromResult(0);
        }
    }
}

[ApiController]
[Route("writes")]
public sealed class WritesController : ControllerBase
{
    [HttpGet]
    public IActionResult Read() => Ok(new { pending = 0 });

    [HttpPost]
    public IActionResult Save() => Ok(new { saved = true });

    [HttpPost("refused")]
    public IActionResult Refuse() => BadRequest();

    [HttpDelete]
    public IActionResult Remove() => NoContent();
}

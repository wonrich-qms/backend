using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Wonrich.Api.Tests;

/// <summary>
/// The five modules in one host (Phase 2 done-when): every module's database healthy, every old
/// endpoint at its old path, no two endpoints on the same method and route, and one Swagger document
/// per module, plus the host's own.
/// </summary>
[Collection(HostCollection.Name)]
public sealed class HostTests(WonrichApiFactory factory)
{
    private static readonly string[] Modules = ["auth", "mcc-intake", "processing", "quality-lab", "traceability"];

    [Fact]
    public async Task Health_reports_every_modules_database_healthy()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var checks = json.RootElement.GetProperty("checks").EnumerateArray()
            .ToDictionary(check => check.GetProperty("name").GetString()!, check => check.GetProperty("status").GetString());

        Assert.All(Modules, module => Assert.Equal("Healthy", checks[$"{module}-database"]));
    }

    [Fact]
    public void Every_endpoint_from_before_the_merge_is_at_its_path()
    {
        var routes = Routes(factory.Services).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = ExpectedRoutes.All.Where(route => !routes.Contains(route)).ToList();

        Assert.True(missing.Count == 0, "Missing endpoints:\n" + string.Join("\n", missing));
    }

    // A clash between modules would fail at request time with an ambiguous match, so it fails here instead.
    [Fact]
    public void No_two_endpoints_share_a_method_and_route()
    {
        var clashes = Routes(factory.Services)
            .GroupBy(route => route, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key} ({group.Count()} endpoints)")
            .ToList();

        Assert.True(clashes.Count == 0, "Endpoints sharing a method and route:\n" + string.Join("\n", clashes));
    }

    [Fact]
    public async Task Every_controller_endpoint_is_in_exactly_one_swagger_document()
    {
        var client = factory.CreateClient();
        var documents = new Dictionary<string, JsonElement>();
        // The modules' documents, and the host's own for its administration endpoints.
        foreach (var document in Modules.Append("admin"))
        {
            var response = await client.GetAsync($"/swagger/{document}/swagger.json");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            documents[document] = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("paths");
        }

        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .SelectMany(endpoint => endpoint.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods
                .Select(method => (Path: SwaggerPath(endpoint.RoutePattern.RawText!), Method: method.ToLowerInvariant())))
            .ToList();

        Assert.NotEmpty(endpoints);
        Assert.All(endpoints, endpoint =>
        {
            var documentedIn = documents
                .Where(document => document.Value.TryGetProperty(endpoint.Path, out var path)
                    && path.TryGetProperty(endpoint.Method, out _))
                .Select(document => document.Key)
                .ToList();

            Assert.True(documentedIn.Count == 1,
                $"{endpoint.Method} {endpoint.Path} is in {documentedIn.Count} documents: {string.Join(", ", documentedIn)}");
        });
    }

    [Fact]
    public async Task Root_version_and_health_answer_without_a_token()
    {
        var client = factory.CreateClient();

        var root = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, root.StatusCode);
        using var descriptor = JsonDocument.Parse(await root.Content.ReadAsStringAsync());
        Assert.Equal(Modules, descriptor.RootElement.GetProperty("modules").EnumerateArray().Select(m => m.GetString()));

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/version")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    [Fact]
    public async Task Anything_else_without_a_token_is_refused()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/consignments")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/Me")).StatusCode);
        // No endpoint at all still needs a token: the fallback policy denies by default.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/no-such-route")).StatusCode);
    }

    [Fact]
    public async Task Responses_carry_a_correlation_id_and_reuse_a_safe_one_from_the_caller()
    {
        var client = factory.CreateClient();

        var request = new HttpRequestMessage(HttpMethod.Get, "/version");
        request.Headers.Add("X-Correlation-ID", "host-test-1");
        var echoed = await client.SendAsync(request);

        Assert.Equal("host-test-1", echoed.Headers.GetValues("X-Correlation-ID").Single());
    }

    [Fact]
    public void Modules_enabled_runs_only_the_named_module()
    {
        using var labOnly = factory.WithWebHostBuilder(builder => builder.UseSetting("Modules:Enabled", "quality-lab"));

        var routes = Routes(labOnly.Services).ToList();

        Assert.Contains("GET api/lab-results", routes);
        Assert.DoesNotContain(routes, route => route.Contains("api/consignments", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(routes, route => route.Contains("api/auth/", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Modules_enabled_with_an_unknown_name_stops_start_up()
    {
        using var misnamed = factory.WithWebHostBuilder(builder => builder.UseSetting("Modules:Enabled", "quality-labs"));

        var error = Assert.ThrowsAny<Exception>(() => misnamed.Services);

        Assert.Contains("Modules:Enabled", error.ToString());
    }

    // Swagger writes a route without its constraints: api/users/{id:guid} is /api/users/{id}.
    private static string SwaggerPath(string template) =>
        "/" + Regex.Replace(template.TrimStart('/'), @"\{(\w+)(:[^}]*)?\}", "{$1}");

    // "METHOD route" for every endpoint; endpoints that take any method (such as /health) show "*".
    private static IEnumerable<string> Routes(IServiceProvider services) =>
        services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .SelectMany(endpoint =>
            {
                var template = endpoint.RoutePattern.RawText?.Trim('/') ?? string.Empty;
                var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["*"];
                return methods.Select(method => $"{method} {template}");
            });
}

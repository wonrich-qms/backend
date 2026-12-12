using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;
using Wonrich.Api.Swagger;
using Wonrich.Auth;
using Wonrich.Events;
using Wonrich.Hosting;
using Wonrich.Persistence;

namespace Wonrich.Api;

/// <summary>
/// What the host owns on behalf of every module: controllers and JSON, ProblemDetails, one token
/// validation, deny-by-default authorization, correlation IDs, events between the modules, Swagger,
/// /health, /version and the root.
/// </summary>
internal static class WonrichApiExtensions
{
    private const string BearerScheme = AuthorizationOperationFilter.BearerScheme;

    /// <summary>The Swagger document of the host's own endpoints, which span the modules.</summary>
    public const string AdminDocument = "admin";

    private static readonly System.Reflection.Assembly HostAssembly = typeof(WonrichApiExtensions).Assembly;

    /// <summary>Registers the host's services. Call before any module's Add method.</summary>
    public static WebApplicationBuilder AddWonrichApi(this WebApplicationBuilder builder)
    {
        // Every module reads this one connection string, so it is checked once, here.
        if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString(WonrichDatabase.ConnectionStringName)))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:Wonrich is not configured. Copy "
                + "src/Wonrich.Api/appsettings.Development.template.json to appsettings.Development.json "
                + "for local development, or set ConnectionStrings__Wonrich in the environment.");
        }

        var services = builder.Services;

        services.AddControllers()
            // Controllers come only from the modules that register themselves (AddWonrichModule), so
            // the parts the framework found in the host's references are cleared before they do.
            .ConfigureApplicationPartManager(manager => manager.ApplicationParts.Clear())
            // The host's own administration endpoints (Admin/), which span the modules.
            .AddApplicationPart(HostAssembly)
            // Enums travel as their names, so the API stays readable and does not break when a value
            // is inserted.
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddProblemDetails();

        // Events between the modules, in this process: each publishing module's outbox is delivered right
        // after a successful write, before the response, and by a poll every few seconds (Outbox section).
        services.AddWonrichEvents(builder.Configuration);

        // One token validation for every module (SCRUM-34): the signing key is one setting, Auth:SigningKey.
        services.AddWonrichAuthentication(builder.Configuration);

        // Deny by default: an endpoint without [Authorize] or [AllowAnonymous] still needs a valid token.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        // Each module adds its own checks, named after it (quality-lab-database).
        services.AddHealthChecks();

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            // The scheme Swagger UI's Authorize button fills in.
            options.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Access token from POST /api/auth/login. Paste the token only."
            });

            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerScheme, document)] = []
            });

            // A property whose type is another schema (an enum, a nested DTO) keeps its own comment:
            // OpenAPI 3.0 allows no description beside a bare $ref.
            options.UseAllOfToExtendReferenceSchemas();

            // string is required-not-null and string? nullable, as the nullable annotations say.
            options.SupportNonNullableReferenceTypes();
        });

        // One Swagger document per module, built from that module's controllers.
        services.AddOptions<SwaggerGenOptions>().Configure<IEnumerable<WonrichModule>>((options, modules) =>
        {
            var registered = modules.ToList();

            options.SwaggerDoc(AdminDocument, new OpenApiInfo
            {
                Title = "Administration",
                Version = "v1",
                Description = "The host's own endpoints, across the modules: events that could not be delivered."
            });

            var hostXmlPath = Path.Combine(AppContext.BaseDirectory, $"{HostAssembly.GetName().Name}.xml");
            if (File.Exists(hostXmlPath))
            {
                options.IncludeXmlComments(hostXmlPath);
            }

            foreach (var module in registered)
            {
                options.SwaggerDoc(module.Name, new OpenApiInfo
                {
                    Title = module.Title,
                    Version = "v1",
                    Description = module.Description
                });

                var xmlPath = Path.Combine(AppContext.BaseDirectory, $"{module.Assembly.GetName().Name}.xml");
                if (File.Exists(xmlPath))
                {
                    options.IncludeXmlComments(xmlPath);
                }
            }

            options.DocInclusionPredicate((documentName, description) =>
                description.ActionDescriptor is ControllerActionDescriptor action
                && (documentName == AdminDocument
                    ? action.ControllerTypeInfo.Assembly == HostAssembly
                    : registered.Any(module =>
                        module.Name == documentName && module.Assembly == action.ControllerTypeInfo.Assembly)));

            // After the XML comments, which would otherwise overwrite the roles it adds to the description.
            options.OperationFilter<AuthorizationOperationFilter>();
        });

        return builder;
    }

    /// <summary>The request pipeline every module shares. Call after Build, before the modules' Map methods.</summary>
    public static WebApplication UseWonrichApi(this WebApplication app)
    {
        // First, so every later log line carries the correlation ID, the exception handler's included.
        app.UseCorrelationId();

        app.UseExceptionHandler();

        // Development and Staging only (SCRUM-49). Ahead of authorization, so the deny-by-default
        // fallback policy never sees the UI or the documents.
        if (!app.Environment.IsProduction())
        {
            app.UseSwagger();
            app.UseSwaggerUI(options =>
            {
                foreach (var module in app.Services.GetServices<WonrichModule>())
                {
                    options.SwaggerEndpoint($"/swagger/{module.Name}/swagger.json", module.Title);
                }

                options.SwaggerEndpoint($"/swagger/{AdminDocument}/swagger.json", "Administration");

                options.RoutePrefix = "swagger";
                options.DisplayRequestDuration();
            });
        }

        app.UseAuthentication();
        app.UseAuthorization();

        return app;
    }

    /// <summary>Maps the host's own endpoints and every registered module's controllers.</summary>
    public static WebApplication MapWonrichApi(this WebApplication app)
    {
        var modules = app.Services.GetServices<WonrichModule>().Select(module => module.Name).ToArray();

        // Anonymous, for the container probe and the post-deploy check. A database check failing is
        // Unhealthy (503); a Kafka check failing is Degraded (200). The shape is what
        // scripts/verify-health.sh reads: keep it.
        app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = WriteHealthAsync })
            .AllowAnonymous();

        // The deployed commit, baked into the image as GIT_SHA. The pipeline waits for this to change.
        app.MapGet("/version", () => Results.Ok(new
        {
            sha = Environment.GetEnvironmentVariable("GIT_SHA") ?? "local"
        })).AllowAnonymous().ExcludeFromDescription();

        // A small descriptor, so the site address does not answer a bare 404. JSON rather than a
        // redirect to /swagger, because Swagger is off in Production.
        app.MapGet("/", (IWebHostEnvironment environment) => Results.Ok(new
        {
            service = "Wonrich QMS API",
            environment = environment.EnvironmentName,
            modules,
            health = "/health",
            version = "/version",
            swagger = environment.IsProduction() ? null : "/swagger"
        })).AllowAnonymous().ExcludeFromDescription();

        app.MapControllers();

        return app;
    }

    private static Task WriteHealthAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";

        return context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                description = entry.Value.Description
            })
        }));
    }
}

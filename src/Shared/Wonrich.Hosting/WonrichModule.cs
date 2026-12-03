using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Wonrich.Hosting;

/// <summary>
/// What a module tells the host about itself. The host gives each module its own Swagger document,
/// named <see cref="Name"/> and built from the controllers in <see cref="Assembly"/>.
/// </summary>
/// <param name="Name">
/// Short lower-case name, such as <c>quality-lab</c>: the Swagger document's name, the prefix of the
/// module's health checks, and the module's entry in the host's <c>Modules:Enabled</c> setting.
/// </param>
/// <param name="Title">Swagger document title.</param>
/// <param name="Description">Swagger document description.</param>
/// <param name="Assembly">The module's assembly, whose controllers the host maps.</param>
public sealed record WonrichModule(string Name, string Title, string Description, Assembly Assembly);

public static class WonrichModuleServiceCollectionExtensions
{
    /// <summary>
    /// Registers a module with the host: its description for Swagger, and its controllers. Call once,
    /// first thing in the module's Add method. Only registered modules' controllers are mapped, so a
    /// host started with some modules turned off does not expose the others' endpoints.
    /// </summary>
    public static IMvcBuilder AddWonrichModule(this IServiceCollection services, WonrichModule module)
    {
        ArgumentNullException.ThrowIfNull(module);

        services.AddSingleton(module);

        return services.AddControllers().AddApplicationPart(module.Assembly);
    }

    /// <summary>Name of a module's database health check: <c>quality-lab-database</c>.</summary>
    public static string DatabaseCheckName(this WonrichModule module) => $"{module.Name}-database";

    /// <summary>Name of a module's Kafka health check: <c>quality-lab-kafka</c>. Removed with Kafka in Phase 3.</summary>
    public static string KafkaCheckName(this WonrichModule module) => $"{module.Name}-kafka";
}

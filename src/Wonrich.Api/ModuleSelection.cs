namespace Wonrich.Api;

/// <summary>
/// Which modules the host runs. All of them, unless <c>Modules:Enabled</c> names some, comma-separated
/// (<c>quality-lab</c>, or <c>auth,mcc-intake</c>). Each module's tests use it to start the host with
/// only their own module. Leave it unset in every deployed environment.
/// </summary>
internal sealed class ModuleSelection
{
    public const string SettingName = "Modules:Enabled";

    private readonly HashSet<string>? _enabled;

    private ModuleSelection(HashSet<string>? enabled) => _enabled = enabled;

    /// <summary>True when every module runs, as in every deployed environment.</summary>
    public bool IsAll => _enabled is null;

    /// <summary>
    /// Reads the setting. Start-up fails on a name that is not a module, rather than quietly running
    /// without the module the caller meant.
    /// </summary>
    public static ModuleSelection From(IConfiguration configuration, IReadOnlyCollection<string> known)
    {
        var section = configuration.GetSection(SettingName);

        // One comma-separated value (Modules__Enabled=a,b), or a list (Modules:Enabled:0, :1, ...).
        var names = (section.Value ?? string.Join(',', section.GetChildren().Select(child => child.Value)))
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (names.Length == 0)
        {
            return new ModuleSelection(null);
        }

        var unknown = names.Where(name => !known.Contains(name, StringComparer.OrdinalIgnoreCase)).ToList();
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException(
                $"{SettingName} names {string.Join(", ", unknown)}, which is not a module. "
                + $"The modules are {string.Join(", ", known)}; leave the setting unset to run them all.");
        }

        return new ModuleSelection(new HashSet<string>(names, StringComparer.OrdinalIgnoreCase));
    }

    public bool Includes(string module) => _enabled is null || _enabled.Contains(module);

    /// <summary>Warns when the host is running only some modules, so it cannot go unnoticed in a log.</summary>
    public void LogSelection(ILogger logger)
    {
        if (_enabled is not null)
        {
            logger.LogWarning(
                "Running only these modules ({Setting}): {Modules}",
                SettingName,
                string.Join(", ", _enabled));
        }
    }
}

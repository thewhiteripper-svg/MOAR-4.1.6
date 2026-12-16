using SPTarkov.Server.Core.Models.Spt.Mod;

namespace DewardianDev.MOAR;

/// <summary>
/// Required mod metadata, read by the SPT mod loader.
/// Keep the version in sync with the &lt;Version&gt; property in the csproj.
/// </summary>
public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.dewardiandev.moar.server";

    public string Name { get; init; } = "MOAR";

    public string Author { get; init; } = "DewardianDev";

    public List<string>? Contributors { get; init; }

    public SemanticVersioning.Version Version { get; init; } = new("4.0.0");

    public SemanticVersioning.Range SptVersion { get; init; } = new("~4.1.6");

    public List<string>? Incompatibilities { get; init; }

    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }

    public string? Url { get; init; } = "https://github.com/DewardianDev/MOAR";

    public bool HasPrepatcher { get; init; } = false;

    public string License { get; init; } = "MIT";
}

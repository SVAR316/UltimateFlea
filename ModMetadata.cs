using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Web;

namespace UltimateFlea;

public record ModMetadata : IModMetadata, IModBlazorMetadata
{
    // Keep this literal in step with <Version> in UltimateFlea.csproj and the client's BepInPlugin
    // attribute. It must stay a plain literal: the Forge verification container reads the mod version
    // out of this constructor's IL, so a value computed at runtime makes its dll_version_match fail.
    public const string AssemblyVersion = "2.0.0";

    public string ModGuid { get; init; } = "com.zloymolodoy.ultimateflea";
    public string Name { get; init; } = "UltimateFlea";
    public string Author { get; init; } = "ZloyMolodoy";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("2.0.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");
    public bool HasPrepatcher { get; init; } = false;
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; }
    public string License { get; init; } = "MIT";

    // SPT maps wwwroot to /ultimateflea and shows a card on the server landing page.
    public string? WWWRootUrl { get; init; } = "ultimateflea";
    // Prefer static shell if Blazor host misbehaves; landing card still deep-links into the UI.
    public string? HomePage { get; init; } = "/ultimateflea/app.html";
    public string? HomePageDescription { get; init; } =
        "Flea market settings, economy dashboard, and quick-list controls.";
}


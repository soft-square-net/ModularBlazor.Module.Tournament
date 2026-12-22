namespace soft.square.net.WebApi.Modules.Tournament.UseCases;

/// <summary>Module settings (section <c>Tournament</c>; defaults in the manifest, changed on the Host Modules page).</summary>
public sealed class TournamentOptions
{
    /// <summary>The largest page a list or search returns.</summary>
    public int MaxPageSize { get; set; } = 100;
}

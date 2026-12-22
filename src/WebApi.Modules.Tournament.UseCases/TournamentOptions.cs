namespace soft.square.net.WebApi.Modules.Tournament.UseCases;

/// <summary>Module settings (section <c>Tournament</c>; defaults in the manifest, changed on the Host Modules page).</summary>
public sealed class TournamentOptions
{
    /// <summary>The largest page a list or search returns.</summary>
    public int MaxPageSize { get; set; } = 100;

    /// <summary>
    /// The gateway's address (like <c>Site:ApiBaseUrl</c>): the public pages look up the Content posts linked as match reports
    /// through it, with the tenant in <c>X-Tenant</c>. Empty: no report link is shown.
    /// </summary>
    public string ApiBaseUrl { get; set; } = "";

    /// <summary>How long one lookup of a report may take, in seconds, before its link is left out.</summary>
    public int RequestTimeoutSeconds { get; set; } = 5;
}

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using soft.square.net.WebApi.Modules.Tournament.Web.Configurations;

namespace soft.square.net.WebApi.Modules.Tournament.Web;

/// <summary>
/// The module: its manifest (id, name, version, route prefix, default settings, permissions) and its services.
/// This is the composition root (the Ardalis template's Program.cs): the runtime creates it, reads the manifest and
/// calls <see cref="ConfigureServices"/> on the module's own container; the endpoints are in
/// <see cref="TournamentRoutes"/>, mapped under <c>/api/tournament</c>. Tenant data, schema "tournament".
/// </summary>
public sealed class TournamentModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("tournament", "Tournament", "0.1.0", "tournament")
    {
        Description = "Tournaments of any sport, football first: teams, tournaments and their participants; fixtures, results and standings follow.",
        DefaultSettings = new Dictionary<string, string?>
        {
            ["Tournament:MaxPageSize"] = "100",
            ["Tournament:ApiBaseUrl"] = "",
            ["Tournament:RequestTimeoutSeconds"] = "5"
        },
        Permissions = TournamentPermissions.All,
        // The module publishes tournament-published / -unpublished; it subscribes to nothing and has no live topics yet.
        Subscriptions = TournamentEvents.Subscriptions,
        LiveTopics = TournamentEvents.LiveTopicKinds
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}

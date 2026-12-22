using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using soft.square.net.WebApi.Contracts.Providers;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Packs;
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
        Description = "Tournament: notes per tenant (the template's example; replace with the module's own features).",
        DefaultSettings = new Dictionary<string, string?> { ["Tournament:MaxPageSize"] = "100" },
        Permissions = TournamentPermissions.All,
        // Integration event patterns this module handles: the host binds the module's queue to them at install.
        Subscriptions = TournamentEvents.Subscriptions,
        // Live topic kinds (tournament:note:{id}) and the permission a browser needs to subscribe to one.
        LiveTopics = TournamentEvents.LiveTopicKinds,
        // Notes in configuration packs (the key is the module id); ServiceConfigs registers the contributor.
        Providers = [new ModuleProvider(ProviderContracts.ConfigurationPack, NotePackContributor.ModuleKey)]
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}

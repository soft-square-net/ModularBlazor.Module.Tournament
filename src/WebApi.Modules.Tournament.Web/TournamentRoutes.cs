using Carter;

namespace soft.square.net.WebApi.Modules.Tournament.Web;

/// <summary>
/// The module's route table, and its only Carter module (the runtime maps the Carter modules of the entry assembly,
/// under <c>/api/tournament</c>). Every endpoint is listed here once, in the order of the OpenAPI document. A new
/// endpoint: add its file under the resource folder, then one line here.
/// </summary>
public sealed class TournamentRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details for domain rules and lost races, on the module's own groups (module code, unloads with it).
        Teams.TeamEndpoints.Map(app.MapGroup("/teams").WithTags("Teams").AddEndpointFilter<TournamentProblemsFilter>());
        Players.PlayerEndpoints.Map(app.MapGroup("/teams").WithTags("Players").AddEndpointFilter<TournamentProblemsFilter>());
        var tournaments = app.MapGroup("/tournaments").WithTags("Tournaments").AddEndpointFilter<TournamentProblemsFilter>();
        Tournaments.TournamentEndpoints.Map(tournaments);
        Tournaments.FixtureEndpoints.Map(tournaments);
        Tournaments.ResultEndpoints.Map(tournaments);
        Tournaments.SquadEndpoints.Map(tournaments);
        Tournaments.PublicEndpoints.Map(app.MapGroup("/public").WithTags("Public").AddEndpointFilter<TournamentProblemsFilter>());
    }
}

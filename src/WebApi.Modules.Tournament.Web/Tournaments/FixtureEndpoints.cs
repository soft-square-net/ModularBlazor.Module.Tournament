using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Fixtures;

namespace soft.square.net.WebApi.Modules.Tournament.Web.Tournaments;

/// <summary>The fixture routes, under /tournaments/{id}/fixtures. Reading and previewing need tournament.read, saving and clearing tournament.manage.</summary>
public static class FixtureEndpoints
{
    /// <summary>The body of POST .../fixtures: the tournament version the caller read, and the plan asked for.</summary>
    public sealed record SaveFixtures(int Version, FixtureRequest Request);

    public static void Map(IEndpointRouteBuilder tournaments)
    {
        tournaments.MapGet("/{id:int}/fixtures", async Task<Results<Ok<FixturePlanDto>, ProblemHttpResult>> (int id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetFixturesQuery(id), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_GetFixtures").WithSummary("The saved fixtures of a tournament.");

        tournaments.MapPost("/{id:int}/fixtures/preview", async Task<Results<Ok<FixturePlanDto>, ProblemHttpResult>> (int id, FixtureRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new PreviewFixturesQuery(id, request), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_PreviewFixtures").WithSummary("Plans fixtures for the tournament's teams without saving.");

        tournaments.MapPut("/{id:int}/fixtures", async Task<Results<Ok<FixturePlanDto>, ProblemHttpResult>> (int id, SaveFixtures body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SaveFixturesCommand(id, body.Version, body.Request), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_SaveFixtures").WithSummary("Plans fixtures and saves them as the draft, replacing an earlier plan.");

        tournaments.MapDelete("/{id:int}/fixtures", async Task<Results<NoContent, ProblemHttpResult>> (int id, int version, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ClearFixturesCommand(id, version), ct)).ToNoContentResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_ClearFixtures");
    }
}

using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Results;

namespace soft.square.net.WebApi.Modules.Tournament.Web.Tournaments;

/// <summary>Result and standings routes. Recording needs tournament.score; reading standings needs tournament.read.</summary>
public static class ResultEndpoints
{
    /// <summary>The body of PUT .../matches/{matchId}/result: the match version the caller read, the scores, and the shoot-out when the tie was level.</summary>
    public sealed record MatchResult(int Version, int HomeScore, int AwayScore, int? HomePenalties = null, int? AwayPenalties = null);

    public static void Map(IEndpointRouteBuilder tournaments)
    {
        tournaments.MapGet("/{id:int}/standings", async Task<Results<Ok<StandingsDto>, ProblemHttpResult>> (int id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetStandingsQuery(id), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_GetStandings").WithSummary("The league table, or one table per group.");

        tournaments.MapPut("/{id:int}/matches/{matchId:int}/result", async Task<Results<Ok<FixturePlanDto>, ProblemHttpResult>> (int id, int matchId, MatchResult r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RecordResultCommand(id, matchId, r.Version, r.HomeScore, r.AwayScore, r.HomePenalties, r.AwayPenalties), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Score).WithName("Tournament_RecordResult").WithSummary("Records or corrects a result; returns the updated fixtures.");

        tournaments.MapDelete("/{id:int}/matches/{matchId:int}/result", async Task<Results<Ok<FixturePlanDto>, ProblemHttpResult>> (int id, int matchId, int version, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ClearResultCommand(id, matchId, version), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Score).WithName("Tournament_ClearResult").WithSummary("Takes a result back; returns the updated fixtures.");
    }
}

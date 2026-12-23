using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Squads;

namespace soft.square.net.WebApi.Modules.Tournament.Web.Tournaments;

/// <summary>The squad a team brings to a tournament, under /tournaments/{id}/teams/{teamId}/squad. Reading needs tournament.read, saving tournament.manage.</summary>
public static class SquadEndpoints
{
    /// <summary>The body of PUT .../squad: the whole squad (an empty list clears it).</summary>
    public sealed record SquadRequest(IReadOnlyList<SquadLineDto> Players);

    public static void Map(IEndpointRouteBuilder tournaments)
    {
        tournaments.MapGet("/{id:int}/teams/{teamId:int}/squad", async Task<Results<Ok<SquadDto>, ProblemHttpResult>> (int id, int teamId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetSquadQuery(id, teamId), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_GetSquad").WithSummary("The squad of a team in a tournament, in shirt-number order.");

        tournaments.MapPut("/{id:int}/teams/{teamId:int}/squad", async Task<Results<Ok<SquadDto>, ProblemHttpResult>> (int id, int teamId, SquadRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SetSquadCommand(id, teamId, request.Players ?? []), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_SetSquad")
            .WithSummary("Replaces the squad of a team with these roster players, each with an optional shirt number for this tournament.");
    }
}

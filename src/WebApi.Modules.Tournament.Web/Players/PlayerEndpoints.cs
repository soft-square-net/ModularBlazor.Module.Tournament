using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Players;

namespace soft.square.net.WebApi.Modules.Tournament.Web.Players;

/// <summary>A team's roster, under /teams/{teamId}/players. Reading needs tournament.read, changing tournament.manage.</summary>
public static class PlayerEndpoints
{
    /// <summary>The body of POST /teams/{teamId}/players.</summary>
    public sealed record NewPlayer(string NameAr, string? NameEn, int? ShirtNumber, string? Position);

    /// <summary>The body of PUT /teams/{teamId}/players/{id}: the version the caller read, and the new values.</summary>
    public sealed record PlayerEdit(int Version, string NameAr, string? NameEn, int? ShirtNumber, string? Position);

    /// <summary>The body of POST /teams/{teamId}/players/import: one player per line, "Arabic name, English name, number, position".</summary>
    public sealed record PlayerImport(string Text);

    public static void Map(IEndpointRouteBuilder teams)
    {
        teams.MapGet("/{teamId:int}/players", async Task<Results<Ok<IReadOnlyList<PlayerDto>>, ProblemHttpResult>> (int teamId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ListPlayersQuery(teamId), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_ListPlayers").WithSummary("A team's roster in shirt-number order.");

        teams.MapPost("/{teamId:int}/players", async Task<Results<Created<PlayerDto>, ProblemHttpResult>> (int teamId, NewPlayer request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new AddPlayerCommand(teamId, request.NameAr, request.NameEn, request.ShirtNumber, request.Position), ct))
                    .ToCreatedResult(p => $"teams/{p.TeamId}/players/{p.Id}"))
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_AddPlayer");

        teams.MapPost("/{teamId:int}/players/import", async Task<Results<Ok<IReadOnlyList<PlayerDto>>, ProblemHttpResult>> (int teamId, PlayerImport request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ImportPlayersCommand(teamId, request.Text), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_ImportPlayers")
            .WithSummary("Adds the players of a pasted list, all or none; a bad line is reported with its number.");

        teams.MapPut("/{teamId:int}/players/{id:int}", async Task<Results<Ok<PlayerDto>, ProblemHttpResult>> (int teamId, int id, PlayerEdit edit, ISender sender, CancellationToken ct) =>
                (await sender.Send(new EditPlayerCommand(teamId, id, edit.Version, edit.NameAr, edit.NameEn, edit.ShirtNumber, edit.Position), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_EditPlayer");

        teams.MapDelete("/{teamId:int}/players/{id:int}", async Task<Results<NoContent, ProblemHttpResult>> (int teamId, int id, int version, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeletePlayerCommand(teamId, id, version), ct)).ToNoContentResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_DeletePlayer");
    }
}

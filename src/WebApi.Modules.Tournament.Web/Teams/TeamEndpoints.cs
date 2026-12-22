using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Teams;

namespace soft.square.net.WebApi.Modules.Tournament.Web.Teams;

/// <summary>The team routes, under /teams. Reading needs tournament.read, changing tournament.manage.</summary>
public static class TeamEndpoints
{
    /// <summary>The body of POST /teams.</summary>
    public sealed record NewTeam(string NameAr, string? NameEn, string? ShortName);

    /// <summary>The body of PUT /teams/{id}: the version the caller read, and the new names.</summary>
    public sealed record TeamEdit(int Version, string NameAr, string? NameEn, string? ShortName);

    public static void Map(IEndpointRouteBuilder teams)
    {
        teams.MapGet("/", async Task<Results<Ok<ResultPage<TeamDto>>, ProblemHttpResult>> (ISender sender, CancellationToken ct, string? search = null, int page = 1, int pageSize = 20) =>
                (await sender.Send(new ListTeamsQuery(search, page, pageSize), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_ListTeams").WithSummary("One page of teams by Arabic name, optionally filtered by a text in a name.");

        teams.MapGet("/{id:int}", async Task<Results<Ok<TeamDto>, ProblemHttpResult>> (int id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetTeamQuery(id), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_GetTeam");

        teams.MapPost("/", async Task<Results<Created<TeamDto>, ProblemHttpResult>> (NewTeam request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateTeamCommand(request.NameAr, request.NameEn, request.ShortName), ct)).ToCreatedResult(team => $"teams/{team.Id}"))
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_CreateTeam");

        teams.MapPut("/{id:int}", async Task<Results<Ok<TeamDto>, ProblemHttpResult>> (int id, TeamEdit edit, ISender sender, CancellationToken ct) =>
                (await sender.Send(new EditTeamCommand(id, edit.Version, edit.NameAr, edit.NameEn, edit.ShortName), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_EditTeam");

        teams.MapDelete("/{id:int}", async Task<Results<NoContent, ProblemHttpResult>> (int id, int version, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteTeamCommand(id, version), ct)).ToNoContentResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_DeleteTeam");
    }
}

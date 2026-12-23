using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Tournaments;

namespace soft.square.net.WebApi.Modules.Tournament.Web.Tournaments;

/// <summary>The tournament routes, under /tournaments. Reading needs tournament.read, changing tournament.manage.</summary>
public static class TournamentEndpoints
{
    /// <summary>The body of POST /tournaments.</summary>
    public sealed record NewTournament(string NameAr, string? NameEn, string? Sport, DateOnly? StartsOn, DateOnly? EndsOn);

    /// <summary>The body of PUT /tournaments/{id}.</summary>
    public sealed record TournamentEdit(int Version, string NameAr, string? NameEn, string? Sport, DateOnly? StartsOn, DateOnly? EndsOn);

    /// <summary>The body of PUT /tournaments/{id}/report-settings: whether saving a result makes a draft report, and the Content category it is written in.</summary>
    public sealed record ReportSettings(int Version, bool AutoReport, string? CategoryId);

    /// <summary>The body of the participant routes: the version the caller read.</summary>
    public sealed record VersionBody(int Version);

    /// <summary>The body of POST /tournaments/{id}/teams.</summary>
    public sealed record NewParticipant(int Version, int TeamId);

    public static void Map(IEndpointRouteBuilder tournaments)
    {
        tournaments.MapGet("/sports", async Task<Results<Ok<IReadOnlyList<SportDto>>, ProblemHttpResult>> (ISender sender, CancellationToken ct) =>
                (await sender.Send(new ListSportsQuery(), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_ListSports").WithSummary("The sport profiles a tournament can use.");

        tournaments.MapGet("/", async Task<Results<Ok<ResultPage<TournamentDto>>, ProblemHttpResult>> (ISender sender, CancellationToken ct, string? search = null, int page = 1, int pageSize = 20) =>
                (await sender.Send(new ListTournamentsQuery(search, page, pageSize), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_ListTournaments").WithSummary("One page of tournaments, newest first.");

        tournaments.MapGet("/{id:int}", async Task<Results<Ok<TournamentDto>, ProblemHttpResult>> (int id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetTournamentQuery(id), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_GetTournament");

        tournaments.MapPost("/", async Task<Results<Created<TournamentDto>, ProblemHttpResult>> (NewTournament r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateTournamentCommand(r.NameAr, r.NameEn, r.Sport, r.StartsOn, r.EndsOn), ct)).ToCreatedResult(t => $"tournaments/{t.Id}"))
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_CreateTournament");

        tournaments.MapPut("/{id:int}", async Task<Results<Ok<TournamentDto>, ProblemHttpResult>> (int id, TournamentEdit r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new EditTournamentCommand(id, r.Version, r.NameAr, r.NameEn, r.Sport, r.StartsOn, r.EndsOn), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_EditTournament");

        tournaments.MapPut("/{id:int}/report-settings", async Task<Results<Ok<TournamentDto>, ProblemHttpResult>> (int id, ReportSettings r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SetReportSettingsCommand(id, r.Version, r.AutoReport, r.CategoryId), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_SetReportSettings")
            .WithSummary("Whether saving a result makes a draft report in Content (done by the Results page), and the Content category it is written in.");

        tournaments.MapDelete("/{id:int}", async Task<Results<NoContent, ProblemHttpResult>> (int id, int version, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteTournamentCommand(id, version), ct)).ToNoContentResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_DeleteTournament");

        tournaments.MapPost("/{id:int}/teams", async Task<Results<Ok<TournamentDto>, ProblemHttpResult>> (int id, NewParticipant r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new AddParticipantCommand(id, r.Version, r.TeamId), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_AddParticipant");

        tournaments.MapDelete("/{id:int}/teams/{teamId:int}", async Task<Results<Ok<TournamentDto>, ProblemHttpResult>> (int id, int teamId, int version, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RemoveParticipantCommand(id, version, teamId), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_RemoveParticipant");

        tournaments.MapPost("/{id:int}/publish", async Task<Results<Ok<TournamentDto>, ProblemHttpResult>> (int id, VersionBody r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SetPublishedCommand(id, r.Version, true), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_PublishTournament");

        tournaments.MapPost("/{id:int}/unpublish", async Task<Results<Ok<TournamentDto>, ProblemHttpResult>> (int id, VersionBody r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SetPublishedCommand(id, r.Version, false), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Manage).WithName("Tournament_UnpublishTournament");
    }
}

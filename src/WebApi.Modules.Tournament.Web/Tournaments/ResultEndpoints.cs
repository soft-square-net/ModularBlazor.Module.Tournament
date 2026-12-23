using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Lineups;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Results;

namespace soft.square.net.WebApi.Modules.Tournament.Web.Tournaments;

/// <summary>Result and standings routes. Recording needs tournament.score; reading standings needs tournament.read.</summary>
public static class ResultEndpoints
{
    /// <summary>The body of PUT .../matches/{matchId}/result: the match version the caller read, the scores, and the shoot-out when the tie was level.</summary>
    public sealed record MatchResult(int Version, int HomeScore, int AwayScore, int? HomePenalties = null, int? AwayPenalties = null, bool ExtraTime = false);

    /// <summary>The body of PUT .../matches/{matchId}/report: the match version the caller read and the post's public id (null or empty: unlink).</summary>
    public sealed record MatchReport(int Version, string? PublicId);

    /// <summary>The body of PUT .../matches/{matchId}/kickoff: the match version the caller read and the kickoff (UTC; null: unschedule).</summary>
    public sealed record MatchKickoff(int Version, DateTimeOffset? KickoffAt);

    /// <summary>The body of PUT .../matches/{matchId}/events: the match version the caller read and the whole list of goals and cards.</summary>
    public sealed record MatchEvents(int Version, IReadOnlyList<MatchEventDto> Events);

    /// <summary>The body of PUT .../matches/{matchId}/live: the match version the caller read, the running score and the minute (both scores null: the live display ends).</summary>
    public sealed record MatchLive(int Version, int? HomeScore, int? AwayScore, int? Minute);

    /// <summary>The body of PUT .../matches/{matchId}/lineup/{teamId}: the match version the caller read, the starters, the bench and the substitutions of that team.</summary>
    public sealed record TeamLineup(int Version, IReadOnlyList<LineupLineDto> Starters, IReadOnlyList<LineupLineDto> Bench, IReadOnlyList<SubstitutionLineDto> Substitutions);

    public static void Map(IEndpointRouteBuilder tournaments)
    {
        tournaments.MapGet("/{id:int}/standings", async Task<Results<Ok<StandingsDto>, ProblemHttpResult>> (int id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetStandingsQuery(id), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_GetStandings").WithSummary("The league table, or one table per group.");

        tournaments.MapPut("/{id:int}/matches/{matchId:int}/result", async Task<Results<Ok<FixturePlanDto>, ProblemHttpResult>> (int id, int matchId, MatchResult r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RecordResultCommand(id, matchId, r.Version, r.HomeScore, r.AwayScore, r.HomePenalties, r.AwayPenalties, r.ExtraTime), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Score).WithName("Tournament_RecordResult").WithSummary("Records or corrects a result; returns the updated fixtures.");

        tournaments.MapPut("/{id:int}/matches/{matchId:int}/live", async Task<Results<Ok<FixturePlanDto>, ProblemHttpResult>> (int id, int matchId, MatchLive r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SetLiveScoreCommand(id, matchId, r.Version, r.HomeScore, r.AwayScore, r.Minute), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Score).WithName("Tournament_SetLiveScore").WithSummary("Sets the running score of a match being played, or ends the live display; returns the updated fixtures.");

        tournaments.MapPut("/{id:int}/matches/{matchId:int}/report", async Task<Results<Ok<FixturePlanDto>, ProblemHttpResult>> (int id, int matchId, MatchReport r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SetMatchReportCommand(id, matchId, r.Version, r.PublicId), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Score).WithName("Tournament_SetMatchReport").WithSummary("Links a Content post as the match's report, or unlinks it; returns the updated fixtures.");

        tournaments.MapPut("/{id:int}/matches/{matchId:int}/kickoff", async Task<Results<Ok<FixturePlanDto>, ProblemHttpResult>> (int id, int matchId, MatchKickoff r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SetMatchKickoffCommand(id, matchId, r.Version, r.KickoffAt), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Score).WithName("Tournament_SetMatchKickoff").WithSummary("Schedules a match, or unschedules it; returns the updated fixtures.");

        tournaments.MapPut("/{id:int}/matches/{matchId:int}/events", async Task<Results<Ok<FixturePlanDto>, ProblemHttpResult>> (int id, int matchId, MatchEvents r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SetMatchEventsCommand(id, matchId, r.Version, r.Events ?? []), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Score).WithName("Tournament_SetMatchEvents").WithSummary("Replaces the goals and cards of a finished match; returns the updated fixtures.");

        tournaments.MapGet("/{id:int}/matches/{matchId:int}/lineup", async Task<Results<Ok<MatchLineupDto>, ProblemHttpResult>> (int id, int matchId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetMatchLineupQuery(id, matchId), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_GetMatchLineup").WithSummary("The line-ups of a match, with the minutes played once it has a result.");

        tournaments.MapPut("/{id:int}/matches/{matchId:int}/lineup/{teamId:int}", async Task<Results<Ok<MatchLineupDto>, ProblemHttpResult>> (int id, int matchId, int teamId, TeamLineup r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SetTeamLineupCommand(id, matchId, teamId, r.Version, r.Starters ?? [], r.Bench ?? [], r.Substitutions ?? []), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Score).WithName("Tournament_SetTeamLineup").WithSummary("Replaces one team's starters, bench, captain and substitutions in a match (empty: clears them); returns the match's line-ups.");

        tournaments.MapGet("/{id:int}/scorers", async Task<Results<Ok<ScorersDto>, ProblemHttpResult>> (int id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetScorersQuery(id), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Read).WithName("Tournament_GetScorers").WithSummary("The top scorers and the cards of a tournament.");

        tournaments.MapDelete("/{id:int}/matches/{matchId:int}/result", async Task<Results<Ok<FixturePlanDto>, ProblemHttpResult>> (int id, int matchId, int version, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ClearResultCommand(id, matchId, version), ct)).ToOkResult())
            .RequirePermission(TournamentPermissions.Score).WithName("Tournament_ClearResult").WithSummary("Takes a result back; returns the updated fixtures.");
    }
}

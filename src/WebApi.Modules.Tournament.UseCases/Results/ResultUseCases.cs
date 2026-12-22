using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Tournament.Core;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.Standings;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Fixtures;

namespace soft.square.net.WebApi.Modules.Tournament.UseCases.Results;

/// <summary>One line of a table.</summary>
public sealed record StandingRowDto(int Rank, int TeamId, int Played, int Won, int Drawn, int Lost, int GoalsFor, int GoalsAgainst, int GoalDifference, int Points);

/// <summary>One table: a league, or one group of a group stage.</summary>
public sealed record StandingsTableDto(int StageOrder, string Kind, string? Group, IReadOnlyList<StandingRowDto> Rows);

/// <summary>All tables of a tournament with the teams' names.</summary>
public sealed record StandingsDto(int TournamentId, string Sport, IReadOnlyList<StandingsTableDto> Tables, IReadOnlyList<ParticipantNameDto> Teams);

/// <summary>The data of <see cref="TournamentEvents.ResultRecorded"/> and <see cref="TournamentEvents.ResultCleared"/>.</summary>
public sealed record MatchResultEvent(int TournamentId, int MatchId, int Number, int? HomeTeamId, int? AwayTeamId, int? HomeScore, int? AwayScore, int? HomePenalties, int? AwayPenalties, bool ExtraTime = false);

internal static class ResultSupport
{
    public static (Stage Stage, Match Match)? Find(IReadOnlyList<Stage> stages, int matchId)
    {
        foreach (var stage in stages)
            if (stage.Matches.FirstOrDefault(m => m.Id == matchId) is { } match) return (stage, match);
        return null;
    }

    /// <summary>Updates the sides of the matches that depend on results; false (with a message) when that would move a team out of a match already played.</summary>
    public static string? ApplyAdvancement(IReadOnlyList<Stage> stages, SportProfile sport)
    {
        var resolved = Advancement.Resolve(stages, sport);
        foreach (var (match, (home, away)) in resolved)
            if ((match.HomeTeamId != home || match.AwayTeamId != away) && match.HasResult)
                return $"Match {match.Number} was already played; clear its result first.";
        foreach (var (match, (home, away)) in resolved) match.SetTeams(home, away);
        return null;
    }
}

/// <summary>Records or corrects a match result. <paramref name="Version"/> is the match version the caller read.</summary>
public sealed record RecordResultCommand(int TournamentId, int MatchId, int Version, int HomeScore, int AwayScore, int? HomePenalties, int? AwayPenalties, bool ExtraTime = false)
    : ICommand<Result<FixturePlanDto>>;

public sealed class RecordResultHandler(IReadRepository<Competition> tournaments, IRepository<Stage> stages, IReadRepository<Team> teams, IIntegrationEvents events, TimeProvider clock)
    : ICommandHandler<RecordResultCommand, Result<FixturePlanDto>>
{
    public async ValueTask<Result<FixturePlanDto>> Handle(RecordResultCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(c.TournamentId), ct);
        if (tournament is null) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        var all = await stages.ListAsync(new StagesOfSpec(c.TournamentId), ct);
        if (ResultSupport.Find(all, c.MatchId) is not var (stage, match)) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Match", c.MatchId));
        if (match.Version != c.Version) return Result<FixturePlanDto>.Conflict(Checks.Stale("Match", c.MatchId, match.Version, c.Version));

        var sport = SportProfile.Get(tournament.Sport);
        if (ResultRules.Validate(stage, match, sport, c.HomeScore, c.AwayScore, c.HomePenalties, c.AwayPenalties, c.ExtraTime) is { } error)
            return Result<FixturePlanDto>.Invalid(new ValidationError(nameof(c.HomeScore), error));

        if (EventRules.GoalsExceed(match, match.Events, c.HomeScore, c.AwayScore) is { } tooFew)
            return Result<FixturePlanDto>.Invalid(new ValidationError(nameof(c.HomeScore), tooFew + " Remove goals from the list first."));

        match.RecordResult(c.HomeScore, c.AwayScore, c.HomePenalties, c.AwayPenalties, clock.GetUtcNow(), c.ExtraTime);
        if (ResultSupport.ApplyAdvancement(all, sport) is { } conflict) return Result<FixturePlanDto>.Conflict(conflict);

        events.Publish(TournamentEvents.ResultRecorded,
            new MatchResultEvent(c.TournamentId, match.Id, match.Number, match.HomeTeamId, match.AwayTeamId, match.HomeScore, match.AwayScore, match.HomePenalties, match.AwayPenalties, match.ExtraTime),
            TournamentEvents.TournamentSubject(c.TournamentId));
        await stages.UpdateAsync(stage, ct);
        return new FixturePlanDto(c.TournamentId, true, [.. all.Select(FixturePlans.ToDto)], await FixturePlans.Names(teams, tournament, ct));
    }
}

/// <summary>Takes a result back (the match is unplayed again).</summary>
public sealed record ClearResultCommand(int TournamentId, int MatchId, int Version) : ICommand<Result<FixturePlanDto>>;

public sealed class ClearResultHandler(IReadRepository<Competition> tournaments, IRepository<Stage> stages, IReadRepository<Team> teams, IIntegrationEvents events)
    : ICommandHandler<ClearResultCommand, Result<FixturePlanDto>>
{
    public async ValueTask<Result<FixturePlanDto>> Handle(ClearResultCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(c.TournamentId), ct);
        if (tournament is null) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        var all = await stages.ListAsync(new StagesOfSpec(c.TournamentId), ct);
        if (ResultSupport.Find(all, c.MatchId) is not var (stage, match)) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Match", c.MatchId));
        if (match.Version != c.Version) return Result<FixturePlanDto>.Conflict(Checks.Stale("Match", c.MatchId, match.Version, c.Version));
        if (!match.HasResult) return Result<FixturePlanDto>.Conflict("The match has no result.");

        match.ClearResult();
        if (ResultSupport.ApplyAdvancement(all, SportProfile.Get(tournament.Sport)) is { } conflict) return Result<FixturePlanDto>.Conflict(conflict);

        events.Publish(TournamentEvents.ResultCleared,
            new MatchResultEvent(c.TournamentId, match.Id, match.Number, match.HomeTeamId, match.AwayTeamId, null, null, null, null),
            TournamentEvents.TournamentSubject(c.TournamentId));
        await stages.UpdateAsync(stage, ct);
        return new FixturePlanDto(c.TournamentId, true, [.. all.Select(FixturePlans.ToDto)], await FixturePlans.Names(teams, tournament, ct));
    }
}

/// <summary>The tables of a tournament: one for a league, one per group for a group stage. Knockout stages have none.</summary>
public sealed record GetStandingsQuery(int TournamentId) : IQuery<Result<StandingsDto>>;

public sealed class GetStandingsHandler(IReadRepository<Competition> tournaments, IReadRepository<Stage> stages, IReadRepository<Team> teams)
    : IQueryHandler<GetStandingsQuery, Result<StandingsDto>>
{
    public async ValueTask<Result<StandingsDto>> Handle(GetStandingsQuery q, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(q.TournamentId), ct);
        if (tournament is null) return Result<StandingsDto>.NotFound(Checks.NotFound("Tournament", q.TournamentId));
        var tables = StandingsBuilder.Build(tournament, await stages.ListAsync(new StagesReadSpec(q.TournamentId), ct));
        return new StandingsDto(tournament.Id, tournament.Sport, tables, await FixturePlans.Names(teams, tournament, ct));
    }
}

/// <summary>Builds the tables of a tournament from its stages (league: one table; group stage: one per group).</summary>
public static class StandingsBuilder
{
    public static List<StandingsTableDto> Build(Competition tournament, IEnumerable<Stage> stages)
    {
        var sport = SportProfile.Get(tournament.Sport);
        var seeds = FixturePlans.Seeds(tournament);
        var tables = new List<StandingsTableDto>();
        foreach (var stage in stages)
        {
            if (stage.IsKnockout) continue;
            foreach (var group in stage.Matches.GroupBy(m => m.Group).OrderBy(g => g.Key))
            {
                var members = group.SelectMany(m => new[] { m.HomeTeamId!.Value, m.AwayTeamId!.Value }).Distinct().OrderBy(t => seeds.IndexOf(t)).ToList();
                var played = group.Where(m => m.HasResult).Select(m => new PlayedMatch(m.HomeTeamId!.Value, m.AwayTeamId!.Value, m.HomeScore!.Value, m.AwayScore!.Value));
                var rows = StandingsCalculator.Compute(members, played, sport)
                    .Select(r => new StandingRowDto(r.Rank, r.TeamId, r.Played, r.Won, r.Drawn, r.Lost, r.GoalsFor, r.GoalsAgainst, r.GoalDifference, r.Points));
                tables.Add(new StandingsTableDto(stage.Order, stage.Kind, group.Key, [.. rows]));
            }
        }
        return tables;
    }
}

/// <summary>Links the Content post <paramref name="PublicId"/> as the match's report, or unlinks it (null). Needs a finished match.</summary>
public sealed record SetMatchReportCommand(int TournamentId, int MatchId, int Version, string? PublicId) : ICommand<Result<FixturePlanDto>>;

/// <summary>Schedules the match at <paramref name="KickoffAt"/> (UTC), or unschedules it (null). Any match with both teams known; a finished one too.</summary>
public sealed record SetMatchKickoffCommand(int TournamentId, int MatchId, int Version, DateTimeOffset? KickoffAt) : ICommand<Result<FixturePlanDto>>;

public sealed class SetMatchKickoffHandler(IReadRepository<Competition> tournaments, IRepository<Stage> stages, IReadRepository<Team> teams)
    : ICommandHandler<SetMatchKickoffCommand, Result<FixturePlanDto>>
{
    public async ValueTask<Result<FixturePlanDto>> Handle(SetMatchKickoffCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(c.TournamentId), ct);
        if (tournament is null) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        var all = await stages.ListAsync(new StagesOfSpec(c.TournamentId), ct);
        if (ResultSupport.Find(all, c.MatchId) is not var (stage, match)) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Match", c.MatchId));
        if (match.Version != c.Version) return Result<FixturePlanDto>.Conflict(Checks.Stale("Match", c.MatchId, match.Version, c.Version));
        if (match.IsBye) return Result<FixturePlanDto>.Conflict("A bye is not played: it has no kickoff.");
        if (c.KickoffAt is { } at && (at.Year < 1990 || at.Year > 2200))
            return Result<FixturePlanDto>.Invalid(new ValidationError("kickoffAt", "The kickoff is a date between 1990 and 2200."));
        if (match.KickoffAt != c.KickoffAt?.ToUniversalTime())
        {
            match.SetKickoff(c.KickoffAt);
            await stages.UpdateAsync(stage, ct);
        }
        return new FixturePlanDto(c.TournamentId, true, [.. all.Select(FixturePlans.ToDto)], await FixturePlans.Names(teams, tournament, ct));
    }
}

/// <summary>The data of <see cref="TournamentEvents.LiveScoreChanged"/>: the running score and minute, all null when the live display ended.</summary>
public sealed record LiveScoreEvent(int TournamentId, int MatchId, int Number, int? HomeTeamId, int? AwayTeamId, int? HomeScore, int? AwayScore, int? Minute);

/// <summary>Sets the running score of a match being played, or (both scores null) ends the live display. Not for a finished match.</summary>
public sealed record SetLiveScoreCommand(int TournamentId, int MatchId, int Version, int? HomeScore, int? AwayScore, int? Minute) : ICommand<Result<FixturePlanDto>>;

public sealed class SetLiveScoreHandler(IReadRepository<Competition> tournaments, IRepository<Stage> stages, IReadRepository<Team> teams, IIntegrationEvents events)
    : ICommandHandler<SetLiveScoreCommand, Result<FixturePlanDto>>
{
    public async ValueTask<Result<FixturePlanDto>> Handle(SetLiveScoreCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(c.TournamentId), ct);
        if (tournament is null) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        var all = await stages.ListAsync(new StagesOfSpec(c.TournamentId), ct);
        if (ResultSupport.Find(all, c.MatchId) is not var (stage, match)) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Match", c.MatchId));
        if (match.Version != c.Version) return Result<FixturePlanDto>.Conflict(Checks.Stale("Match", c.MatchId, match.Version, c.Version));
        if (LiveRules.Validate(match, c.HomeScore, c.AwayScore, c.Minute) is { } error) return Result<FixturePlanDto>.Invalid(new ValidationError(nameof(c.HomeScore), error));

        if (match.LiveHomeScore != c.HomeScore || match.LiveAwayScore != c.AwayScore || match.LiveMinute != (c.HomeScore is null ? null : c.Minute))
        {
            match.SetLive(c.HomeScore, c.AwayScore, c.Minute);
            events.Publish(TournamentEvents.LiveScoreChanged,
                new LiveScoreEvent(c.TournamentId, match.Id, match.Number, match.HomeTeamId, match.AwayTeamId, match.LiveHomeScore, match.LiveAwayScore, match.LiveMinute),
                TournamentEvents.TournamentSubject(c.TournamentId));
            await stages.UpdateAsync(stage, ct);
        }
        return new FixturePlanDto(c.TournamentId, true, [.. all.Select(FixturePlans.ToDto)], await FixturePlans.Names(teams, tournament, ct));
    }
}

public sealed record MatchReportEvent(int TournamentId, int MatchId, int Number, string? PublicId);

public sealed class SetMatchReportHandler(IReadRepository<Competition> tournaments, IRepository<Stage> stages, IReadRepository<Team> teams, IIntegrationEvents events)
    : ICommandHandler<SetMatchReportCommand, Result<FixturePlanDto>>
{
    public async ValueTask<Result<FixturePlanDto>> Handle(SetMatchReportCommand c, CancellationToken ct)
    {
        var id = string.IsNullOrWhiteSpace(c.PublicId) ? null : c.PublicId.Trim();
        if (id is not null && !Match.IsReportId(id))
            return Result<FixturePlanDto>.Invalid(new ValidationError("publicId", $"The report is a post's public id: letters, digits, - and _, at most {Match.MaxReportIdLength}."));
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(c.TournamentId), ct);
        if (tournament is null) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        var all = await stages.ListAsync(new StagesOfSpec(c.TournamentId), ct);
        if (ResultSupport.Find(all, c.MatchId) is not var (stage, match)) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Match", c.MatchId));
        if (match.Version != c.Version) return Result<FixturePlanDto>.Conflict(Checks.Stale("Match", c.MatchId, match.Version, c.Version));
        if (id is not null && !match.HasResult) return Result<FixturePlanDto>.Conflict("Only a finished match has a report: record its result first.");
        if (match.ReportPublicId == id) return new FixturePlanDto(c.TournamentId, true, [.. all.Select(FixturePlans.ToDto)], await FixturePlans.Names(teams, tournament, ct));

        match.SetReport(id);
        events.Publish(TournamentEvents.ReportChanged, new MatchReportEvent(c.TournamentId, match.Id, match.Number, id), TournamentEvents.TournamentSubject(c.TournamentId));
        await stages.UpdateAsync(stage, ct);
        return new FixturePlanDto(c.TournamentId, true, [.. all.Select(FixturePlans.ToDto)], await FixturePlans.Names(teams, tournament, ct));
    }
}

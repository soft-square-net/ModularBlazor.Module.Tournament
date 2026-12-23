using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Tournaments;

namespace soft.square.net.WebApi.Modules.Tournament.UseCases.Fixtures;

/// <summary>One match as the API returns it. A team is null until earlier matches decide it, and then <c>HomeSource</c>/<c>AwaySource</c> say how (<c>winner:3</c>, <c>group:A:1</c>).</summary>
public sealed record MatchDto(int Round, int Number, int Tie, int Leg, string? Group, int? HomeTeamId, int? AwayTeamId, string? HomeSource, string? AwaySource, bool IsBye,
    int Id = 0, int Version = 0, int? HomeScore = null, int? AwayScore = null, int? HomePenalties = null, int? AwayPenalties = null, string? ReportPublicId = null, DateTimeOffset? KickoffAt = null,
    IReadOnlyList<MatchEventDto>? Events = null, bool ExtraTime = false, int? LiveHomeScore = null, int? LiveAwayScore = null, int? LiveMinute = null);

/// <summary>A goal or a card of a match: <c>Kind</c> is goal, penalty, own-goal, yellow or red; <c>TeamId</c> is the player's team (an own goal counts for the other side).</summary>
public sealed record MatchEventDto(string Kind, int TeamId, int Minute, string Player, string? Assist = null, int? PlayerId = null, int? AssistPlayerId = null);

/// <summary>One stage with its matches in play order.</summary>
public sealed record StageDto(string Kind, int Order, int Legs, int Rounds, IReadOnlyList<MatchDto> Matches, bool AwayGoals = false);

/// <summary>The planned fixtures with the names of the teams in them (by id), so a screen can draw them without more calls.</summary>
public sealed record FixturePlanDto(int TournamentId, bool Saved, IReadOnlyList<StageDto> Stages, IReadOnlyList<ParticipantNameDto> Teams);

/// <summary>A team's names, for drawing fixtures.</summary>
public sealed record ParticipantNameDto(int TeamId, string NameAr, string NameEn, string ShortName);

/// <summary>What the user asks for: the format and its settings, and optionally a shuffle number (the same number gives the same draw).</summary>
public sealed record FixtureRequest(string Format, int Legs = 1, int GroupCount = 2, int Advancing = 2, int? ShuffleSeed = null, bool ThirdPlace = false, bool AwayGoals = false)
{
    internal FixtureOptions ToOptions() => new(Format, Legs, GroupCount, Advancing, ShuffleSeed, ThirdPlace, AwayGoals);
}

public static class FixturePlans
{
    public static StageDto ToDto(PlannedStage s) =>
        new(s.Kind, s.Order, s.Legs, s.Rounds, [.. s.Matches.Select(m => new MatchDto(m.Round, m.Number, m.Tie, m.Leg, m.Group, m.HomeTeamId, m.AwayTeamId, m.HomeSource, m.AwaySource, m.IsBye))], s.AwayGoals);

    public static StageDto ToDto(Stage s) =>
        new(s.Kind, s.Order, s.Legs, s.Rounds, [.. s.Matches.OrderBy(m => m.Number).Select(m =>
            new MatchDto(m.Round, m.Number, m.Tie, m.Leg, m.Group, m.HomeTeamId, m.AwayTeamId, m.HomeSource, m.AwaySource, m.IsBye,
                m.Id, m.Version, m.HomeScore, m.AwayScore, m.HomePenalties, m.AwayPenalties, m.ReportPublicId, m.KickoffAt,
                [.. m.Events.Select(e => new MatchEventDto(e.Kind, e.TeamId, e.Minute, e.Player, e.Assist, e.PlayerId, e.AssistPlayerId))], m.ExtraTime, m.LiveHomeScore, m.LiveAwayScore, m.LiveMinute))], s.AwayGoals);

    public static async Task<IReadOnlyList<ParticipantNameDto>> Names(IReadRepository<Team> teams, Competition tournament, CancellationToken ct)
    {
        var map = await Participants.Load(teams, tournament, ct);
        return [.. tournament.Teams.Where(t => map.ContainsKey(t.TeamId)).Select(t => map[t.TeamId]).Select(t => new ParticipantNameDto(t.Id, t.NameAr, t.NameEn, t.ShortName))];
    }

    /// <summary>The teams in seed order: the order they were added to the tournament.</summary>
    public static List<int> Seeds(Competition tournament) => [.. tournament.Teams.OrderBy(t => t.Id).Select(t => t.TeamId)];

    public static Result<IReadOnlyList<PlannedStage>> Plan(Competition tournament, FixtureRequest request)
    {
        try { return Result<IReadOnlyList<PlannedStage>>.Success(FixtureGenerator.Generate(Seeds(tournament), request.ToOptions())); }
        catch (FixtureException e) { return Result<IReadOnlyList<PlannedStage>>.Invalid(new ValidationError(nameof(request.Format), e.Message)); }
    }
}

/// <summary>Plans fixtures for a tournament's teams and returns them without saving: a preview.</summary>
public sealed record PreviewFixturesQuery(int TournamentId, FixtureRequest Request) : IQuery<Result<FixturePlanDto>>;

public sealed class PreviewFixturesHandler(IReadRepository<Competition> tournaments, IReadRepository<Team> teams)
    : IQueryHandler<PreviewFixturesQuery, Result<FixturePlanDto>>
{
    public async ValueTask<Result<FixturePlanDto>> Handle(PreviewFixturesQuery q, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(q.TournamentId), ct);
        if (tournament is null) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Tournament", q.TournamentId));
        var plan = FixturePlans.Plan(tournament, q.Request);
        if (!plan.IsSuccess) return Result<FixturePlanDto>.Invalid(plan.ValidationErrors);
        return new FixturePlanDto(tournament.Id, false, [.. plan.Value.Select(FixturePlans.ToDto)], await FixturePlans.Names(teams, tournament, ct));
    }
}

/// <summary>
/// Plans fixtures and saves them as the tournament's draft, replacing any earlier plan. Refused while the tournament is
/// published (unpublish it first). Results arrive in T3; until then a plan can always be replaced.
/// </summary>
public sealed record SaveFixturesCommand(int TournamentId, int Version, FixtureRequest Request) : ICommand<Result<FixturePlanDto>>;

public sealed class SaveFixturesHandler(IRepository<Competition> tournaments, IRepository<Stage> stages, IReadRepository<Team> teams, TimeProvider clock)
    : ICommandHandler<SaveFixturesCommand, Result<FixturePlanDto>>
{
    public async ValueTask<Result<FixturePlanDto>> Handle(SaveFixturesCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionByIdSpec(c.TournamentId), ct);
        if (tournament is null) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        if (tournament.Version != c.Version) return Result<FixturePlanDto>.Conflict(Checks.Stale("Tournament", c.TournamentId, tournament.Version, c.Version));
        if (tournament.Published) return Result<FixturePlanDto>.Conflict("Unpublish the tournament before changing its fixtures.");

        var plan = FixturePlans.Plan(tournament, c.Request);
        if (!plan.IsSuccess) return Result<FixturePlanDto>.Invalid(plan.ValidationErrors);

        var existing = await stages.ListAsync(new StagesOfSpec(c.TournamentId), ct);
        if (existing.Any(st => st.Matches.Any(m => m.HasResult))) return Result<FixturePlanDto>.Conflict("Results are recorded; they must be cleared before the fixtures change.");
        if (existing.Count > 0) await stages.DeleteRangeAsync(existing, ct);
        await stages.AddRangeAsync([.. plan.Value.Select(p => Stage.From(c.TournamentId, p))], ct);

        tournament.FixturesChanged(clock.GetUtcNow());
        await tournaments.UpdateAsync(tournament, ct);
        return new FixturePlanDto(tournament.Id, true, [.. plan.Value.Select(FixturePlans.ToDto)], await FixturePlans.Names(teams, tournament, ct));
    }
}

/// <summary>The saved fixtures of a tournament (no stages: an empty plan).</summary>
public sealed record GetFixturesQuery(int TournamentId) : IQuery<Result<FixturePlanDto>>;

public sealed class GetFixturesHandler(IReadRepository<Competition> tournaments, IReadRepository<Stage> stages, IReadRepository<Team> teams)
    : IQueryHandler<GetFixturesQuery, Result<FixturePlanDto>>
{
    public async ValueTask<Result<FixturePlanDto>> Handle(GetFixturesQuery q, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(q.TournamentId), ct);
        if (tournament is null) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Tournament", q.TournamentId));
        var saved = await stages.ListAsync(new StagesReadSpec(q.TournamentId), ct);
        return new FixturePlanDto(tournament.Id, saved.Count > 0, [.. saved.Select(FixturePlans.ToDto)], await FixturePlans.Names(teams, tournament, ct));
    }
}

/// <summary>Deletes the saved fixtures of an unpublished tournament.</summary>
public sealed record ClearFixturesCommand(int TournamentId, int Version) : ICommand<Result>;

public sealed class ClearFixturesHandler(IRepository<Competition> tournaments, IRepository<Stage> stages, TimeProvider clock) : ICommandHandler<ClearFixturesCommand, Result>
{
    public async ValueTask<Result> Handle(ClearFixturesCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionByIdSpec(c.TournamentId), ct);
        if (tournament is null) return Result.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        if (tournament.Version != c.Version) return Result.Conflict(Checks.Stale("Tournament", c.TournamentId, tournament.Version, c.Version));
        if (tournament.Published) return Result.Conflict("Unpublish the tournament before changing its fixtures.");
        var existing = await stages.ListAsync(new StagesOfSpec(c.TournamentId), ct);
        if (existing.Count == 0) return Result.NoContent();
        if (existing.Any(st => st.Matches.Any(m => m.HasResult))) return Result.Conflict("Results are recorded; they must be cleared before the fixtures change.");
        await stages.DeleteRangeAsync(existing, ct);
        tournament.FixturesChanged(clock.GetUtcNow());
        await tournaments.UpdateAsync(tournament, ct);
        return Result.NoContent();
    }
}

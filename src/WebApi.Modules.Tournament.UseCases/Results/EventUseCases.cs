using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Fixtures;

namespace soft.square.net.WebApi.Modules.Tournament.UseCases.Results;

/// <summary>The data of <see cref="TournamentEvents.MatchEventsChanged"/>.</summary>
public sealed record MatchEventsEvent(int TournamentId, int MatchId, int Number, int Goals, int Cards);

/// <summary>One line of the top scorers: goals include penalties, never own goals; assists are the goals this player set up. <paramref name="PlayerId"/> is the roster player when the goals were linked to one.</summary>
public sealed record ScorerRowDto(int Rank, string Player, int TeamId, int Goals, int Penalties, int Assists, int? PlayerId = null);

/// <summary>One line of the discipline table.</summary>
public sealed record DisciplineRowDto(string Player, int TeamId, int Yellow, int Red, int? PlayerId = null);

/// <summary>The top scorers and the cards of a tournament, with the teams' names.</summary>
public sealed record ScorersDto(int TournamentId, IReadOnlyList<ScorerRowDto> Scorers, IReadOnlyList<DisciplineRowDto> Discipline, IReadOnlyList<ParticipantNameDto> Teams);

/// <summary>Replaces the goals and cards of a finished match (an empty list clears them). <paramref name="Version"/> is the match version the caller read.</summary>
public sealed record SetMatchEventsCommand(int TournamentId, int MatchId, int Version, IReadOnlyList<MatchEventDto> Events) : ICommand<Result<FixturePlanDto>>;

public sealed class SetMatchEventsHandler(IReadRepository<Competition> tournaments, IRepository<Stage> stages, IReadRepository<Team> teams, IReadRepository<Player> players, IIntegrationEvents events)
    : ICommandHandler<SetMatchEventsCommand, Result<FixturePlanDto>>
{
    public async ValueTask<Result<FixturePlanDto>> Handle(SetMatchEventsCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(c.TournamentId), ct);
        if (tournament is null) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        var all = await stages.ListAsync(new StagesOfSpec(c.TournamentId), ct);
        if (ResultSupport.Find(all, c.MatchId) is not var (stage, match)) return Result<FixturePlanDto>.NotFound(Checks.NotFound("Match", c.MatchId));
        if (match.Version != c.Version) return Result<FixturePlanDto>.Conflict(Checks.Stale("Match", c.MatchId, match.Version, c.Version));

        // Loads the line-ups of the match's stage into the stage already tracked here (same context), so the rule below can read them.
        await stages.ListAsync(new StageOfMatchSpec(c.TournamentId, c.MatchId), ct);

        var requested = c.Events ?? [];
        var ids = requested.SelectMany(e => new[] { e.PlayerId, e.AssistPlayerId }).OfType<int>().Distinct().ToList();
        var roster = ids.Count == 0 ? [] : (await players.ListAsync(new PlayersByIdsSpec(ids), ct)).ToDictionary(p => p.Id);
        var list = new List<MatchEvent>();
        foreach (var e in requested)
        {
            var scorer = EventPlayers.Link(roster, e.PlayerId, e.TeamId, e.Player);
            var assist = EventPlayers.Link(roster, e.AssistPlayerId, e.TeamId, e.Assist);
            if ((scorer.Error ?? assist.Error) is { } wrong) return Result<FixturePlanDto>.Invalid(new ValidationError("events", wrong));
            var outside = EventPlayers.OutsideLineup(match, e.TeamId, scorer.Id, roster) ?? EventPlayers.OutsideLineup(match, e.TeamId, assist.Id, roster);
            if (outside is not null) return Result<FixturePlanDto>.Invalid(new ValidationError("events", outside));
            list.Add(new MatchEvent(e.Kind ?? "", e.TeamId, e.Minute, scorer.Name ?? "", assist.Name, scorer.Id, assist.Id));
        }
        if (EventRules.Validate(match, list) is { } error) return Result<FixturePlanDto>.Invalid(new ValidationError("events", error));

        match.SetEvents(list);
        events.Publish(TournamentEvents.MatchEventsChanged,
            new MatchEventsEvent(c.TournamentId, match.Id, match.Number, list.Count(e => MatchEventKinds.IsGoal(e.Kind)), list.Count(e => MatchEventKinds.IsCard(e.Kind))),
            TournamentEvents.TournamentSubject(c.TournamentId));
        await stages.UpdateAsync(stage, ct);
        return new FixturePlanDto(c.TournamentId, true, [.. all.Select(FixturePlans.ToDto)], await FixturePlans.Names(teams, tournament, ct));
    }
}

/// <summary>
/// The player of an event: a roster player of the event's team gives the link and the name (the roster's Arabic name); a player of
/// the other team is an error; an id that is no longer on any roster is dropped and the typed name stays.
/// </summary>
public static class EventPlayers
{
    /// <summary>
    /// Once a team has a line-up for the match, a goal, assist or card linked to a player of that team must be by someone in it (a
    /// starter or on the bench). A team with no line-up, and a name typed without a link, are not checked. Null = fine, else a message.
    /// </summary>
    public static string? OutsideLineup(Match match, int teamId, int? playerId, IReadOnlyDictionary<int, Player> roster)
    {
        if (playerId is not int id) return null;
        var lineup = match.Lineup.Where(l => l.TeamId == teamId).ToList();
        if (lineup.Count == 0 || lineup.Any(l => l.PlayerId == id)) return null;
        return $"{(roster.TryGetValue(id, out var p) ? p.NameAr : "#" + id)} is not in the line-up of this team for this match.";
    }

    public static (int? Id, string? Name, string? Error) Link(IReadOnlyDictionary<int, Player> roster, int? id, int teamId, string? typed)
    {
        if (id is not int playerId) return (null, typed, null);
        if (!roster.TryGetValue(playerId, out var player)) return (null, typed, null);
        return player.TeamId == teamId ? (player.Id, player.NameAr, null) : (null, typed, $"{player.NameAr} is on the other team, not on the team of this event.");
    }
}

/// <summary>The top scorers and the cards of a tournament.</summary>
public sealed record GetScorersQuery(int TournamentId) : IQuery<Result<ScorersDto>>;

public sealed class GetScorersHandler(IReadRepository<Competition> tournaments, IReadRepository<Stage> stages, IReadRepository<Team> teams)
    : IQueryHandler<GetScorersQuery, Result<ScorersDto>>
{
    public async ValueTask<Result<ScorersDto>> Handle(GetScorersQuery q, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(q.TournamentId), ct);
        if (tournament is null) return Result<ScorersDto>.NotFound(Checks.NotFound("Tournament", q.TournamentId));
        var saved = await stages.ListAsync(new StagesReadSpec(q.TournamentId), ct);
        var (scorers, discipline) = MatchStats.Build(saved);
        return new ScorersDto(tournament.Id, scorers, discipline, await FixturePlans.Names(teams, tournament, ct));
    }
}

/// <summary>
/// Counts goals, assists and cards per player. A player linked to the roster is that player (one row, however the name was
/// spelled); an unlinked one is a name within a team, case-insensitive. The two are never merged.
/// </summary>
public static class MatchStats
{
    public static (List<ScorerRowDto> Scorers, List<DisciplineRowDto> Discipline) Build(IEnumerable<Stage> stages)
    {
        var events = stages.SelectMany(s => s.Matches).SelectMany(m => m.Events.Select(e => (Match: m, Event: e))).ToList();
        string Key(string player, int? id = null) => id is int i ? $"#{i}" : "n:" + player.Trim().ToUpperInvariant();

        var goals = events.Where(x => x.Event.Kind is MatchEventKinds.Goal or MatchEventKinds.Penalty)
            .GroupBy(x => (Team: x.Event.TeamId, Name: Key(x.Event.Player, x.Event.PlayerId)))
            .Select(g => (g.Key.Team, g.Key.Name, Display: g.First().Event.Player, Id: g.First().Event.PlayerId, Goals: g.Count(), Pens: g.Count(x => x.Event.Kind == MatchEventKinds.Penalty)))
            .ToList();
        var assists = events.Where(x => x.Event.Kind == MatchEventKinds.Goal && x.Event.Assist is not null)
            .GroupBy(x => (Team: x.Event.TeamId, Name: Key(x.Event.Assist!, x.Event.AssistPlayerId))).ToDictionary(g => g.Key, g => g.Count());

        var ordered = goals
            .Select(g => (g.Team, g.Display, g.Id, g.Goals, g.Pens, Assists: assists.GetValueOrDefault((g.Team, g.Name))))
            .OrderByDescending(r => r.Goals).ThenBy(r => r.Pens).ThenByDescending(r => r.Assists).ThenBy(r => r.Display, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.Team)
            .ToList();
        var scorers = new List<ScorerRowDto>();
        for (var i = 0; i < ordered.Count; i++)
        {
            var r = ordered[i];
            var previous = i > 0 ? ordered[i - 1] : default;
            var tied = i > 0 && previous.Goals == r.Goals && previous.Pens == r.Pens && previous.Assists == r.Assists;
            scorers.Add(new ScorerRowDto(tied ? scorers[i - 1].Rank : i + 1, r.Display, r.Team, r.Goals, r.Pens, r.Assists, r.Id));
        }

        var discipline = events.Where(x => MatchEventKinds.IsCard(x.Event.Kind))
            .GroupBy(x => (Team: x.Event.TeamId, Name: Key(x.Event.Player, x.Event.PlayerId)))
            .Select(g => new DisciplineRowDto(g.First().Event.Player, g.Key.Team, g.Count(x => x.Event.Kind == MatchEventKinds.Yellow), g.Count(x => x.Event.Kind == MatchEventKinds.Red), g.First().Event.PlayerId))
            .OrderByDescending(r => r.Red).ThenByDescending(r => r.Yellow).ThenBy(r => r.Player, StringComparer.CurrentCultureIgnoreCase).ToList();
        return (scorers, discipline);
    }
}

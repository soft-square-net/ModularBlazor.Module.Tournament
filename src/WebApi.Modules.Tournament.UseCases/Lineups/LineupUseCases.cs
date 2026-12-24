using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Tournament.Core;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Results;

namespace soft.square.net.WebApi.Modules.Tournament.UseCases.Lineups;

/// <summary>One line of a line-up to save: a roster player and whether this player captains the team. Starters come first, in the order given.</summary>
public sealed record LineupLineDto(int PlayerId, bool Captain = false);

/// <summary>A substitution to save: the player who goes off and the one who comes on, at a minute (1 to 150).</summary>
public sealed record SubstitutionLineDto(int Minute, int PlayerOffId, int PlayerOnId);

/// <summary>A player in a line-up as shown: the shirt number is the one copied when the line-up was saved.</summary>
public sealed record LineupPlayerDto(int PlayerId, string NameAr, string NameEn, int? ShirtNumber, string Position, bool Captain);

/// <summary>A substitution as shown.</summary>
public sealed record SubstitutionDto(int Minute, int PlayerOffId, int PlayerOnId);

/// <summary>Who played from which minute to which (only a player who took the field).</summary>
public sealed record PlayerMinutesDto(int PlayerId, int From, int To, int Minutes);

/// <summary>One team's line-up in a match: starters, bench, substitutions, and the minutes played once the match has a result.</summary>
public sealed record TeamLineupDto(int TeamId, IReadOnlyList<LineupPlayerDto> Starters, IReadOnlyList<LineupPlayerDto> Bench,
    IReadOnlyList<SubstitutionDto> Substitutions, IReadOnlyList<PlayerMinutesDto> Minutes);

/// <summary>
/// The line-ups of a match. <see cref="Version"/> is the match version to send back when saving. Both teams are always present
/// (empty when no line-up was announced); a side that is not known yet (a knockout slot) is null.
/// </summary>
public sealed record MatchLineupDto(int TournamentId, int MatchId, int Version, bool HasResult, TeamLineupDto? Home, TeamLineupDto? Away);

internal static class LineupViews
{
    public static async Task<MatchLineupDto> Build(IReadRepository<Player> players, Match match, SportProfile sport, CancellationToken ct)
    {
        var ids = match.Lineup.Select(e => e.PlayerId).Distinct().ToList();
        var roster = ids.Count == 0 ? [] : (await players.ListAsync(new PlayersByIdsSpec(ids), ct)).ToDictionary(p => p.Id);
        TeamLineupDto? Team(int? teamId) => teamId is int id ? Of(roster, match, sport, id) : null;
        return new MatchLineupDto(match.TournamentId, match.Id, match.Version, match.HasResult, Team(match.HomeTeamId), Team(match.AwayTeamId));
    }

    private static TeamLineupDto Of(IReadOnlyDictionary<int, Player> roster, Match match, SportProfile sport, int teamId)
    {
        // A player later deleted from the roster is left out; the rest of the line-up stays.
        List<LineupPlayerDto> Players(string role) => [.. match.Lineup.Where(e => e.TeamId == teamId && e.Role == role).OrderBy(e => e.Order)
            .Where(e => roster.ContainsKey(e.PlayerId))
            .Select(e => new LineupPlayerDto(e.PlayerId, roster[e.PlayerId].NameAr, roster[e.PlayerId].NameEn, e.ShirtNumber, roster[e.PlayerId].Position, e.Captain))];
        var minutes = match.HasResult ? MinutesPlayed.Compute(sport, match, teamId) : [];
        return new TeamLineupDto(teamId, Players(LineupRoles.Starter), Players(LineupRoles.Bench),
            [.. match.Substitutions.Where(s => s.TeamId == teamId).OrderBy(s => s.Minute).ThenBy(s => s.Order).Select(s => new SubstitutionDto(s.Minute, s.PlayerOffId, s.PlayerOnId))],
            [.. minutes.Where(m => roster.ContainsKey(m.PlayerId)).Select(m => new PlayerMinutesDto(m.PlayerId, m.From, m.To, m.Minutes))]);
    }
}

/// <summary>The data of <see cref="TournamentEvents.LineupChanged"/>: a team's line-up in one match changed (<c>Starters</c> 0: it was cleared).</summary>
public sealed record LineupChangedEvent(int TournamentId, int MatchId, int Number, int TeamId, int Starters, int Substitutions);

/// <summary>The line-ups of a match.</summary>
public sealed record GetMatchLineupQuery(int TournamentId, int MatchId) : IQuery<Result<MatchLineupDto>>;

public sealed class GetMatchLineupHandler(IReadRepository<Competition> tournaments, IReadRepository<Stage> stages, IReadRepository<Player> players)
    : IQueryHandler<GetMatchLineupQuery, Result<MatchLineupDto>>
{
    public async ValueTask<Result<MatchLineupDto>> Handle(GetMatchLineupQuery q, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(q.TournamentId), ct);
        if (tournament is null) return Result<MatchLineupDto>.NotFound(Checks.NotFound("Tournament", q.TournamentId));
        var found = await stages.ListAsync(new StageOfMatchReadSpec(q.TournamentId, q.MatchId), ct);
        if (ResultSupport.Find(found, q.MatchId) is not var (_, match)) return Result<MatchLineupDto>.NotFound(Checks.NotFound("Match", q.MatchId));
        return await LineupViews.Build(players, match, SportProfile.Get(tournament.Sport), ct);
    }
}

/// <summary>
/// Replaces one team's line-up and substitutions in a match (an empty line-up clears both). <paramref name="Version"/> is the match
/// version the caller read. Allowed before and after the result: line-ups are announced before kick-off, and corrected afterwards.
/// </summary>
public sealed record SetTeamLineupCommand(int TournamentId, int MatchId, int TeamId, int Version, IReadOnlyList<LineupLineDto> Starters,
    IReadOnlyList<LineupLineDto> Bench, IReadOnlyList<SubstitutionLineDto> Substitutions) : ICommand<Result<MatchLineupDto>>;

public sealed class SetTeamLineupHandler(IReadRepository<Competition> tournaments, IRepository<Stage> stages, IReadRepository<Player> players, IIntegrationEvents events)
    : ICommandHandler<SetTeamLineupCommand, Result<MatchLineupDto>>
{
    public async ValueTask<Result<MatchLineupDto>> Handle(SetTeamLineupCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(c.TournamentId), ct);
        if (tournament is null) return Result<MatchLineupDto>.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        var found = await stages.ListAsync(new StageOfMatchSpec(c.TournamentId, c.MatchId), ct);
        if (ResultSupport.Find(found, c.MatchId) is not var (stage, match)) return Result<MatchLineupDto>.NotFound(Checks.NotFound("Match", c.MatchId));
        if (match.Version != c.Version) return Result<MatchLineupDto>.Conflict(Checks.Stale("Match", c.MatchId, match.Version, c.Version));
        var sport = SportProfile.Get(tournament.Sport);

        var participant = tournament.Teams.FirstOrDefault(t => t.TeamId == c.TeamId);
        var roster = (await players.ListAsync(new PlayersOfTeamSpec(c.TeamId), ct)).ToDictionary(p => p.Id);
        // The team's squad for the tournament; with none set, its whole roster.
        var squad = participant is { Squad.Count: > 0 } ? participant.Squad.Where(m => roster.ContainsKey(m.PlayerId)).ToDictionary(m => m.PlayerId) : null;
        var allowed = squad is null ? roster.Keys.ToHashSet() : squad.Keys.ToHashSet();

        var starters = c.Starters ?? [];
        var bench = c.Bench ?? [];
        var entries = new List<LineupEntry>();
        foreach (var (line, role) in starters.Select(l => (l, LineupRoles.Starter)).Concat(bench.Select(l => (l, LineupRoles.Bench))))
        {
            // The number is copied now: the squad's own for this tournament, else the roster's.
            int? shirt = roster.TryGetValue(line.PlayerId, out var player) ? squad?.GetValueOrDefault(line.PlayerId)?.ShirtNumber ?? player.ShirtNumber : null;
            entries.Add(new LineupEntry(c.TeamId, line.PlayerId, role, shirt, line.Captain, entries.Count));
        }
        var subs = (c.Substitutions ?? []).Select((s, i) => new Substitution(c.TeamId, s.Minute, s.PlayerOffId, s.PlayerOnId, i)).ToList();
        if (LineupRules.Validate(sport, match, c.TeamId, entries, subs, allowed) is { } error)
            return Result<MatchLineupDto>.Invalid(new ValidationError("lineup", error));

        // A team that still has a line-up cannot leave out a player who already has a goal, card or assist in this match
        // (clearing the line-up is allowed: events are only checked against a line-up that exists).
        if (entries.Count > 0)
        {
            var inLineup = entries.Select(e => e.PlayerId).ToHashSet();
            foreach (var e in match.Events.Where(e => e.TeamId == c.TeamId))
            {
                if (e.PlayerId is int scorer && !inLineup.Contains(scorer))
                    return Result<MatchLineupDto>.Invalid(new ValidationError("lineup", $"{e.Player} has a goal or card in this match, so must stay in the line-up."));
                if (e.AssistPlayerId is int assist && !inLineup.Contains(assist))
                    return Result<MatchLineupDto>.Invalid(new ValidationError("lineup", $"{e.Assist ?? e.Player} has an assist in this match, so must stay in the line-up."));
            }
        }

        match.ReplaceLineup(c.TeamId, entries, subs);
        events.Publish(TournamentEvents.LineupChanged,
            new LineupChangedEvent(c.TournamentId, match.Id, match.Number, c.TeamId, entries.Count(e => e.Role == LineupRoles.Starter), subs.Count),
            TournamentEvents.TournamentSubject(c.TournamentId));
        await stages.UpdateAsync(stage, ct);
        return await LineupViews.Build(players, match, sport, ct);
    }
}

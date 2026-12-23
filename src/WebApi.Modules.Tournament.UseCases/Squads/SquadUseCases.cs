using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.UseCases.Squads;

/// <summary>A player in a squad. <see cref="ShirtNumber"/> is the number worn in this tournament: the squad's own, else the roster's.</summary>
public sealed record SquadMemberDto(int PlayerId, string NameAr, string NameEn, int? ShirtNumber, string Position);

/// <summary>The squad a team brings to a tournament.</summary>
public sealed record SquadDto(int TournamentId, int TeamId, IReadOnlyList<SquadMemberDto> Members);

/// <summary>One line of the squad to save: a roster player and, optionally, the shirt number for this tournament.</summary>
public sealed record SquadLineDto(int PlayerId, int? ShirtNumber);

internal static class SquadViews
{
    /// <summary>The squad's players in shirt-number order (no number last), skipping a member whose player has since left the roster.</summary>
    public static IReadOnlyList<SquadMemberDto> Members(Participant participant, IEnumerable<Player> roster)
    {
        var byId = roster.ToDictionary(p => p.Id);
        return [.. participant.Squad
            .Where(m => byId.ContainsKey(m.PlayerId))
            .Select(m => (Member: m, Player: byId[m.PlayerId]))
            .Select(x => new SquadMemberDto(x.Player.Id, x.Player.NameAr, x.Player.NameEn, x.Member.ShirtNumber ?? x.Player.ShirtNumber, x.Player.Position))
            .OrderBy(m => m.ShirtNumber is null).ThenBy(m => m.ShirtNumber).ThenBy(m => m.NameAr, StringComparer.CurrentCulture)];
    }
}

/// <summary>The squad of a team in a tournament (empty when none was chosen).</summary>
public sealed record GetSquadQuery(int TournamentId, int TeamId) : IQuery<Result<SquadDto>>;

public sealed class GetSquadHandler(IReadRepository<Competition> tournaments, IReadRepository<Player> players) : IQueryHandler<GetSquadQuery, Result<SquadDto>>
{
    public async ValueTask<Result<SquadDto>> Handle(GetSquadQuery q, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(q.TournamentId), ct);
        if (tournament is null) return Result<SquadDto>.NotFound(Checks.NotFound("Tournament", q.TournamentId));
        if (tournament.Teams.FirstOrDefault(t => t.TeamId == q.TeamId) is not { } participant)
            return Result<SquadDto>.NotFound(Checks.NotFound("Team", q.TeamId));
        var roster = await players.ListAsync(new PlayersOfTeamSpec(q.TeamId), ct);
        return new SquadDto(q.TournamentId, q.TeamId, SquadViews.Members(participant, roster));
    }
}

/// <summary>Replaces the squad of a team in a tournament with these roster players (an empty list clears it).</summary>
public sealed record SetSquadCommand(int TournamentId, int TeamId, IReadOnlyList<SquadLineDto> Lines) : ICommand<Result<SquadDto>>;

public sealed class SetSquadHandler(IRepository<Competition> tournaments, IReadRepository<Player> players, TimeProvider clock) : ICommandHandler<SetSquadCommand, Result<SquadDto>>
{
    public async ValueTask<Result<SquadDto>> Handle(SetSquadCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionByIdSpec(c.TournamentId), ct);
        if (tournament is null) return Result<SquadDto>.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        if (tournament.Teams.All(t => t.TeamId != c.TeamId)) return Result<SquadDto>.NotFound(Checks.NotFound("Team", c.TeamId));
        var roster = await players.ListAsync(new PlayersOfTeamSpec(c.TeamId), ct);
        var lines = c.Lines ?? [];
        if (lines.FirstOrDefault(l => roster.All(p => p.Id != l.PlayerId)) is { } stranger)
            return Result<SquadDto>.Invalid(new ValidationError("lines", $"Player {stranger.PlayerId} is not on this team's roster."));
        tournament.SetSquad(c.TeamId, [.. lines.Select(l => new SquadEntry(l.PlayerId, l.ShirtNumber))], clock.GetUtcNow()); // a broken rule is a DomainException: the problems filter answers 400
        await tournaments.UpdateAsync(tournament, ct);
        return new SquadDto(c.TournamentId, c.TeamId, SquadViews.Members(tournament.Teams.First(t => t.TeamId == c.TeamId), roster));
    }
}

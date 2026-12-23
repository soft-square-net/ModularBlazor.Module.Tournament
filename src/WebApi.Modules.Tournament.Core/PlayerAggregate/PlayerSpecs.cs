namespace soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;

/// <summary>One player, tracked (for changing it).</summary>
public sealed class PlayerByIdSpec : SingleResultSpecification<Player>
{
    public PlayerByIdSpec(int id) => Query.Where(p => p.Id == id);
}

/// <summary>A team's roster, tracked, in shirt-number order (players without a number last, then by Arabic name).</summary>
public sealed class PlayersOfTeamSpec : Specification<Player>
{
    public PlayersOfTeamSpec(int teamId) =>
        Query.Where(p => p.TeamId == teamId).OrderBy(p => p.ShirtNumber == null).ThenBy(p => p.ShirtNumber).ThenBy(p => p.NameAr).ThenBy(p => p.Id);
}

/// <summary>The players with these ids (any team of the tenant), untracked.</summary>
public sealed class PlayersByIdsSpec : Specification<Player>
{
    public PlayersByIdsSpec(IReadOnlyCollection<int> ids) => Query.Where(p => ids.Contains(p.Id)).AsNoTracking();
}

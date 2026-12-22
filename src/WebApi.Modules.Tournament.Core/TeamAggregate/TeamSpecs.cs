namespace soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;

/// <summary>One team, tracked (for changing it).</summary>
public sealed class TeamByIdSpec : SingleResultSpecification<Team>
{
    public TeamByIdSpec(int id) => Query.Where(t => t.Id == id);
}

/// <summary>
/// One page of teams in Arabic name order, untracked, optionally only those whose Arabic, English or short name
/// contains the text (lowered on both sides, the same on every engine). <c>CountAsync</c> ignores the paging.
/// </summary>
public sealed class TeamsPageSpec : Specification<Team>
{
    public TeamsPageSpec(string? search, int page, int pageSize)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            Query.Where(t => t.NameAr.ToLower().Contains(term) || t.NameEn.ToLower().Contains(term) || t.ShortName.ToLower().Contains(term));
        }
        Query.OrderBy(t => t.NameAr).ThenBy(t => t.Id).Skip((page - 1) * pageSize).Take(pageSize).AsNoTracking();
    }
}

/// <summary>The teams with these ids, untracked.</summary>
public sealed class TeamsByIdsSpec : Specification<Team>
{
    public TeamsByIdsSpec(IReadOnlyCollection<int> ids) => Query.Where(t => ids.Contains(t.Id)).AsNoTracking();
}

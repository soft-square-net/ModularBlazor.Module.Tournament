namespace soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;

/// <summary>One tournament with its teams, tracked (for changing it).</summary>
public sealed class CompetitionByIdSpec : SingleResultSpecification<Competition>
{
    public CompetitionByIdSpec(int id) => Query.Where(t => t.Id == id).Include(t => t.Teams).ThenInclude(p => p.Squad);
}

/// <summary>One tournament with its teams, untracked (for reading).</summary>
public sealed class CompetitionReadSpec : SingleResultSpecification<Competition>
{
    public CompetitionReadSpec(int id) => Query.Where(t => t.Id == id).Include(t => t.Teams).ThenInclude(p => p.Squad).AsNoTracking();
}

/// <summary>One page of tournaments, newest first, with their teams (for the counts), untracked.</summary>
public sealed class CompetitionsPageSpec : Specification<Competition>
{
    public CompetitionsPageSpec(string? search, int page, int pageSize)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            Query.Where(t => t.NameAr.ToLower().Contains(term) || t.NameEn.ToLower().Contains(term));
        }
        Query.OrderByDescending(t => t.Id).Skip((page - 1) * pageSize).Take(pageSize).Include(t => t.Teams).AsNoTracking();
    }
}

/// <summary>The tournaments a team takes part in (to refuse deleting a team that is in use).</summary>
public sealed class CompetitionsWithTeamSpec : Specification<Competition>
{
    public CompetitionsWithTeamSpec(int teamId) => Query.Where(t => t.Teams.Any(x => x.TeamId == teamId)).AsNoTracking();
}

/// <summary>One page of published tournaments, newest first (what the public sees), untracked.</summary>
public sealed class PublishedCompetitionsPageSpec : Specification<Competition>
{
    public PublishedCompetitionsPageSpec(int page, int pageSize) =>
        Query.Where(t => t.Published).OrderByDescending(t => t.Id).Skip((page - 1) * pageSize).Take(pageSize).Include(t => t.Teams).AsNoTracking();
}

namespace soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;

/// <summary>The stages of a tournament with their matches, tracked (to replace or delete them).</summary>
public sealed class StagesOfSpec : Specification<Stage>
{
    public StagesOfSpec(int tournamentId) => Query.Where(s => s.TournamentId == tournamentId).Include(s => s.Matches).ThenInclude(m => m.Events).OrderBy(s => s.Order);
}

/// <summary>The stages of a tournament with their matches, untracked (to read).</summary>
public sealed class StagesReadSpec : Specification<Stage>
{
    public StagesReadSpec(int tournamentId) => Query.Where(s => s.TournamentId == tournamentId).Include(s => s.Matches).ThenInclude(m => m.Events).OrderBy(s => s.Order).AsNoTracking();
}

/// <summary>Whether a tournament has any stage (cheap: no matches loaded).</summary>
public sealed class AnyStageSpec : Specification<Stage>
{
    public AnyStageSpec(int tournamentId) => Query.Where(s => s.TournamentId == tournamentId);
}

/// <summary>The stage with the match a report (a Content post's public id) is linked to, untracked; none when no match has it.</summary>
public sealed class StageOfReportSpec : Specification<Stage>
{
    public StageOfReportSpec(string reportPublicId) =>
        Query.Where(s => s.Matches.Any(m => m.ReportPublicId == reportPublicId)).Include(s => s.Matches).AsNoTracking();
}

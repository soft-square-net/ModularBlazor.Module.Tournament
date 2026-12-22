namespace soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;

/// <summary>The stages of a tournament with their matches, tracked (to replace or delete them).</summary>
public sealed class StagesOfSpec : Specification<Stage>
{
    public StagesOfSpec(int tournamentId) => Query.Where(s => s.TournamentId == tournamentId).Include(s => s.Matches).OrderBy(s => s.Order);
}

/// <summary>The stages of a tournament with their matches, untracked (to read).</summary>
public sealed class StagesReadSpec : Specification<Stage>
{
    public StagesReadSpec(int tournamentId) => Query.Where(s => s.TournamentId == tournamentId).Include(s => s.Matches).OrderBy(s => s.Order).AsNoTracking();
}

/// <summary>Whether a tournament has any stage (cheap: no matches loaded).</summary>
public sealed class AnyStageSpec : Specification<Stage>
{
    public AnyStageSpec(int tournamentId) => Query.Where(s => s.TournamentId == tournamentId);
}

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

/// <summary>The stages of a tournament with their matches' goals, cards, line-ups and substitutions, untracked (to add up minutes played).</summary>
public sealed class StagesWithLineupsReadSpec : Specification<Stage>
{
    public StagesWithLineupsReadSpec(int tournamentId) =>
        Query.Where(s => s.TournamentId == tournamentId)
            .Include(s => s.Matches).ThenInclude(m => m.Events)
            .Include(s => s.Matches).ThenInclude(m => m.Lineup)
            .Include(s => s.Matches).ThenInclude(m => m.Substitutions)
            .OrderBy(s => s.Order).AsNoTracking();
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

/// <summary>The stage that holds one match, with its matches' goals, cards, line-ups and substitutions, tracked (to change a line-up).</summary>
public sealed class StageOfMatchSpec : Specification<Stage>
{
    public StageOfMatchSpec(int tournamentId, int matchId) =>
        Query.Where(s => s.TournamentId == tournamentId && s.Matches.Any(m => m.Id == matchId))
            .Include(s => s.Matches).ThenInclude(m => m.Events)
            .Include(s => s.Matches).ThenInclude(m => m.Lineup)
            .Include(s => s.Matches).ThenInclude(m => m.Substitutions);
}

/// <summary>The same as <see cref="StageOfMatchSpec"/>, untracked (to read a line-up).</summary>
public sealed class StageOfMatchReadSpec : Specification<Stage>
{
    public StageOfMatchReadSpec(int tournamentId, int matchId) =>
        Query.Where(s => s.TournamentId == tournamentId && s.Matches.Any(m => m.Id == matchId))
            .Include(s => s.Matches).ThenInclude(m => m.Events)
            .Include(s => s.Matches).ThenInclude(m => m.Lineup)
            .Include(s => s.Matches).ThenInclude(m => m.Substitutions).AsNoTracking();
}

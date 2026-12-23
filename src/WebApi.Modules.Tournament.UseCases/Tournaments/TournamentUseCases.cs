using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Tournament.Core;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.UseCases.Tournaments;

/// <summary>A team taking part, with its names.</summary>
public sealed record ParticipantDto(int TeamId, string NameAr, string NameEn, string ShortName);

/// <summary>A tournament as the API returns it. <see cref="Version"/> goes back with every change.</summary>
public sealed record TournamentDto(int Id, string NameAr, string NameEn, string Sport, DateOnly? StartsOn, DateOnly? EndsOn, bool Published,
    int TeamCount, IReadOnlyList<ParticipantDto> Teams, string CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, int Version,
    bool AutoReport = false, string? ReportCategoryId = null)
{
    public static TournamentDto From(Competition t, IReadOnlyDictionary<int, Team>? teams = null) =>
        new(t.Id, t.NameAr, t.NameEn, t.Sport, t.StartsOn, t.EndsOn, t.Published, t.Teams.Count,
            [.. t.Teams.Select(x => teams is not null && teams.TryGetValue(x.TeamId, out var team)
                ? new ParticipantDto(x.TeamId, team.NameAr, team.NameEn, team.ShortName)
                : new ParticipantDto(x.TeamId, "", "", ""))],
            t.CreatedBy, t.CreatedAt, t.UpdatedAt, t.Version, t.AutoReport, t.ReportCategoryId);
}

/// <summary>A sport profile as the API returns it (for the sport choice).</summary>
public sealed record SportDto(string Key, string ScoreUnit, bool AllowsDraw, int WinPoints, int DrawPoints, int LossPoints, bool HasExtraTime, bool HasPenalties,
    int? SideSize = null, int MaxBench = 0, int? MaxSubstitutions = null)
{
    /// <summary><see cref="SideSize"/> is null for a sport without line-ups; <see cref="MaxSubstitutions"/> is null when the sport sets no cap.</summary>
    public static SportDto From(SportProfile p) => new(p.Key, p.ScoreUnit, p.AllowsDraw, p.WinPoints, p.DrawPoints, p.LossPoints, p.HasExtraTime, p.HasPenalties, p.SideSize, p.MaxBench, p.MaxSubstitutions);
}

/// <summary>Start a tournament as a draft; the caller is recorded as its creator.</summary>
public sealed record CreateTournamentCommand(string NameAr, string? NameEn, string? Sport, DateOnly? StartsOn, DateOnly? EndsOn)
    : ICommand<Result<TournamentDto>>;

public sealed class CreateTournamentHandler(IRepository<Competition> tournaments, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<CreateTournamentCommand, Result<TournamentDto>>
{
    public async ValueTask<Result<TournamentDto>> Handle(CreateTournamentCommand c, CancellationToken ct)
    {
        if (access.UserId is not { Length: > 0 } me) return Result<TournamentDto>.Unauthorized("Sign in first.");
        var tournament = await tournaments.AddAsync(Competition.Create(me, c.NameAr, c.NameEn, c.Sport, c.StartsOn, c.EndsOn, clock.GetUtcNow()), ct);
        return TournamentDto.From(tournament);
    }
}

/// <summary>Change a tournament's details. <paramref name="Version"/> is the version the caller read.</summary>
public sealed record EditTournamentCommand(int Id, int Version, string NameAr, string? NameEn, string? Sport, DateOnly? StartsOn, DateOnly? EndsOn)
    : ICommand<Result<TournamentDto>>;

public sealed class EditTournamentHandler(IRepository<Competition> tournaments, IReadRepository<Team> teams, IIntegrationEvents events, TimeProvider clock)
    : ICommandHandler<EditTournamentCommand, Result<TournamentDto>>
{
    public async ValueTask<Result<TournamentDto>> Handle(EditTournamentCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionByIdSpec(c.Id), ct);
        if (tournament is null) return Result<TournamentDto>.NotFound(Checks.NotFound("Tournament", c.Id));
        if (tournament.Version != c.Version) return Result<TournamentDto>.Conflict(Checks.Stale("Tournament", c.Id, tournament.Version, c.Version));
        tournament.Edit(c.NameAr, c.NameEn, c.Sport, c.StartsOn, c.EndsOn, clock.GetUtcNow());
        if (tournament.Published)
            events.Publish(TournamentEvents.TournamentChanged, new TournamentPublication(tournament.Id, tournament.Version, tournament.NameAr, tournament.NameEn, tournament.Sport),
                TournamentEvents.TournamentSubject(tournament.Id));
        await tournaments.UpdateAsync(tournament, ct);
        return TournamentDto.From(tournament, await Participants.Load(teams, tournament, ct));
    }
}

/// <summary>
/// Choose whether saving a result makes a draft report in Content, and the Content category it is written in (needed when on).
/// <paramref name="Version"/> is the version the caller read. Nothing is published: readers see no change.
/// </summary>
public sealed record SetReportSettingsCommand(int Id, int Version, bool AutoReport, string? CategoryId) : ICommand<Result<TournamentDto>>;

public sealed class SetReportSettingsHandler(IRepository<Competition> tournaments, IReadRepository<Team> teams, TimeProvider clock)
    : ICommandHandler<SetReportSettingsCommand, Result<TournamentDto>>
{
    public async ValueTask<Result<TournamentDto>> Handle(SetReportSettingsCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionByIdSpec(c.Id), ct);
        if (tournament is null) return Result<TournamentDto>.NotFound(Checks.NotFound("Tournament", c.Id));
        if (tournament.Version != c.Version) return Result<TournamentDto>.Conflict(Checks.Stale("Tournament", c.Id, tournament.Version, c.Version));
        tournament.SetReportSettings(c.AutoReport, c.CategoryId, clock.GetUtcNow());
        await tournaments.UpdateAsync(tournament, ct);
        return TournamentDto.From(tournament, await Participants.Load(teams, tournament, ct));
    }
}

/// <summary>Delete an unpublished tournament, with its list of participants.</summary>
public sealed record DeleteTournamentCommand(int Id, int Version) : ICommand<Result>;

public sealed class DeleteTournamentHandler(IRepository<Competition> tournaments) : ICommandHandler<DeleteTournamentCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteTournamentCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionByIdSpec(c.Id), ct);
        if (tournament is null) return Result.NotFound(Checks.NotFound("Tournament", c.Id));
        if (tournament.Version != c.Version) return Result.Conflict(Checks.Stale("Tournament", c.Id, tournament.Version, c.Version));
        if (tournament.Published) return Result.Conflict("Unpublish the tournament before deleting it.");
        await tournaments.DeleteAsync(tournament, ct);
        return Result.NoContent();
    }
}

/// <summary>One tournament with its participants.</summary>
public sealed record GetTournamentQuery(int Id) : IQuery<Result<TournamentDto>>;

public sealed class GetTournamentHandler(IReadRepository<Competition> tournaments, IReadRepository<Team> teams)
    : IQueryHandler<GetTournamentQuery, Result<TournamentDto>>
{
    public async ValueTask<Result<TournamentDto>> Handle(GetTournamentQuery q, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(q.Id), ct);
        return tournament is null
            ? Result<TournamentDto>.NotFound(Checks.NotFound("Tournament", q.Id))
            : TournamentDto.From(tournament, await Participants.Load(teams, tournament, ct));
    }
}

/// <summary>One page of tournaments, newest first, optionally those containing <paramref name="Search"/> in a name. The participants are not listed, only counted.</summary>
public sealed record ListTournamentsQuery(string? Search = null, int Page = 1, int PageSize = 20) : IQuery<Result<ResultPage<TournamentDto>>>;

public sealed class ListTournamentsHandler(IReadRepository<Competition> tournaments, IOptions<TournamentOptions> options)
    : IQueryHandler<ListTournamentsQuery, Result<ResultPage<TournamentDto>>>
{
    public async ValueTask<Result<ResultPage<TournamentDto>>> Handle(ListTournamentsQuery q, CancellationToken ct)
    {
        var paging = Checks.Page(q.Page, q.PageSize, options.Value.MaxPageSize);
        if (!paging.IsSuccess) return paging.As<ResultPage<TournamentDto>>();
        var spec = new CompetitionsPageSpec(q.Search, q.Page, q.PageSize);
        var items = await tournaments.ListAsync(spec, ct);
        var total = await tournaments.CountAsync(spec, ct);
        return new ResultPage<TournamentDto>([.. items.Select(t => TournamentDto.From(t))], q.Page, q.PageSize, total);
    }
}

/// <summary>The sport profiles a tournament can use.</summary>
public sealed record ListSportsQuery : IQuery<Result<IReadOnlyList<SportDto>>>;

public sealed class ListSportsHandler : IQueryHandler<ListSportsQuery, Result<IReadOnlyList<SportDto>>>
{
    public ValueTask<Result<IReadOnlyList<SportDto>>> Handle(ListSportsQuery q, CancellationToken ct) =>
        ValueTask.FromResult(Result<IReadOnlyList<SportDto>>.Success([.. SportProfile.All.Select(SportDto.From)]));
}

/// <summary>Add a team to a tournament's participants.</summary>
public sealed record AddParticipantCommand(int TournamentId, int Version, int TeamId) : ICommand<Result<TournamentDto>>;

public sealed class AddParticipantHandler(IRepository<Competition> tournaments, IReadRepository<Team> teams, IReadRepository<Stage> stages, TimeProvider clock)
    : ICommandHandler<AddParticipantCommand, Result<TournamentDto>>
{
    public async ValueTask<Result<TournamentDto>> Handle(AddParticipantCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionByIdSpec(c.TournamentId), ct);
        if (tournament is null) return Result<TournamentDto>.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        if (tournament.Version != c.Version) return Result<TournamentDto>.Conflict(Checks.Stale("Tournament", c.TournamentId, tournament.Version, c.Version));
        if (await stages.AnyAsync(new AnyStageSpec(c.TournamentId), ct))
            return Result<TournamentDto>.Conflict("The tournament has fixtures; clear them before changing its teams.");
        if (await teams.FirstOrDefaultAsync(new TeamByIdSpec(c.TeamId), ct) is null)
            return Result<TournamentDto>.NotFound(Checks.NotFound("Team", c.TeamId));
        tournament.AddTeam(c.TeamId, clock.GetUtcNow());
        await tournaments.UpdateAsync(tournament, ct);
        return TournamentDto.From(tournament, await Participants.Load(teams, tournament, ct));
    }
}

/// <summary>Remove a team from an unpublished tournament.</summary>
public sealed record RemoveParticipantCommand(int TournamentId, int Version, int TeamId) : ICommand<Result<TournamentDto>>;

public sealed class RemoveParticipantHandler(IRepository<Competition> tournaments, IReadRepository<Team> teams, IReadRepository<Stage> stages, TimeProvider clock)
    : ICommandHandler<RemoveParticipantCommand, Result<TournamentDto>>
{
    public async ValueTask<Result<TournamentDto>> Handle(RemoveParticipantCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionByIdSpec(c.TournamentId), ct);
        if (tournament is null) return Result<TournamentDto>.NotFound(Checks.NotFound("Tournament", c.TournamentId));
        if (tournament.Version != c.Version) return Result<TournamentDto>.Conflict(Checks.Stale("Tournament", c.TournamentId, tournament.Version, c.Version));
        if (await stages.AnyAsync(new AnyStageSpec(c.TournamentId), ct))
            return Result<TournamentDto>.Conflict("The tournament has fixtures; clear them before changing its teams.");
        tournament.RemoveTeam(c.TeamId, clock.GetUtcNow());
        await tournaments.UpdateAsync(tournament, ct);
        return TournamentDto.From(tournament, await Participants.Load(teams, tournament, ct));
    }
}

/// <summary>Publish (<paramref name="Published"/> true) or take down a tournament. Publishing sends <see cref="TournamentEvents.TournamentPublished"/>.</summary>
public sealed record SetPublishedCommand(int Id, int Version, bool Published) : ICommand<Result<TournamentDto>>;

/// <summary>
/// Changes the state through the aggregate and publishes the event in the same save: <c>Publish</c> only adds a row to
/// the module's outbox, saved by the same <c>UpdateAsync</c>, and sent once that save commits (never when it fails).
/// </summary>
public sealed class SetPublishedHandler(IRepository<Competition> tournaments, IReadRepository<Team> teams, IIntegrationEvents events, TimeProvider clock)
    : ICommandHandler<SetPublishedCommand, Result<TournamentDto>>
{
    public async ValueTask<Result<TournamentDto>> Handle(SetPublishedCommand c, CancellationToken ct)
    {
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionByIdSpec(c.Id), ct);
        if (tournament is null) return Result<TournamentDto>.NotFound(Checks.NotFound("Tournament", c.Id));
        if (tournament.Version != c.Version) return Result<TournamentDto>.Conflict(Checks.Stale("Tournament", c.Id, tournament.Version, c.Version));
        if (tournament.Published != c.Published)
        {
            if (c.Published) tournament.Publish(clock.GetUtcNow()); else tournament.Unpublish(clock.GetUtcNow());
            events.Publish(c.Published ? TournamentEvents.TournamentPublished : TournamentEvents.TournamentUnpublished,
                new TournamentPublication(tournament.Id, tournament.Version, tournament.NameAr, tournament.NameEn, tournament.Sport),
                TournamentEvents.TournamentSubject(tournament.Id));
            await tournaments.UpdateAsync(tournament, ct);
        }
        return TournamentDto.From(tournament, await Participants.Load(teams, tournament, ct));
    }
}

/// <summary>Reads the participants' names for a tournament.</summary>
internal static class Participants
{
    public static async Task<IReadOnlyDictionary<int, Team>> Load(IReadRepository<Team> teams, Competition tournament, CancellationToken ct)
    {
        var ids = tournament.Teams.Select(t => t.TeamId).ToList();
        if (ids.Count == 0) return new Dictionary<int, Team>();
        return (await teams.ListAsync(new TeamsByIdsSpec(ids), ct)).ToDictionary(t => t.Id);
    }
}

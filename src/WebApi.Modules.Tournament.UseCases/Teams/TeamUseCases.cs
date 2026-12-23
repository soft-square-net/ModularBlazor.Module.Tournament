using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.UseCases.Teams;

/// <summary>A team as the API returns it. <see cref="Version"/> goes back with an edit or a delete.</summary>
public sealed record TeamDto(int Id, string NameAr, string NameEn, string ShortName, string CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, int Version)
{
    public static TeamDto From(Team team) =>
        new(team.Id, team.NameAr, team.NameEn, team.ShortName, team.CreatedBy, team.CreatedAt, team.UpdatedAt, team.Version);
}

/// <summary>Add a team; the caller is recorded as its creator.</summary>
public sealed record CreateTeamCommand(string NameAr, string? NameEn, string? ShortName) : ICommand<Result<TeamDto>>;

public sealed class CreateTeamHandler(IRepository<Team> teams, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<CreateTeamCommand, Result<TeamDto>>
{
    public async ValueTask<Result<TeamDto>> Handle(CreateTeamCommand command, CancellationToken ct)
    {
        if (access.UserId is not { Length: > 0 } me) return Result<TeamDto>.Unauthorized("Sign in first.");
        var team = await teams.AddAsync(Team.Create(me, command.NameAr, command.NameEn, command.ShortName, clock.GetUtcNow()), ct);
        return TeamDto.From(team);
    }
}

/// <summary>Change a team's names. <paramref name="Version"/> is the version the caller read.</summary>
public sealed record EditTeamCommand(int Id, int Version, string NameAr, string? NameEn, string? ShortName) : ICommand<Result<TeamDto>>;

public sealed class EditTeamHandler(IRepository<Team> teams, TimeProvider clock) : ICommandHandler<EditTeamCommand, Result<TeamDto>>
{
    public async ValueTask<Result<TeamDto>> Handle(EditTeamCommand command, CancellationToken ct)
    {
        var team = await teams.FirstOrDefaultAsync(new TeamByIdSpec(command.Id), ct);
        if (team is null) return Result<TeamDto>.NotFound(Checks.NotFound("Team", command.Id));
        if (team.Version != command.Version) return Result<TeamDto>.Conflict(Checks.Stale("Team", command.Id, team.Version, command.Version));
        team.Edit(command.NameAr, command.NameEn, command.ShortName, clock.GetUtcNow());
        await teams.UpdateAsync(team, ct);
        return TeamDto.From(team);
    }
}

/// <summary>Delete a team that takes part in no tournament, with its roster.</summary>
public sealed record DeleteTeamCommand(int Id, int Version) : ICommand<Result>;

public sealed class DeleteTeamHandler(IRepository<Team> teams, IReadRepository<Competition> tournaments, IRepository<Player> players) : ICommandHandler<DeleteTeamCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteTeamCommand command, CancellationToken ct)
    {
        var team = await teams.FirstOrDefaultAsync(new TeamByIdSpec(command.Id), ct);
        if (team is null) return Result.NotFound(Checks.NotFound("Team", command.Id));
        if (team.Version != command.Version) return Result.Conflict(Checks.Stale("Team", command.Id, team.Version, command.Version));
        if (await tournaments.AnyAsync(new CompetitionsWithTeamSpec(command.Id), ct))
            return Result.Conflict("The team takes part in a tournament; remove it from there first.");
        var roster = await players.ListAsync(new PlayersOfTeamSpec(team.Id), ct);
        if (roster.Count > 0) await players.DeleteRangeAsync(roster, ct);
        await teams.DeleteAsync(team, ct);
        return Result.NoContent();
    }
}

/// <summary>One team.</summary>
public sealed record GetTeamQuery(int Id) : IQuery<Result<TeamDto>>;

public sealed class GetTeamHandler(IReadRepository<Team> teams) : IQueryHandler<GetTeamQuery, Result<TeamDto>>
{
    public async ValueTask<Result<TeamDto>> Handle(GetTeamQuery query, CancellationToken ct)
    {
        var team = await teams.FirstOrDefaultAsync(new TeamByIdSpec(query.Id), ct);
        return team is null ? Result<TeamDto>.NotFound(Checks.NotFound("Team", query.Id)) : TeamDto.From(team);
    }
}

/// <summary>One page of teams by Arabic name, optionally those containing <paramref name="Search"/> (ignoring case).</summary>
public sealed record ListTeamsQuery(string? Search = null, int Page = 1, int PageSize = 20) : IQuery<Result<ResultPage<TeamDto>>>;

public sealed class ListTeamsHandler(IReadRepository<Team> teams, IOptions<TournamentOptions> options)
    : IQueryHandler<ListTeamsQuery, Result<ResultPage<TeamDto>>>
{
    public async ValueTask<Result<ResultPage<TeamDto>>> Handle(ListTeamsQuery query, CancellationToken ct)
    {
        var paging = Checks.Page(query.Page, query.PageSize, options.Value.MaxPageSize);
        if (!paging.IsSuccess) return paging.As<ResultPage<TeamDto>>();
        var spec = new TeamsPageSpec(query.Search, query.Page, query.PageSize);
        var items = await teams.ListAsync(spec, ct);
        var total = await teams.CountAsync(spec, ct); // counts without the paging
        return new ResultPage<TeamDto>([.. items.Select(TeamDto.From)], query.Page, query.PageSize, total);
    }
}

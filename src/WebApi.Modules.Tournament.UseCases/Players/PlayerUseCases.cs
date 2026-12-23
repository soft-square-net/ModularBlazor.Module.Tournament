using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.UseCases.Players;

/// <summary>A player as the API returns it. <see cref="Version"/> goes back with an edit or a delete.</summary>
public sealed record PlayerDto(int Id, int TeamId, string NameAr, string NameEn, int? ShirtNumber, string Position, DateTimeOffset UpdatedAt, int Version)
{
    public static PlayerDto From(Player p) => new(p.Id, p.TeamId, p.NameAr, p.NameEn, p.ShirtNumber, p.Position, p.UpdatedAt, p.Version);
}

internal static class RosterChecks
{
    public static Result<T> Taken<T>(int shirt) => Result<T>.Conflict($"Shirt number {shirt} is already in this roster.");
    public static Result<T> Full<T>() => Result<T>.Conflict($"A roster holds at most {Player.MaxPerTeam} players.");
}

/// <summary>A team's players in shirt-number order.</summary>
public sealed record ListPlayersQuery(int TeamId) : IQuery<Result<IReadOnlyList<PlayerDto>>>;

public sealed class ListPlayersHandler(IReadRepository<Team> teams, IReadRepository<Player> players)
    : IQueryHandler<ListPlayersQuery, Result<IReadOnlyList<PlayerDto>>>
{
    public async ValueTask<Result<IReadOnlyList<PlayerDto>>> Handle(ListPlayersQuery query, CancellationToken ct)
    {
        if (await teams.FirstOrDefaultAsync(new TeamByIdSpec(query.TeamId), ct) is null)
            return Result<IReadOnlyList<PlayerDto>>.NotFound(Checks.NotFound("Team", query.TeamId));
        var list = await players.ListAsync(new PlayersOfTeamSpec(query.TeamId), ct);
        return Result<IReadOnlyList<PlayerDto>>.Success([.. list.Select(PlayerDto.From)]);
    }
}

/// <summary>Add a player to a team's roster.</summary>
public sealed record AddPlayerCommand(int TeamId, string NameAr, string? NameEn, int? ShirtNumber, string? Position) : ICommand<Result<PlayerDto>>;

public sealed class AddPlayerHandler(IReadRepository<Team> teams, IRepository<Player> players, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<AddPlayerCommand, Result<PlayerDto>>
{
    public async ValueTask<Result<PlayerDto>> Handle(AddPlayerCommand command, CancellationToken ct)
    {
        if (access.UserId is not { Length: > 0 } me) return Result<PlayerDto>.Unauthorized("Sign in first.");
        if (await teams.FirstOrDefaultAsync(new TeamByIdSpec(command.TeamId), ct) is null)
            return Result<PlayerDto>.NotFound(Checks.NotFound("Team", command.TeamId));
        var roster = await players.ListAsync(new PlayersOfTeamSpec(command.TeamId), ct);
        if (roster.Count >= Player.MaxPerTeam) return RosterChecks.Full<PlayerDto>();
        if (command.ShirtNumber is int n && roster.Any(p => p.ShirtNumber == n)) return RosterChecks.Taken<PlayerDto>(n);
        var player = Player.Create(me, command.TeamId, command.NameAr, command.NameEn, command.ShirtNumber, command.Position, clock.GetUtcNow());
        return PlayerDto.From(await players.AddAsync(player, ct));
    }
}

/// <summary>Change a player. <paramref name="Version"/> is the version the caller read.</summary>
public sealed record EditPlayerCommand(int TeamId, int Id, int Version, string NameAr, string? NameEn, int? ShirtNumber, string? Position) : ICommand<Result<PlayerDto>>;

public sealed class EditPlayerHandler(IRepository<Player> players, TimeProvider clock) : ICommandHandler<EditPlayerCommand, Result<PlayerDto>>
{
    public async ValueTask<Result<PlayerDto>> Handle(EditPlayerCommand command, CancellationToken ct)
    {
        var player = await players.FirstOrDefaultAsync(new PlayerByIdSpec(command.Id), ct);
        if (player is null || player.TeamId != command.TeamId) return Result<PlayerDto>.NotFound(Checks.NotFound("Player", command.Id));
        if (player.Version != command.Version) return Result<PlayerDto>.Conflict(Checks.Stale("Player", command.Id, player.Version, command.Version));
        if (command.ShirtNumber is int n)
        {
            var roster = await players.ListAsync(new PlayersOfTeamSpec(command.TeamId), ct);
            if (roster.Any(p => p.Id != player.Id && p.ShirtNumber == n)) return RosterChecks.Taken<PlayerDto>(n);
        }
        player.Edit(command.NameAr, command.NameEn, command.ShirtNumber, command.Position, clock.GetUtcNow());
        await players.UpdateAsync(player, ct);
        return PlayerDto.From(player);
    }
}

/// <summary>Remove a player from a roster. Goals already recorded keep the name as text.</summary>
public sealed record DeletePlayerCommand(int TeamId, int Id, int Version) : ICommand<Result>;

public sealed class DeletePlayerHandler(IRepository<Player> players) : ICommandHandler<DeletePlayerCommand, Result>
{
    public async ValueTask<Result> Handle(DeletePlayerCommand command, CancellationToken ct)
    {
        var player = await players.FirstOrDefaultAsync(new PlayerByIdSpec(command.Id), ct);
        if (player is null || player.TeamId != command.TeamId) return Result.NotFound(Checks.NotFound("Player", command.Id));
        if (player.Version != command.Version) return Result.Conflict(Checks.Stale("Player", command.Id, player.Version, command.Version));
        await players.DeleteAsync(player, ct);
        return Result.NoContent();
    }
}

/// <summary>Add the players of a pasted list (see <see cref="RosterImport"/>); all of them or none.</summary>
public sealed record ImportPlayersCommand(int TeamId, string Text) : ICommand<Result<IReadOnlyList<PlayerDto>>>;

public sealed class ImportPlayersHandler(IReadRepository<Team> teams, IRepository<Player> players, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<ImportPlayersCommand, Result<IReadOnlyList<PlayerDto>>>
{
    public async ValueTask<Result<IReadOnlyList<PlayerDto>>> Handle(ImportPlayersCommand command, CancellationToken ct)
    {
        if (access.UserId is not { Length: > 0 } me) return Result<IReadOnlyList<PlayerDto>>.Unauthorized("Sign in first.");
        if (await teams.FirstOrDefaultAsync(new TeamByIdSpec(command.TeamId), ct) is null)
            return Result<IReadOnlyList<PlayerDto>>.NotFound(Checks.NotFound("Team", command.TeamId));

        var (lines, errors) = RosterImport.Parse(command.Text);
        if (errors.Count > 0) return Result<IReadOnlyList<PlayerDto>>.Invalid([.. errors.Select(e => new ValidationError(nameof(command.Text), e))]);
        if (lines.Count == 0) return Result<IReadOnlyList<PlayerDto>>.Invalid(new ValidationError(nameof(command.Text), "The list has no players."));

        var roster = await players.ListAsync(new PlayersOfTeamSpec(command.TeamId), ct);
        if (roster.Count + lines.Count > Player.MaxPerTeam) return RosterChecks.Full<IReadOnlyList<PlayerDto>>();
        var taken = roster.Where(p => p.ShirtNumber is not null).Select(p => p.ShirtNumber!.Value).ToHashSet();
        foreach (var line in lines.Where(l => l.ShirtNumber is not null))
            if (!taken.Add(line.ShirtNumber!.Value))
                return Result<IReadOnlyList<PlayerDto>>.Conflict($"Line {line.Line}: shirt number {line.ShirtNumber} is already in this roster or earlier in the list.");

        var now = clock.GetUtcNow();
        var added = await players.AddRangeAsync([.. lines.Select(l => Player.Create(me, command.TeamId, l.NameAr, l.NameEn, l.ShirtNumber, l.Position, now))], ct);
        return Result<IReadOnlyList<PlayerDto>>.Success([.. added.Select(PlayerDto.From).OrderBy(p => p.ShirtNumber is null).ThenBy(p => p.ShirtNumber).ThenBy(p => p.NameAr)]);
    }
}

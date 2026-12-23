using Ardalis.Specification;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Squads;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.UseCases;

/// <summary>A team's squad in one tournament: the rules, the handlers, and what is shown.</summary>
public class SquadTests
{
    private readonly IRepository<Competition> _tournaments = Substitute.For<IRepository<Competition>>();
    private readonly IReadRepository<Competition> _reader = Substitute.For<IReadRepository<Competition>>();
    private readonly IReadRepository<Player> _players = Substitute.For<IReadRepository<Player>>();
    private readonly TestClock _clock = new();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Player Roster(int id, int teamId, string name, int? shirt = null)
    {
        var p = Player.Create("user-1", teamId, name, null, shirt, null, DateTimeOffset.UnixEpoch);
        typeof(Player).GetProperty(nameof(Player.Id))!.SetValue(p, id);
        return p;
    }

    private Competition Setup()
    {
        var tournament = Competition.Create("user-1", "الدوري", null, "football", null, null, _clock.Now);
        tournament.AddTeam(1, _clock.Now);
        tournament.AddTeam(2, _clock.Now);
        _tournaments.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);
        _reader.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);
        _players.ListAsync(Arg.Any<ISpecification<Player>>(), Arg.Any<CancellationToken>()).Returns([Roster(5, 1, "محمد", 1), Roster(6, 1, "أحمد", 9), Roster(7, 1, "علي")]);
        return tournament;
    }

    private SetSquadHandler Set => new(_tournaments, _players, _clock);

    [Fact]
    public async Task A_squad_is_saved_with_the_tournament_shirt_number_or_the_roster_one()
    {
        var tournament = Setup();

        var result = await Set.Handle(new SetSquadCommand(1, 1, [new(5, null), new(6, 10), new(7, null)]), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Members.Select(m => (m.PlayerId, m.ShirtNumber)).ShouldBe([(5, (int?)1), (6, 10), (7, null)]); // no number last
        tournament.Teams.Single(t => t.TeamId == 1).Squad.Count.ShouldBe(3);
        await _tournaments.Received(1).UpdateAsync(tournament, Ct);
    }

    [Fact]
    public async Task Saving_again_replaces_the_squad_and_an_empty_list_clears_it()
    {
        var tournament = Setup();
        await Set.Handle(new SetSquadCommand(1, 1, [new(5, null), new(6, null)]), Ct);

        await Set.Handle(new SetSquadCommand(1, 1, [new(7, 3)]), Ct);
        tournament.Teams.Single(t => t.TeamId == 1).Squad.Select(m => m.PlayerId).ShouldBe([7]);

        (await Set.Handle(new SetSquadCommand(1, 1, []), Ct)).IsSuccess.ShouldBeTrue();
        tournament.Teams.Single(t => t.TeamId == 1).Squad.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_player_of_another_team_a_repeat_or_a_clashing_number_are_refused_and_nothing_is_saved()
    {
        var tournament = Setup();

        (await Set.Handle(new SetSquadCommand(1, 1, [new(99, null)]), Ct)).Status.ShouldBe(ResultStatus.Invalid); // not on this roster
        Should.Throw<DomainException>(() => tournament.SetSquad(1, [new(5, null), new(5, null)], _clock.Now));
        Should.Throw<DomainException>(() => tournament.SetSquad(1, [new(5, 7), new(6, 7)], _clock.Now));
        Should.Throw<DomainException>(() => tournament.SetSquad(1, [new(5, 100)], _clock.Now));
        Should.Throw<DomainException>(() => tournament.SetSquad(1, [.. Enumerable.Range(1, Participant.MaxSquad + 1).Select(i => new SquadEntry(i, null))], _clock.Now));
        tournament.Teams.Single(t => t.TeamId == 1).Squad.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_unknown_tournament_or_a_team_that_does_not_take_part_is_not_found()
    {
        Setup();

        (await Set.Handle(new SetSquadCommand(1, 3, []), Ct)).Status.ShouldBe(ResultStatus.NotFound);
        _tournaments.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns((Competition?)null);
        (await Set.Handle(new SetSquadCommand(9, 1, []), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task The_squad_shows_only_players_still_on_the_roster()
    {
        var tournament = Setup();
        await Set.Handle(new SetSquadCommand(1, 1, [new(5, null), new(6, null)]), Ct);
        _players.ListAsync(Arg.Any<ISpecification<Player>>(), Arg.Any<CancellationToken>()).Returns([Roster(5, 1, "محمد", 1)]); // 6 was deleted

        var result = await new GetSquadHandler(_reader, _players).Handle(new GetSquadQuery(1, 1), Ct);

        result.Value.Members.Select(m => m.PlayerId).ShouldBe([5]);
        tournament.ShouldNotBeNull();
    }
}

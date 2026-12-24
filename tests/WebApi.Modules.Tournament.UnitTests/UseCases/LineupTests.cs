using Ardalis.Specification;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Tournament.Core;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Lineups;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.UseCases;

/// <summary>A team's line-up in a match: who may be picked, the substitution rules, and the minutes worked out from them.</summary>
public class LineupTests
{
    private readonly IReadRepository<Competition> _tournaments = Substitute.For<IReadRepository<Competition>>();
    private readonly IRepository<Stage> _stages = Substitute.For<IRepository<Stage>>();
    private readonly IReadRepository<Stage> _stageReader = Substitute.For<IReadRepository<Stage>>();
    private readonly IReadRepository<Player> _players = Substitute.For<IReadRepository<Player>>();
    private readonly IIntegrationEvents _events = Substitute.For<IIntegrationEvents>();
    private readonly TestClock _clock = new();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Player Roster(int id, int teamId)
    {
        var player = Player.Create("user-1", teamId, $"لاعب {id}", null, id, "midfielder", DateTimeOffset.UnixEpoch);
        typeof(Player).GetProperty(nameof(Player.Id))!.SetValue(player, id);
        return player;
    }

    /// <summary>Team 1 hosts team 2; team 1's roster is players 1 to 18 (shirt = id).</summary>
    private (Competition Tournament, Match Match, int Team) Setup()
    {
        var tournament = Competition.Create("user-1", "الدوري", null, "football", null, null, _clock.Now);
        for (var i = 1; i <= 4; i++) tournament.AddTeam(i, _clock.Now);
        var stages = FixtureGenerator.Generate([1, 2, 3, 4], new FixtureOptions(FixtureFormats.League)).Select(p => Stage.From(1, p)).ToList();
        var id = 100;
        foreach (var m in stages.SelectMany(st => st.Matches)) typeof(Match).GetProperty(nameof(Match.Id))!.SetValue(m, id++);
        var match = stages[0].Matches.First();
        var team = match.HomeTeamId!.Value;
        _tournaments.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);
        _stages.ListAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns(stages);
        _stageReader.ListAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns(stages);
        _players.ListAsync(Arg.Any<ISpecification<Player>>(), Arg.Any<CancellationToken>()).Returns(_ => Enumerable.Range(1, 18).Select(i => Roster(i, team)).ToList());
        return (tournament, match, team);
    }

    private SetTeamLineupHandler Save => new(_tournaments, _stages, _players, _events);

    private static List<LineupLineDto> Starters(int captain = 1) => [.. Enumerable.Range(1, 11).Select(i => new LineupLineDto(i, i == captain))];
    private static List<LineupLineDto> Bench() => [.. Enumerable.Range(12, 7).Select(i => new LineupLineDto(i))];

    private Task<Result<MatchLineupDto>> Send(Match match, int team, List<LineupLineDto> starters, List<LineupLineDto> bench, params SubstitutionLineDto[] subs) =>
        Save.Handle(new SetTeamLineupCommand(1, match.Id, team, match.Version, starters, bench, subs), Ct).AsTask();

    [Fact]
    public async Task A_lineup_is_saved_with_the_shirt_numbers_the_captain_and_the_order_and_the_version_moves()
    {
        var (_, match, team) = Setup();
        var before = match.Version;

        var result = await Send(match, team, Starters(captain: 4), Bench());

        result.IsSuccess.ShouldBeTrue();
        var home = result.Value.Home!;
        home.Starters.Select(p => p.PlayerId).ShouldBe(Enumerable.Range(1, 11));
        home.Starters.Select(p => p.ShirtNumber).ShouldBe(Enumerable.Range(1, 11).Select(i => (int?)i));
        home.Starters.Single(p => p.Captain).PlayerId.ShouldBe(4);
        home.Bench.Count.ShouldBe(7);
        result.Value.Away!.Starters.ShouldBeEmpty(); // the other team has no line-up yet
        result.Value.Version.ShouldBe(before + 1);
        await _stages.Received(1).UpdateAsync(Arg.Any<Stage>(), Ct);
        _events.Received(1).Publish(TournamentEvents.LineupChanged, Arg.Is<LineupChangedEvent>(e => e.TeamId == team && e.Starters == 11 && e.Substitutions == 0), TournamentEvents.TournamentSubject(1));
    }

    [Fact]
    public async Task Saving_again_replaces_the_teams_lineup_and_an_empty_one_clears_it_without_touching_the_other_team()
    {
        var (_, match, team) = Setup();
        await Send(match, team, Starters(), Bench());
        await Send(match, match.AwayTeamId!.Value, [], []); // clearing a team that has none is fine

        var cleared = await Send(match, team, [], []);

        cleared.IsSuccess.ShouldBeTrue();
        cleared.Value.Home!.Starters.ShouldBeEmpty();
        match.Lineup.ShouldBeEmpty();
        _events.Received(3).Publish(TournamentEvents.LineupChanged, Arg.Any<LineupChangedEvent>(), Arg.Any<string>()); // clearing is announced too
    }

    [Fact]
    public async Task A_lineup_that_breaks_a_rule_is_refused_and_nothing_changes()
    {
        var (_, match, team) = Setup();
        (string What, Task<Result<MatchLineupDto>> Result)[] attempts =
        [
            ("ten starters", Send(match, team, Starters()[..10], Bench())),
            ("a player twice", Send(match, team, [.. Starters()[..10], new LineupLineDto(1)], Bench())),
            ("two captains", Send(match, team, [.. Starters().Select(l => l with { Captain = l.PlayerId <= 2 })], Bench())),
            ("a captain on the bench", Send(match, team, Starters(captain: 0), [new LineupLineDto(12, true), .. Bench()[1..]])),
            ("a player of another roster", Send(match, team, [.. Starters()[..10], new LineupLineDto(99)], Bench())),
            ("a bench of thirteen", Send(match, team, Starters(), [.. Bench(), .. Enumerable.Range(30, 6).Select(i => new LineupLineDto(i))])),
            ("a team not in the match", Send(match, 99, Starters(), Bench())),
        ];
        foreach (var (what, result) in attempts)
            (await result).Status.ShouldBe(ResultStatus.Invalid, what);
        match.Lineup.ShouldBeEmpty();
        _events.DidNotReceiveWithAnyArgs().Publish(default!, default!, default!); // a refused line-up is not announced
    }

    [Fact]
    public async Task A_player_with_a_goal_a_card_or_an_assist_in_the_match_cannot_be_left_out_of_the_lineup()
    {
        var (_, match, team) = Setup();
        (await Send(match, team, Starters(), Bench())).IsSuccess.ShouldBeTrue();
        match.SetEvents([new("goal", team, 20, "لاعب 3", "لاعب 5", 3, 5), new("yellow", team, 30, "لاعب 15", null, 15)]);

        var withoutScorer = await Send(match, team, [.. Starters().Where(l => l.PlayerId != 3), new LineupLineDto(12)], [.. Bench().Where(l => l.PlayerId != 12)]);
        var withoutAssister = await Send(match, team, [.. Starters().Where(l => l.PlayerId != 5), new LineupLineDto(12)], [.. Bench().Where(l => l.PlayerId != 12)]);
        var withoutBenchCard = await Send(match, team, Starters(), [.. Bench().Where(l => l.PlayerId != 15)]);

        withoutScorer.IsInvalid().ShouldBeTrue();
        withoutScorer.ValidationErrors.Single().ErrorMessage.ShouldContain("لاعب 3");
        withoutAssister.IsInvalid().ShouldBeTrue();
        withoutBenchCard.IsInvalid().ShouldBeTrue();
        match.Lineup.Count(e => e.TeamId == team).ShouldBe(18); // nothing changed
        (await Send(match, team, Starters(), Bench())).IsSuccess.ShouldBeTrue(); // keeping them is fine
        (await Send(match, team, [], [])).IsSuccess.ShouldBeTrue(); // clearing is fine: events are only checked against a line-up that exists
    }

    [Fact]
    public async Task A_stale_version_is_a_conflict()
    {
        var (_, match, team) = Setup();

        var result = await Save.Handle(new SetTeamLineupCommand(1, match.Id, team, match.Version + 5, Starters(), Bench(), []), Ct);

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task With_a_squad_only_its_players_are_picked_and_its_shirt_numbers_win()
    {
        var (tournament, match, team) = Setup();
        tournament.SetSquad(team, [.. Enumerable.Range(1, 16).Select(i => new SquadEntry(i, i == 1 ? 33 : null))], _clock.Now);

        var outside = await Send(match, team, [.. Starters()[..10], new LineupLineDto(17)], Bench()); // 17 is on the roster, not in the squad
        var inside = await Send(match, team, Starters(), [.. Bench()[..4]]);

        outside.Status.ShouldBe(ResultStatus.Invalid);
        inside.IsSuccess.ShouldBeTrue();
        inside.Value.Home!.Starters.First().ShirtNumber.ShouldBe(33);
    }

    [Fact]
    public async Task Substitutions_follow_the_rules_of_who_is_on_the_field()
    {
        var (_, match, team) = Setup();
        SubstitutionLineDto[][] bad =
        [
            [new(60, 12, 13)], // off must be on the field: 12 is on the bench
            [new(60, 1, 2)], // on must be on the bench: 2 is a starter
            [new(60, 1, 12), new(70, 2, 12)], // nobody comes on twice
            [new(60, 1, 12), new(70, 1, 13)], // a player who went off cannot go off again
            [new(60, 1, 12), new(70, 12, 1)], // and cannot come back
            [new(0, 1, 12)], // a minute is 1 to 150
            [new(151, 1, 12)],
            [new(10, 1, 12), new(20, 2, 13), new(30, 3, 14), new(40, 4, 15), new(50, 5, 16), new(60, 6, 17)], // five a team in football
        ];
        foreach (var subs in bad)
            (await Send(match, team, Starters(), Bench(), subs)).Status.ShouldBe(ResultStatus.Invalid);

        var fine = await Send(match, team, Starters(), Bench(), new(60, 1, 12), new(75, 12, 13)); // one who came on may go off again
        fine.IsSuccess.ShouldBeTrue();
        fine.Value.Home!.Substitutions.Select(s => (s.Minute, s.PlayerOffId, s.PlayerOnId)).ShouldBe([(60, 1, 12), (75, 12, 13)]);
    }

    [Fact]
    public async Task Minutes_show_only_when_the_match_has_a_result_and_come_from_the_lineup_the_substitutions_and_the_red_cards()
    {
        var (_, match, team) = Setup();
        await Send(match, team, Starters(), Bench(), new SubstitutionLineDto(60, 1, 12), new SubstitutionLineDto(80, 2, 13));
        (await Save.Handle(new SetTeamLineupCommand(1, match.Id, team, match.Version, Starters(), Bench(), [new(60, 1, 12), new(80, 2, 13)]), Ct)).IsSuccess.ShouldBeTrue();
        var get = new GetMatchLineupHandler(_tournaments, _stageReader, _players);

        (await get.Handle(new GetMatchLineupQuery(1, match.Id), Ct)).Value.Home!.Minutes.ShouldBeEmpty(); // not played yet

        match.RecordResult(1, 0, null, null, DateTimeOffset.UnixEpoch);
        match.SetEvents([new MatchEvent(MatchEventKinds.Red, team, 70, "لاعب 3", null, 3)]);
        var minutes = (await get.Handle(new GetMatchLineupQuery(1, match.Id), Ct)).Value.Home!.Minutes.ToDictionary(m => m.PlayerId);

        minutes[1].Minutes.ShouldBe(60); // off at 60
        minutes[12].Minutes.ShouldBe(30); // on at 60, to the end
        minutes[2].Minutes.ShouldBe(80);
        minutes[13].Minutes.ShouldBe(10);
        minutes[3].Minutes.ShouldBe(70); // sent off at 70
        minutes[4].Minutes.ShouldBe(90);
        minutes.ContainsKey(14).ShouldBeFalse(); // an unused substitute did not play
    }

    [Fact]
    public void The_end_of_the_match_is_the_regular_length_plus_extra_time_pushed_out_by_added_time()
    {
        var (_, match, _) = Setup();
        var football = SportProfile.Football;

        MinutesPlayed.EndOf(football, match, []).ShouldBe(90);
        MinutesPlayed.EndOf(football, match, [94]).ShouldBe(94); // added time
        MinutesPlayed.EndOf(SportProfile.Handball, match, []).ShouldBe(60);
        MinutesPlayed.EndOf(SportProfile.Tennis, match, [10]).ShouldBeNull(); // no minutes for a sport without a clock
        match.RecordResult(1, 1, null, null, DateTimeOffset.UnixEpoch, extraTime: true);
        MinutesPlayed.EndOf(football, match, []).ShouldBe(120);
    }
}

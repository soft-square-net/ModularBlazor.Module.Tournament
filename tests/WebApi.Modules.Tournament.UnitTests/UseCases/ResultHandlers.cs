using Ardalis.Specification;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Results;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.UseCases;

/// <summary>Recording and clearing results, and the tables, over substituted repositories.</summary>
public class ResultHandlers
{
    private readonly IReadRepository<Competition> _tournaments = Substitute.For<IReadRepository<Competition>>();
    private readonly IRepository<Stage> _stages = Substitute.For<IRepository<Stage>>();
    private readonly IReadRepository<Stage> _stageReader = Substitute.For<IReadRepository<Stage>>();
    private readonly IReadRepository<Team> _teams = Substitute.For<IReadRepository<Team>>();
    private readonly IIntegrationEvents _events = Substitute.For<IIntegrationEvents>();
    private readonly TestClock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private List<Stage> Setup(int teams, FixtureOptions options, string sport = "football")
    {
        var tournament = Competition.Create("user-1", "الدوري", null, sport, null, null, _clock.Now);
        for (var i = 1; i <= teams; i++) tournament.AddTeam(i, _clock.Now);
        var stages = FixtureGenerator.Generate(Enumerable.Range(1, teams).ToList(), options).Select(p => Stage.From(1, p)).ToList();
        var id = 100; // the database gives matches their ids
        foreach (var match in stages.SelectMany(st => st.Matches))
            typeof(Match).GetProperty(nameof(Match.Id))!.SetValue(match, id++);
        _tournaments.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);
        _stages.ListAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns(stages);
        _stageReader.ListAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns(stages);
        _teams.ListAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>()).Returns([]);
        return stages;
    }

    private RecordResultHandler Record => new(_tournaments, _stages, _teams, _events, _clock);

    [Fact]
    public async Task A_result_is_recorded_saved_and_announced()
    {
        var stages = Setup(4, new FixtureOptions(FixtureFormats.League));
        var match = stages[0].Matches.First();

        var result = await Record.Handle(new RecordResultCommand(1, match.Id, match.Version, 2, 1, null, null), Ct);

        result.IsSuccess.ShouldBeTrue();
        (match.HomeScore, match.AwayScore).ShouldBe((2, 1));
        await _stages.Received(1).UpdateAsync(stages[0], Ct);
        _events.Received(1).Publish(TournamentEvents.ResultRecorded, Arg.Any<MatchResultEvent>(), TournamentEvents.TournamentSubject(1));
    }

    [Fact]
    public async Task A_stale_match_version_conflicts()
    {
        var stages = Setup(4, new FixtureOptions(FixtureFormats.League));

        var result = await Record.Handle(new RecordResultCommand(1, stages[0].Matches.First().Id, 7, 1, 0, null, null), Ct);

        result.Status.ShouldBe(ResultStatus.Conflict);
        await _stages.DidNotReceiveWithAnyArgs().UpdateAsync(default!, Ct);
    }

    [Fact]
    public async Task A_missing_match_is_not_found()
    {
        Setup(4, new FixtureOptions(FixtureFormats.League));

        (await Record.Handle(new RecordResultCommand(1, 9999, 0, 1, 0, null, null), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task A_rule_break_is_invalid_and_nothing_is_saved()
    {
        var stages = Setup(4, new FixtureOptions(FixtureFormats.Knockout));
        var match = stages[0].Matches.First();

        var result = await Record.Handle(new RecordResultCommand(1, match.Id, 0, 1, 1, null, null), Ct); // level, no shoot-out

        result.Status.ShouldBe(ResultStatus.Invalid);
        match.HasResult.ShouldBeFalse();
        await _stages.DidNotReceiveWithAnyArgs().UpdateAsync(default!, Ct);
    }

    [Fact]
    public async Task A_knockout_result_moves_the_winner_on()
    {
        var stages = Setup(4, new FixtureOptions(FixtureFormats.Knockout));
        var first = stages[0].Matches.Single(m => m.Number == 1);

        await Record.Handle(new RecordResultCommand(1, first.Id, 0, 3, 0, null, null), Ct);

        stages[0].Matches.Single(m => m.Number == 3).HomeTeamId.ShouldBe(first.HomeTeamId);
    }

    [Fact]
    public async Task A_correction_that_would_change_a_played_next_match_is_refused()
    {
        var stages = Setup(4, new FixtureOptions(FixtureFormats.Knockout));
        var stage = stages[0];
        var one = stage.Matches.Single(m => m.Number == 1);
        var two = stage.Matches.Single(m => m.Number == 2);
        (await Record.Handle(new RecordResultCommand(1, one.Id, 0, 3, 0, null, null), Ct)).IsSuccess.ShouldBeTrue();
        (await Record.Handle(new RecordResultCommand(1, two.Id, 0, 1, 0, null, null), Ct)).IsSuccess.ShouldBeTrue();
        var final = stage.Matches.Single(m => m.Number == 3);
        (await Record.Handle(new RecordResultCommand(1, final.Id, final.Version, 2, 0, null, null), Ct)).IsSuccess.ShouldBeTrue();

        var result = await Record.Handle(new RecordResultCommand(1, one.Id, one.Version, 0, 3, null, null), Ct); // the other side now wins

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task Clearing_a_result_that_does_not_exist_conflicts_and_clearing_one_empties_the_next_round()
    {
        var stages = Setup(4, new FixtureOptions(FixtureFormats.Knockout));
        var one = stages[0].Matches.Single(m => m.Number == 1);
        var clear = new ClearResultHandler(_tournaments, _stages, _teams, _events);

        (await clear.Handle(new ClearResultCommand(1, one.Id, 0), Ct)).Status.ShouldBe(ResultStatus.Conflict);

        await Record.Handle(new RecordResultCommand(1, one.Id, 0, 3, 0, null, null), Ct);
        var cleared = await clear.Handle(new ClearResultCommand(1, one.Id, one.Version), Ct);

        cleared.IsSuccess.ShouldBeTrue();
        stages[0].Matches.Single(m => m.Number == 3).HomeTeamId.ShouldBeNull();
        _events.Received(1).Publish(TournamentEvents.ResultCleared, Arg.Any<MatchResultEvent>(), Arg.Any<string>());
    }

    [Fact]
    public async Task Results_cannot_be_changed_for_fixtures_that_do_not_exist()
    {
        Setup(4, new FixtureOptions(FixtureFormats.League));
        _stages.ListAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns([]);

        (await Record.Handle(new RecordResultCommand(1, 1, 0, 1, 0, null, null), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task Standings_have_a_table_per_group_in_seed_order_with_unplayed_teams_included()
    {
        var stages = Setup(8, new FixtureOptions(FixtureFormats.GroupsKnockout, GroupCount: 2, Advancing: 2));
        var played = stages[0].Matches.First(m => m.Group == "A");
        played.RecordResult(2, 0, null, null, _clock.Now);

        var result = await new GetStandingsHandler(_tournaments, _stageReader, _teams).Handle(new GetStandingsQuery(1), Ct);

        result.Value.Tables.Select(t => t.Group).ShouldBe(["A", "B"]);
        result.Value.Tables[0].Rows.Count.ShouldBe(4);
        result.Value.Tables[0].Rows[0].Points.ShouldBe(3);
        result.Value.Tables[0].Rows[0].TeamId.ShouldBe(played.HomeTeamId!.Value);
        result.Value.Tables[1].Rows.ShouldAllBe(r => r.Played == 0);
    }

    [Fact]
    public async Task Fixtures_with_results_cannot_be_replaced()
    {
        var stages = Setup(4, new FixtureOptions(FixtureFormats.League));
        stages[0].Matches.First().RecordResult(1, 0, null, null, _clock.Now);
        var repo = Substitute.For<IRepository<Competition>>();
        var tournament = Competition.Create("user-1", "الدوري", null, null, null, null, _clock.Now);
        tournament.AddTeam(1, _clock.Now);
        tournament.AddTeam(2, _clock.Now);
        repo.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);

        var result = await new SaveFixturesHandler(repo, _stages, _teams, _clock)
            .Handle(new SaveFixturesCommand(1, tournament.Version, new FixtureRequest(FixtureFormats.League)), Ct);

        result.Status.ShouldBe(ResultStatus.Conflict);
        await _stages.DidNotReceiveWithAnyArgs().DeleteRangeAsync(default(IEnumerable<Stage>)!, Ct);
    }

    private SetMatchReportHandler Report => new(_tournaments, _stages, _teams, _events);

    [Fact]
    public async Task A_finished_match_can_be_given_a_report_and_it_is_announced()
    {
        var stages = Setup(2, new FixtureOptions(FixtureFormats.League));
        var match = stages[0].Matches.First();
        match.RecordResult(1, 0, null, null, _clock.Now);

        var result = await Report.Handle(new SetMatchReportCommand(1, match.Id, match.Version, " abc-123_X "), Ct);

        result.IsSuccess.ShouldBeTrue();
        match.ReportPublicId.ShouldBe("abc-123_X");
        result.Value.Stages[0].Matches.Single(m => m.Id == match.Id).ReportPublicId.ShouldBe("abc-123_X");
        _events.Received(1).Publish(TournamentEvents.ReportChanged, Arg.Any<MatchReportEvent>(), Arg.Any<string>());
    }

    [Fact]
    public async Task A_match_without_a_result_cannot_have_a_report_but_can_be_unlinked()
    {
        var stages = Setup(2, new FixtureOptions(FixtureFormats.League));
        var match = stages[0].Matches.First();

        (await Report.Handle(new SetMatchReportCommand(1, match.Id, match.Version, "abc"), Ct)).Status.ShouldBe(ResultStatus.Conflict);
        (await Report.Handle(new SetMatchReportCommand(1, match.Id, match.Version, null), Ct)).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("<script>")]
    [InlineData("a/b")]
    public async Task A_report_id_is_checked(string id)
    {
        var stages = Setup(2, new FixtureOptions(FixtureFormats.League));
        var match = stages[0].Matches.First();
        match.RecordResult(1, 0, null, null, _clock.Now);

        (await Report.Handle(new SetMatchReportCommand(1, match.Id, match.Version, id), Ct)).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task A_stale_version_is_a_conflict_and_clearing_the_result_drops_the_report()
    {
        var stages = Setup(2, new FixtureOptions(FixtureFormats.League));
        var match = stages[0].Matches.First();
        match.RecordResult(1, 0, null, null, _clock.Now);
        match.SetReport("abc");

        (await Report.Handle(new SetMatchReportCommand(1, match.Id, match.Version - 1, "x"), Ct)).Status.ShouldBe(ResultStatus.Conflict);
        await new ClearResultHandler(_tournaments, _stages, _teams, _events).Handle(new ClearResultCommand(1, match.Id, match.Version), Ct);

        match.ReportPublicId.ShouldBeNull();
    }

    private SetMatchKickoffHandler Kickoff => new(_tournaments, _stages, _teams);

    [Fact]
    public async Task A_match_is_scheduled_in_utc_and_unscheduled_with_null()
    {
        var stages = Setup(4, new FixtureOptions(FixtureFormats.League));
        var match = stages[0].Matches.First();
        var at = new DateTimeOffset(2027, 3, 5, 18, 30, 0, TimeSpan.FromHours(2));

        var result = await Kickoff.Handle(new SetMatchKickoffCommand(1, match.Id, match.Version, at), Ct);

        result.IsSuccess.ShouldBeTrue();
        match.KickoffAt.ShouldBe(at);
        match.KickoffAt!.Value.Offset.ShouldBe(TimeSpan.Zero);
        result.Value.Stages[0].Matches.Single(m => m.Id == match.Id).KickoffAt.ShouldBe(at);
        await _stages.Received(1).UpdateAsync(stages[0], Ct);

        (await Kickoff.Handle(new SetMatchKickoffCommand(1, match.Id, match.Version, null), Ct)).IsSuccess.ShouldBeTrue();
        match.KickoffAt.ShouldBeNull();
    }

    [Fact]
    public async Task The_same_kickoff_again_changes_nothing_and_a_stale_version_or_odd_date_is_refused()
    {
        var stages = Setup(4, new FixtureOptions(FixtureFormats.League));
        var match = stages[0].Matches.First();
        var at = new DateTimeOffset(2027, 3, 5, 18, 30, 0, TimeSpan.Zero);
        await Kickoff.Handle(new SetMatchKickoffCommand(1, match.Id, match.Version, at), Ct);
        var version = match.Version;

        (await Kickoff.Handle(new SetMatchKickoffCommand(1, match.Id, version, at), Ct)).IsSuccess.ShouldBeTrue();
        match.Version.ShouldBe(version);
        (await Kickoff.Handle(new SetMatchKickoffCommand(1, match.Id, version - 1, null), Ct)).Status.ShouldBe(ResultStatus.Conflict);
        (await Kickoff.Handle(new SetMatchKickoffCommand(1, match.Id, version, new DateTimeOffset(1800, 1, 1, 0, 0, 0, TimeSpan.Zero)), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await Kickoff.Handle(new SetMatchKickoffCommand(1, 99999, 0, at), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task A_bye_is_not_scheduled()
    {
        var stages = Setup(3, new FixtureOptions(FixtureFormats.Knockout));
        var bye = stages[0].Matches.First(m => m.IsBye);

        (await Kickoff.Handle(new SetMatchKickoffCommand(1, bye.Id, bye.Version, DateTimeOffset.UtcNow), Ct)).Status.ShouldBe(ResultStatus.Conflict);
    }
}

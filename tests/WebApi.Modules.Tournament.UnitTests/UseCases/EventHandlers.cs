using Ardalis.Specification;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Public;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Results;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.UseCases;

/// <summary>Goals and cards of a match, the scorers table, and their public form.</summary>
public class EventHandlers
{
    private readonly IReadRepository<Competition> _tournaments = Substitute.For<IReadRepository<Competition>>();
    private readonly IRepository<Stage> _stages = Substitute.For<IRepository<Stage>>();
    private readonly IReadRepository<Stage> _stageReader = Substitute.For<IReadRepository<Stage>>();
    private readonly IReadRepository<Team> _teams = Substitute.For<IReadRepository<Team>>();
    private readonly IReadRepository<Player> _players = Substitute.For<IReadRepository<Player>>();
    private readonly IIntegrationEvents _events = Substitute.For<IIntegrationEvents>();
    private readonly TestClock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private (List<Stage> Stages, Match Match) Setup(bool published = false)
    {
        var tournament = Competition.Create("user-1", "الدوري", null, "football", null, null, _clock.Now);
        for (var i = 1; i <= 4; i++) tournament.AddTeam(i, _clock.Now);
        if (published) tournament.Publish(_clock.Now);
        var stages = FixtureGenerator.Generate([1, 2, 3, 4], new FixtureOptions(FixtureFormats.League)).Select(p => Stage.From(1, p)).ToList();
        var id = 100;
        foreach (var m in stages.SelectMany(st => st.Matches)) typeof(Match).GetProperty(nameof(Match.Id))!.SetValue(m, id++);
        _tournaments.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);
        _stages.ListAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns(stages);
        _stageReader.ListAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns(stages);
        _teams.ListAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>()).Returns([]);
        var match = stages[0].Matches.First();
        return (stages, match);
    }

    private SetMatchEventsHandler Handler => new(_tournaments, _stages, _teams, _players, _events);

    private static Match Finished(Match match, int home, int away)
    {
        match.RecordResult(home, away, null, null, DateTimeOffset.UnixEpoch);
        return match;
    }

    [Fact]
    public async Task Goals_and_cards_are_saved_in_minute_order_and_announced()
    {
        var (stages, match) = Setup();
        Finished(match, 2, 1);
        var version = match.Version;
        var h = match.HomeTeamId!.Value;
        var a = match.AwayTeamId!.Value;

        var result = await Handler.Handle(new SetMatchEventsCommand(1, match.Id, version,
            [new("goal", a, 70, "Omar", null), new("goal", h, 12, "Ali", "Sami"), new("penalty", h, 55, "Ali", null), new("yellow", a, 33, "Omar", null)]), Ct);

        result.IsSuccess.ShouldBeTrue();
        match.Events.Select(e => e.Minute).ShouldBe([12, 33, 55, 70]);
        match.Version.ShouldBe(version + 1);
        result.Value.Stages[0].Matches.Single(m => m.Id == match.Id).Events!.Count.ShouldBe(4);
        await _stages.Received(1).UpdateAsync(stages[0], Ct);
        _events.Received(1).Publish(TournamentEvents.MatchEventsChanged, Arg.Is<MatchEventsEvent>(e => e.Goals == 3 && e.Cards == 1), TournamentEvents.TournamentSubject(1));
    }

    [Theory]
    [InlineData("shoot", 1, 10, "Ali", null)]       // unknown kind
    [InlineData("goal", 99, 10, "Ali", null)]       // not a team of the match
    [InlineData("goal", 1, 0, "Ali", null)]         // minute out of range
    [InlineData("goal", 1, 151, "Ali", null)]
    [InlineData("goal", 1, 10, "  ", null)]         // no player
    [InlineData("penalty", 1, 10, "Ali", "Sami")]   // only an open-play goal has an assist
    [InlineData("goal", 1, 10, "Ali", "ali")]       // own assist
    public async Task Odd_events_are_refused(string kind, int teamOffset, int minute, string player, string? assist)
    {
        var (_, match) = Setup();
        Finished(match, 3, 3);
        var team = teamOffset == 99 ? 99 : match.HomeTeamId!.Value;

        var result = await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version, [new(kind, team, minute, player, assist)]), Ct);

        result.Status.ShouldBe(ResultStatus.Invalid);
        match.Events.ShouldBeEmpty();
        await _stages.DidNotReceiveWithAnyArgs().UpdateAsync(default!, Ct);
    }

    private static Player OnRoster(int id, int teamId)
    {
        var player = Player.Create("user-1", teamId, $"لاعب {id}", null, id, "midfielder", DateTimeOffset.UnixEpoch);
        typeof(Player).GetProperty(nameof(Player.Id))!.SetValue(player, id);
        return player;
    }

    [Fact]
    public async Task Once_a_team_has_a_lineup_its_goals_cards_and_assists_must_be_by_players_in_it()
    {
        var (_, match) = Setup();
        Finished(match, 2, 0);
        var h = match.HomeTeamId!.Value;
        var a = match.AwayTeamId!.Value;
        // Home announced players 1 and 2 (starter and bench); player 3 is on the roster but not in the line-up. Away announced nobody.
        match.ReplaceLineup(h, [new LineupEntry(h, 1, LineupRoles.Starter, 1, true, 0), new LineupEntry(h, 2, LineupRoles.Bench, 2, false, 1)], []);
        _players.ListAsync(Arg.Any<ISpecification<Player>>(), Arg.Any<CancellationToken>())
            .Returns(ci => new[] { OnRoster(1, h), OnRoster(2, h), OnRoster(3, h), OnRoster(9, a) }.ToList());

        // Scorer 3 is not in the line-up; so is an assist by 3; a card for 3 too.
        (await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version, [new("goal", h, 10, "x", null, 3)]), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version, [new("goal", h, 10, "x", null, 1, 3)]), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version, [new("yellow", h, 10, "x", null, 3)]), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        match.Events.ShouldBeEmpty();

        // The starter and the bench player are fine; a name typed without a link is never checked; the team without a line-up takes anyone.
        var ok = await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version,
            [new("goal", h, 10, "x", null, 1, 2), new("goal", h, 20, "Typed name", null), new("yellow", a, 30, "x", null, 9)]), Ct);
        ok.IsSuccess.ShouldBeTrue();
        match.Events.Count.ShouldBe(3);
    }

    [Fact]
    public async Task More_goals_than_the_score_are_refused_and_an_own_goal_counts_for_the_other_side()
    {
        var (_, match) = Setup();
        Finished(match, 1, 0);
        var h = match.HomeTeamId!.Value;
        var a = match.AwayTeamId!.Value;

        // The away player's own goal is the home side's goal: 1-0 is fine.
        (await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version, [new("own-goal", a, 20, "Omar", null)]), Ct)).IsSuccess.ShouldBeTrue();
        // A home goal on top of it makes 2-0.
        (await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version, [new("own-goal", a, 20, "Omar", null), new("goal", h, 30, "Ali", null)]), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        // Fewer goals than the score are fine: not every scorer is known.
        (await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version, []), Ct)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task A_match_without_a_result_takes_no_events_a_stale_version_conflicts_and_a_missing_match_is_not_found()
    {
        var (_, match) = Setup();
        var h = match.HomeTeamId!.Value;

        (await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version, [new("yellow", h, 5, "Ali", null)]), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        Finished(match, 1, 0);
        (await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version - 1, []), Ct)).Status.ShouldBe(ResultStatus.Conflict);
        (await Handler.Handle(new SetMatchEventsCommand(1, 99999, 0, []), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task A_result_cannot_drop_below_the_goals_listed_and_clearing_it_clears_the_events()
    {
        var (stages, match) = Setup();
        Finished(match, 2, 0);
        var h = match.HomeTeamId!.Value;
        await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version, [new("goal", h, 5, "Ali", null), new("goal", h, 9, "Ali", null)]), Ct);
        var record = new RecordResultHandler(_tournaments, _stages, _teams, _events, _clock);

        (await record.Handle(new RecordResultCommand(1, match.Id, match.Version, 1, 0, null, null), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await record.Handle(new RecordResultCommand(1, match.Id, match.Version, 3, 0, null, null), Ct)).IsSuccess.ShouldBeTrue();

        var clear = new ClearResultHandler(_tournaments, _stages, _teams, _events);
        (await clear.Handle(new ClearResultCommand(1, match.Id, match.Version), Ct)).IsSuccess.ShouldBeTrue();
        match.Events.ShouldBeEmpty();
        stages.ShouldNotBeEmpty();
    }

    private Player RosterPlayer(int id, int teamId, string name)
    {
        var p = Player.Create("user-1", teamId, name, null, null, null, _clock.Now);
        typeof(Player).GetProperty(nameof(Player.Id))!.SetValue(p, id);
        return p;
    }

    [Fact]
    public async Task A_roster_player_links_the_event_and_gives_the_name_and_a_player_of_the_other_team_is_refused()
    {
        var (_, match) = Setup();
        Finished(match, 2, 0);
        var (h, a) = (match.HomeTeamId!.Value, match.AwayTeamId!.Value);
        _players.ListAsync(Arg.Any<ISpecification<Player>>(), Arg.Any<CancellationToken>())
            .Returns([RosterPlayer(51, h, "محمد صلاح"), RosterPlayer(52, h, "ماركو"), RosterPlayer(61, a, "خصم")]);

        var ok = await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version,
            [new("goal", h, 10, "typed name", "typed assist", 51, 52), new("goal", h, 20, "Free", null, 99, null)]), Ct);

        ok.IsSuccess.ShouldBeTrue();
        match.Events[0].Player.ShouldBe("محمد صلاح"); // the roster name replaces what was typed
        (match.Events[0].PlayerId, match.Events[0].Assist, match.Events[0].AssistPlayerId).ShouldBe((51, "ماركو", 52));
        (match.Events[1].PlayerId, match.Events[1].Player).ShouldBe((null, "Free")); // an id that is on no roster is dropped, the name stays

        var wrongTeam = await Handler.Handle(new SetMatchEventsCommand(1, match.Id, match.Version, [new("goal", h, 30, "x", null, 61, null)]), Ct);
        wrongTeam.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void Linked_goals_count_for_the_roster_player_however_the_name_was_spelled_and_never_merge_with_a_typed_name()
    {
        var (stages, match) = Setup();
        Finished(match, 3, 0);
        var h = match.HomeTeamId!.Value;
        match.SetEvents([new("goal", h, 10, "محمد صلاح", null, 51), new("goal", h, 20, "M. Salah", null, 51), new("goal", h, 30, "محمد صلاح", null)]);

        var (scorers, _) = MatchStats.Build(stages);

        scorers.Select(r => (r.Player, r.Goals, r.PlayerId)).ShouldBe([("محمد صلاح", 2, 51), ("محمد صلاح", 1, (int?)null)]);
    }

    [Fact]
    public void Scorers_are_ranked_with_ties_penalties_assists_and_own_goals_left_out()
    {
        var (stages, first) = Setup();
        var second = stages[0].Matches.ElementAt(1);
        Finished(first, 3, 1);
        Finished(second, 1, 1);
        var (h1, a1) = (first.HomeTeamId!.Value, first.AwayTeamId!.Value);
        var (h2, a2) = (second.HomeTeamId!.Value, second.AwayTeamId!.Value);
        first.SetEvents([new("goal", h1, 10, "Ali", "Sami"), new("penalty", h1, 40, "ali ", null), new("own-goal", a1, 60, "Omar", null), new("goal", a1, 80, "Omar", null), new("red", a1, 85, "Omar", null), new("yellow", h1, 20, "Ali", null)]);
        second.SetEvents([new("goal", h2, 5, "Sami", null), new("goal", a2, 90, "Karim", "Ali"), new("yellow", a2, 91, "Karim", null), new("yellow", a2, 92, "Karim", null)]);

        var (scorers, discipline) = MatchStats.Build(stages);

        scorers.Select(r => (r.Rank, r.Player, r.Goals, r.Penalties, r.Assists)).ShouldBe(
            [(1, "Ali", 2, 1, 0), (2, "Karim", 1, 0, 0), (2, "Omar", 1, 0, 0), (2, "Sami", 1, 0, 0)]);
        discipline.Select(r => (r.Player, r.Yellow, r.Red)).ShouldBe([("Omar", 0, 1), ("Karim", 2, 0), ("Ali", 1, 0)]);
    }

    [Fact]
    public async Task The_public_page_and_the_scorers_widget_show_the_table_and_a_draft_shows_nothing()
    {
        var (stages, match) = Setup(published: true);
        Finished(match, 1, 0);
        match.SetEvents([new("goal", match.HomeTeamId!.Value, 7, "<b>Ali</b>", null)]);
        var reports = Substitute.For<IReportSource>();

        var page = await new GetPublicTournamentHandler(_tournaments, _stageReader, _teams, reports).Handle(new GetPublicTournamentQuery(1, "en"), Ct);
        page.IsSuccess.ShouldBeTrue();
        page.Value.Sections["scorers"].ShouldContain("&lt;b&gt;Ali&lt;/b&gt;");
        page.Value.Sections["scorers"].ShouldNotContain("<b>");

        var widget = new GetPublicWidgetHandler(_tournaments, _stageReader, _teams);
        var ok = await widget.Handle(new GetPublicWidgetQuery(1, "scorers", "ar", 3, ArabicDigits: true), Ct);
        ok.IsSuccess.ShouldBeTrue();
        ok.Value.Html.ShouldContain("data-section=\"scorers\"");
        (await widget.Handle(new GetPublicWidgetQuery(1, "scorers", "ar", 3, TeamId: match.AwayTeamId), Ct)).Status.ShouldBe(ResultStatus.NotFound);

        stages.SelectMany(s => s.Matches).ToList().ForEach(m => m.ClearResult());
        (await widget.Handle(new GetPublicWidgetQuery(1, "scorers", "en", 3), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }
}

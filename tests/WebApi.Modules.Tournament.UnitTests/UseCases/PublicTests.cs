using Ardalis.Specification;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Public;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Tournaments;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.UseCases;

/// <summary>The public pages: only published tournaments, finished encoded HTML, the language and digit options.</summary>
public class PublicTests
{
    private readonly IReadRepository<Competition> _tournaments = Substitute.For<IReadRepository<Competition>>();
    private readonly IReadRepository<Stage> _stages = Substitute.For<IReadRepository<Stage>>();
    private readonly IReadRepository<Team> _teams = Substitute.For<IReadRepository<Team>>();
    private readonly TestClock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Competition Setup(bool published, FixtureOptions options, int teams = 4, Action<List<Stage>>? play = null, string nameAr = "الدوري")
    {
        var tournament = Competition.Create("user-1", nameAr, "League", "football", null, null, _clock.Now);
        var list = new List<Team>();
        for (var i = 1; i <= teams; i++)
        {
            tournament.AddTeam(i, _clock.Now);
            var team = Team.Create("user-1", $"فريق {i}", $"Team {i}", null, _clock.Now);
            typeof(Team).GetProperty(nameof(Team.Id))!.SetValue(team, i);
            list.Add(team);
        }
        if (published) tournament.Publish(_clock.Now);
        var stages = FixtureGenerator.Generate(Enumerable.Range(1, teams).ToList(), options).Select(p => Stage.From(1, p)).ToList();
        play?.Invoke(stages);
        _tournaments.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);
        _stages.ListAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns(stages);
        _teams.ListAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>()).Returns(list);
        return tournament;
    }

    private readonly IReadRepository<soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate.Player> _players = Substitute.For<IReadRepository<soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate.Player>>();
    private readonly IReportSource _reports = Substitute.For<IReportSource>();

    private GetPublicTournamentHandler Page => new(_tournaments, _stages, _teams, _reports);

    [Fact]
    public async Task A_draft_looks_exactly_like_a_tournament_that_does_not_exist()
    {
        Setup(published: false, new FixtureOptions(FixtureFormats.League));

        var result = await Page.Handle(new GetPublicTournamentQuery(1, "ar"), Ct);

        result.Status.ShouldBe(ResultStatus.NotFound);
        result.Errors.ShouldNotContain(e => e.Contains("draft", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task A_language_code_is_required_and_checked()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));

        (await Page.Handle(new GetPublicTournamentQuery(1, null), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await Page.Handle(new GetPublicTournamentQuery(1, "ar\"><script>"), Ct)).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task A_league_has_teams_standings_and_fixtures_but_no_bracket()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));

        var page = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value;

        page.Sections.Keys.ShouldBe(["teams", "standings", "fixtures"], ignoreOrder: true);
        page.Name.ShouldBe("League");
        page.Sections["standings"].ShouldContain("<table class=\"tournament-table\"");
        page.Sections["standings"].ShouldContain("<bdi>Team 1</bdi>");
        page.Sections["fixtures"].ShouldContain("Round 1");
    }

    [Fact]
    public async Task The_page_lists_the_ids_of_its_teams_in_order_without_repeats()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));

        var teams = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value.Teams;

        teams.ShouldNotBeNull();
        teams.ShouldNotBeEmpty();
        teams.ShouldBe(teams.Distinct().Order().ToList());
    }

    [Fact]
    public async Task A_knockout_has_a_bracket_with_round_names_and_sources()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.Knockout));

        var sections = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value.Sections;

        sections.Keys.ShouldBe(["teams", "bracket"], ignoreOrder: true);
        sections["bracket"].ShouldContain("Semi-finals");
        sections["bracket"].ShouldContain("Final");
        sections["bracket"].ShouldContain("Winner of tie 1");
    }

    [Fact]
    public async Task A_third_place_match_is_labelled_in_both_languages()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.Knockout, ThirdPlace: true));

        var en = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value.Sections["bracket"];
        var ar = (await Page.Handle(new GetPublicTournamentQuery(1, "ar"), Ct)).Value.Sections["bracket"];

        en.ShouldContain("<span class=\"match-third\">Third place</span>");
        en.ShouldContain("Loser of tie 1");
        ar.ShouldContain("المركز الثالث");
        ar.ShouldContain("الخاسر من المواجهة 1");
    }

    [Fact]
    public async Task A_result_after_extra_time_says_so_in_both_languages()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.Knockout),
            play: stages => stages[0].Matches.First(m => m.HomeTeamId is not null && m.AwayTeamId is not null).RecordResult(2, 1, null, null, TestClock.Start, extraTime: true));

        var en = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value.Sections["bracket"];
        var ar = (await Page.Handle(new GetPublicTournamentQuery(1, "ar"), Ct)).Value.Sections["bracket"];

        en.ShouldContain("<span class=\"match-aet\">a.e.t.</span>");
        ar.ShouldContain("بعد الوقت الإضافي");
    }

    [Fact]
    public async Task A_live_match_shows_its_running_score_and_minute_and_moves_the_stamp()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League),
            play: stages => stages[0].Matches.First().SetLive(1, 0, 37));

        var en = await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct);
        var ar = (await Page.Handle(new GetPublicTournamentQuery(1, "ar"), Ct)).Value.Sections["fixtures"];

        var html = en.Value.Sections.Values.First(h => h.Contains("match-live"));
        html.ShouldContain("<span class=\"match-live\">Live <bdi>37'</bdi></span>");
        ar.ShouldContain("مباشر");

        var stages = await _stages.ListAsync(new StagesReadSpec(1), Ct);
        stages[0].Matches.First().SetLive(2, 0, 50);
        (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value.Stamp.ShouldBe(en.Value.Stamp + 1);
    }

    [Fact]
    public async Task Groups_then_knockout_has_all_four_sections()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.GroupsKnockout, GroupCount: 2, Advancing: 2), teams: 8);

        var sections = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value.Sections;

        sections.Keys.ShouldBe(["teams", "standings", "fixtures", "bracket"], ignoreOrder: true);
        sections["standings"].ShouldContain("Group A");
        sections["bracket"].ShouldContain("Group A, place 1");
    }

    [Fact]
    public async Task In_arabic_texts_are_arabic_and_names_are_the_arabic_names()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));

        var page = (await Page.Handle(new GetPublicTournamentQuery(1, "ar"), Ct)).Value;

        page.Name.ShouldBe("الدوري");
        page.Sections["standings"].ShouldContain("الترتيب");
        page.Sections["standings"].ShouldContain("<bdi>فريق 1</bdi>");
        page.Sections["fixtures"].ShouldContain("الجولة 1");
    }

    [Fact]
    public async Task Arabic_indic_digits_are_an_option_and_never_change_the_markup_structure()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: stages => stages[0].Matches.First().RecordResult(2, 1, null, null, TestClock.Start));

        var latin = (await Page.Handle(new GetPublicTournamentQuery(1, "ar"), Ct)).Value.Sections["standings"];
        var arabic = (await Page.Handle(new GetPublicTournamentQuery(1, "ar", ArabicDigits: true), Ct)).Value.Sections["standings"];

        arabic.ShouldContain("٣"); // three points
        latin.ShouldNotContain("٣");
        System.Text.RegularExpressions.Regex.Replace(arabic, "[\u0660-\u0669]", "0").Length.ShouldBe(System.Text.RegularExpressions.Regex.Replace(latin, "[0-9]", "0").Length);
    }

    [Fact]
    public async Task Every_value_is_html_encoded()
    {
        var tournament = Setup(published: true, new FixtureOptions(FixtureFormats.League));
        var evil = Team.Create("u", "<script>alert(1)</script>", "\"><img src=x onerror=alert(1)>", null, _clock.Now);
        typeof(Team).GetProperty(nameof(Team.Id))!.SetValue(evil, 1);
        _teams.ListAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>()).Returns([evil]);

        foreach (var lang in new[] { "ar", "en" })
        {
            var sections = (await Page.Handle(new GetPublicTournamentQuery(1, lang), Ct)).Value.Sections;
            foreach (var html in sections.Values)
            {
                html.ShouldNotContain("<script");
                html.ShouldNotContain("<img");
                System.Text.RegularExpressions.Regex.IsMatch(html, "<(?!/?(section|h[1-6]|ul|ol|li|table|caption|thead|tbody|tr|th|td|strong|span|bdi|p|div)[ >])").ShouldBeFalse(); // only the tags the module writes
            }
            sections["teams"].ShouldContain("&lt;");
        }
        tournament.ShouldNotBeNull();
    }

    [Fact]
    public async Task The_stamp_grows_with_every_result()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: stages => stages[0].Matches.First().RecordResult(1, 0, null, null, TestClock.Start));
        var before = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value.Stamp;
        var after = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value.Stamp;
        after.ShouldBe(before);

        var stages = await _stages.ListAsync(new StagesReadSpec(1), Ct);
        stages[0].Matches.First().RecordResult(2, 0, null, null, TestClock.Start);

        (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value.Stamp.ShouldBe(before + 1);
    }

    [Fact]
    public async Task Each_match_on_the_tournament_page_has_an_anchor_but_not_on_a_team_page()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));

        var page = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value;
        var anchors = System.Text.RegularExpressions.Regex.Matches(page.Sections["fixtures"], "<li class=\"tournament-match\" id=\"match-(\\d+)\" data-match=\"\\1\">");
        anchors.Count.ShouldBe(System.Text.RegularExpressions.Regex.Matches(page.Sections["fixtures"], "class=\"tournament-match\"").Count); // every match, the number it is known by

        var team = (await new GetPublicTeamHandler(_tournaments, _stages, _teams, _players, _reports).Handle(new GetPublicTeamQuery(1, 2, "en"), Ct)).Value;
        team.Html.ShouldNotContain("id=\"match-"); // a team list can sit on a page that has the match already
    }

    private GetPublicMatchHandler MatchPage => new(_tournaments, _stages, _teams, _players, _reports);

    [Fact]
    public async Task A_match_page_names_both_teams_gives_the_score_and_lists_goals_and_cards_by_minute()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: stages =>
        {
            var m = stages[0].Matches.First();
            m.RecordResult(2, 1, null, null, TestClock.Start);
            m.SetEvents([new("goal", m.AwayTeamId!.Value, 80, "Omar", null), new("goal", m.HomeTeamId!.Value, 10, "Ali", "Sami"), new("yellow", m.HomeTeamId!.Value, 55, "Ali", null)]);
        });

        var page = (await MatchPage.Handle(new GetPublicMatchQuery(1, 1, "en"), Ct)).Value;

        page.Number.ShouldBe(1);
        (page.HomeScore, page.AwayScore).ShouldBe((2, 1));
        page.Home.ShouldStartWith("Team ");
        page.Html.ShouldContain("data-match=\"1\"");
        page.Html.ShouldContain("Yellow card");
        page.Html.ShouldContain("(assist: <bdi>Sami</bdi>)");
        page.Html.IndexOf("<bdi>10'</bdi>", StringComparison.Ordinal).ShouldBeLessThan(page.Html.IndexOf("<bdi>80'</bdi>", StringComparison.Ordinal)); // by minute, not as entered
        page.Html.ShouldNotContain("id=\"match-");
    }

    [Fact]
    public async Task A_match_page_without_events_has_no_events_list_and_one_in_arabic_has_arabic_texts()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));

        var page = (await MatchPage.Handle(new GetPublicMatchQuery(1, 1, "ar"), Ct)).Value;

        page.HomeScore.ShouldBeNull();
        page.Html.ShouldNotContain("tournament-events");
        page.Html.ShouldContain("الجولة");
    }

    [Fact]
    public async Task A_match_page_is_not_found_for_a_draft_an_unknown_number_or_a_bye()
    {
        Setup(published: false, new FixtureOptions(FixtureFormats.League));
        (await MatchPage.Handle(new GetPublicMatchQuery(1, 1, "en"), Ct)).Status.ShouldBe(ResultStatus.NotFound);

        Setup(published: true, new FixtureOptions(FixtureFormats.League));
        (await MatchPage.Handle(new GetPublicMatchQuery(1, 999, "en"), Ct)).Status.ShouldBe(ResultStatus.NotFound);

        var byeNumber = 0;
        Setup(published: true, new FixtureOptions(FixtureFormats.Knockout), teams: 3, play: stages => byeNumber = stages.SelectMany(st => st.Matches).First(m => m.IsBye).Number); // 3 teams: one bye in round 1
        (await MatchPage.Handle(new GetPublicMatchQuery(1, byeNumber, "en"), Ct)).Status.ShouldBe(ResultStatus.NotFound);
        (await MatchPage.Handle(new GetPublicMatchQuery(1, 1, "bad lang!"), Ct)).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task A_team_page_has_the_teams_place_and_only_its_matches()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));

        var page = (await new GetPublicTeamHandler(_tournaments, _stages, _teams, _players, _reports).Handle(new GetPublicTeamQuery(1, 2, "en"), Ct)).Value;

        page.Name.ShouldBe("Team 2");
        System.Text.RegularExpressions.Regex.Matches(page.Html, "class=\"tournament-match\"").Count.ShouldBe(3); // plays the 3 others
        page.Html.ShouldContain("Place");
    }

    [Fact]
    public async Task A_team_page_lists_its_squad_by_name_in_the_pages_language_and_has_none_when_none_was_chosen()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));
        var tournament = (await _tournaments.FirstOrDefaultAsync(new soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate.CompetitionReadSpec(1), Ct))!;
        var handler = new GetPublicTeamHandler(_tournaments, _stages, _teams, _players, _reports);
        (await handler.Handle(new GetPublicTeamQuery(1, 2, "en"), Ct)).Value.Squad.ShouldBeEmpty();

        var keeper = soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate.Player.Create("u", 2, "حارس <b>", "Keeper <b>", 1, "goalkeeper", DateTimeOffset.UnixEpoch);
        var other = soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate.Player.Create("u", 2, "لاعب", null, null, null, DateTimeOffset.UnixEpoch);
        typeof(soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate.Player).GetProperty("Id")!.SetValue(keeper, 11);
        typeof(soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate.Player).GetProperty("Id")!.SetValue(other, 12);
        tournament.SetSquad(2, [new(11, null), new(12, 20)], DateTimeOffset.UnixEpoch);
        _players.ListAsync(Arg.Any<Ardalis.Specification.ISpecification<soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate.Player>>(), Arg.Any<CancellationToken>()).Returns([keeper, other]);

        var en = (await handler.Handle(new GetPublicTeamQuery(1, 2, "en"), Ct)).Value;
        en.Squad!.Select(m => (m.Name, m.ShirtNumber, m.Position)).ShouldBe([("Keeper <b>", (int?)1, "goalkeeper"), ("لاعب", 20, "")]); // no English name: the Arabic one
        en.Html.ShouldContain("Squad");
        en.Html.ShouldContain("Keeper &lt;b&gt;");
        en.Html.ShouldNotContain("<b>");
        var ar = (await handler.Handle(new GetPublicTeamQuery(1, 2, "ar"), Ct)).Value;
        ar.Squad![0].Name.ShouldBe("حارس <b>");
        ar.Html.ShouldContain("قائمة اللاعبين");
    }

    [Fact]
    public async Task A_team_page_squad_shows_minutes_and_appearances_from_the_finished_matches_with_a_lineup()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: PlayedWithLineup);
        var tournament = (await _tournaments.FirstOrDefaultAsync(new soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate.CompetitionReadSpec(1), Ct))!;
        var stages = await _stages.ListAsync(new StagesWithLineupsReadSpec(1), Ct);
        var home = stages[0].Matches.First().HomeTeamId!.Value;
        var away = stages[0].Matches.First().AwayTeamId!.Value;
        tournament.SetSquad(home, [new(1, null), new(2, null), new(12, null)], DateTimeOffset.UnixEpoch);
        tournament.SetSquad(away, [new(1, null)], DateTimeOffset.UnixEpoch);
        var handler = new GetPublicTeamHandler(_tournaments, _stages, _teams, _players, _reports);

        var page = (await handler.Handle(new GetPublicTeamQuery(1, home, "en"), Ct)).Value;

        page.Squad!.Select(m => (m.ShirtNumber, m.Minutes, m.Appearances)).ShouldBe([(1, 90, 1), (2, 60, 1), (12, 30, 1)]); // starter, subbed off at 60, came on at 60
        page.Html.ShouldContain("<span class=\"squad-minutes\">90 min</span>");
        page.Html.ShouldContain("<span class=\"squad-apps\">1 apps</span>");
        var arabic = (await handler.Handle(new GetPublicTeamQuery(1, home, "ar"), Ct)).Value;
        arabic.Html.ShouldContain("90 دقيقة");
        // The away team has no line-up in the match: no numbers at all, nothing invented.
        (await handler.Handle(new GetPublicTeamQuery(1, away, "en"), Ct)).Value.Squad!.ShouldAllBe(m => m.Minutes == null && m.Appearances == null);
    }

    [Fact]
    public async Task A_team_that_is_not_in_the_tournament_or_a_draft_is_not_found()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));
        (await new GetPublicTeamHandler(_tournaments, _stages, _teams, _players, _reports).Handle(new GetPublicTeamQuery(1, 99, "en"), Ct)).Status.ShouldBe(ResultStatus.NotFound);

        Setup(published: false, new FixtureOptions(FixtureFormats.League));
        (await new GetPublicTeamHandler(_tournaments, _stages, _teams, _players, _reports).Handle(new GetPublicTeamQuery(1, 1, "en"), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task The_list_pages_published_tournaments_with_the_language_name()
    {
        var published = Competition.Create("u", "الدوري", "League", null, null, null, _clock.Now);
        _tournaments.ListAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns([published]);
        _tournaments.CountAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(1);
        var handler = new ListPublicTournamentsHandler(_tournaments, Options.Create(new TournamentOptions { MaxPageSize = 50 }));

        var en = (await handler.Handle(new ListPublicTournamentsQuery("en"), Ct)).Value;
        var ar = (await handler.Handle(new ListPublicTournamentsQuery("ar"), Ct)).Value;

        en.Items.Single().Name.ShouldBe("League");
        ar.Items.Single().Name.ShouldBe("الدوري");
        (await handler.Handle(new ListPublicTournamentsQuery("en", 1, 500), Ct)).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task The_match_list_gives_each_published_tournament_the_numbers_of_its_matches_with_two_teams()
    {
        var tournament = Setup(published: true, new FixtureOptions(FixtureFormats.League), teams: 3);
        _tournaments.ListAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns([tournament]);
        _tournaments.CountAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(1);
        var handler = new ListPublicMatchesHandler(_tournaments, _stages, Options.Create(new TournamentOptions { MaxPageSize = 50 }));

        var page = (await handler.Handle(new ListPublicMatchesQuery(), Ct)).Value;

        var row = page.Items.Single();
        row.Numbers.Count.ShouldBe(3); // three teams play three matches, each pair once; byes are not listed
        row.Numbers.ShouldBe(row.Numbers.Distinct().Order().ToList());
        row.Teams!.Count.ShouldBe(3); // every team of the tournament has a team page
        row.Teams.ShouldBe(row.Teams.Distinct().Order().ToList());
        (await handler.Handle(new ListPublicMatchesQuery(1, 500), Ct)).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task Editing_a_published_tournament_announces_the_change_and_a_draft_edit_does_not()
    {
        var repo = Substitute.For<IRepository<Competition>>();
        var events = Substitute.For<IIntegrationEvents>();
        var tournament = Competition.Create("u", "الدوري", null, null, null, null, _clock.Now);
        tournament.AddTeam(1, _clock.Now);
        tournament.AddTeam(2, _clock.Now);
        repo.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);
        _teams.ListAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>()).Returns([]);
        var handler = new EditTournamentHandler(repo, _teams, events, _clock);

        await handler.Handle(new EditTournamentCommand(1, tournament.Version, "الدوري 2", null, null, null, null), Ct);
        events.DidNotReceiveWithAnyArgs().Publish(default!, default(TournamentPublication)!, default!);

        tournament.Publish(_clock.Now);
        await handler.Handle(new EditTournamentCommand(1, tournament.Version, "الدوري 3", null, null, null, null), Ct);
        events.Received(1).Publish(TournamentEvents.TournamentChanged, Arg.Any<TournamentPublication>(), Arg.Any<string>());
    }

    private GetPublicWidgetHandler Widget => new(_tournaments, _stages, _teams);

    [Fact]
    public async Task The_standings_widget_shows_only_the_top_rows_and_no_heading()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));

        var html = (await Widget.Handle(new GetPublicWidgetQuery(1, "standings", "en", Limit: 2), Ct)).Value.Html;

        System.Text.RegularExpressions.Regex.Matches(html, "<tr data-team").Count.ShouldBe(2);
        html.ShouldNotContain("<h2>");
    }

    [Fact]
    public async Task The_next_matches_skip_played_ones_and_can_follow_one_team()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: stages => stages[0].Matches.First().RecordResult(1, 0, null, null, TestClock.Start));

        var all = (await Widget.Handle(new GetPublicWidgetQuery(1, "next", "en", Limit: 20), Ct)).Value.Html;
        var one = (await Widget.Handle(new GetPublicWidgetQuery(1, "next", "en", Limit: 20, TeamId: 1), Ct)).Value.Html;

        System.Text.RegularExpressions.Regex.Matches(all, "class=\"tournament-match\"").Count.ShouldBe(5); // 6 matches, 1 played
        System.Text.RegularExpressions.Regex.Matches(one, "class=\"tournament-match\"").Count.ShouldBeLessThan(3);
        all.ShouldNotContain("<h2>");
    }

    [Fact]
    public async Task A_widget_of_a_draft_or_with_bad_input_is_refused()
    {
        Setup(published: false, new FixtureOptions(FixtureFormats.League));
        (await Widget.Handle(new GetPublicWidgetQuery(1, "standings", "en"), Ct)).Status.ShouldBe(ResultStatus.NotFound);

        Setup(published: true, new FixtureOptions(FixtureFormats.League));
        (await Widget.Handle(new GetPublicWidgetQuery(1, "nonsense", "en"), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await Widget.Handle(new GetPublicWidgetQuery(1, "next", "en", Limit: 0), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await Widget.Handle(new GetPublicWidgetQuery(1, "next", "en", Limit: 99), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await Widget.Handle(new GetPublicWidgetQuery(1, "next", "en", TeamId: 99), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task With_nothing_left_to_play_the_next_widget_has_nothing_to_show()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), teams: 2, play: stages => stages[0].Matches.ToList().ForEach(m => m.RecordResult(1, 0, null, null, TestClock.Start)));

        (await Widget.Handle(new GetPublicWidgetQuery(1, "next", "en"), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    private static void Finish(List<Stage> stages, string report)
    {
        var match = stages[0].Matches.First();
        match.RecordResult(2, 1, null, null, TestClock.Start);
        match.SetReport(report);
    }

    [Fact]
    public async Task A_published_report_shows_as_a_link_on_its_match_in_the_page_language()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: stages => Finish(stages, "abc123"));
        _reports.ResolveAsync(Arg.Any<IReadOnlyCollection<string>>(), "ar", Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, ReportLink> { ["abc123"] = new("تقرير", "/ar/news/x") });

        var html = (await Page.Handle(new GetPublicTournamentQuery(1, "ar"), Ct)).Value.Sections["fixtures"];

        html.ShouldContain("<a class=\"match-report\" href=\"/ar/news/x\" title=\"تقرير\">تقرير المباراة</a>");
        System.Text.RegularExpressions.Regex.Matches(html, "match-report").Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_report_that_is_not_published_or_not_found_shows_no_link_and_the_page_still_answers()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: stages => Finish(stages, "abc123"));
        _reports.ResolveAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<string, ReportLink>());

        var result = await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Sections["fixtures"].ShouldNotContain("match-report");
    }

    [Fact]
    public async Task Without_any_report_nothing_is_looked_up()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));

        await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct);

        await _reports.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default!, default);
    }

    [Fact]
    public async Task A_report_title_and_address_are_encoded()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: stages => Finish(stages, "abc123"));
        _reports.ResolveAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, ReportLink> { ["abc123"] = new("\"><script>x()</script>", "/en/a?b=1&c=2") });

        var html = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value.Sections["fixtures"];

        html.ShouldNotContain("<script");
        html.ShouldContain("&amp;c=2");
    }

    [Fact]
    public async Task Only_scheduled_matches_with_both_teams_known_are_listed_as_data_in_the_pages_language()
    {
        var at = new DateTimeOffset(2027, 3, 5, 18, 30, 0, TimeSpan.Zero);
        Setup(published: true, new FixtureOptions(FixtureFormats.League), teams: 4, play: stages =>
        {
            var matches = stages[0].Matches.ToList();
            matches[1].SetKickoff(at.AddDays(1));
            matches[0].SetKickoff(at);
        });

        var ar = (await Page.Handle(new GetPublicTournamentQuery(1, "ar"), Ct)).Value;
        var en = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value;

        ar.Matches!.Select(m => m.KickoffAt).ShouldBe([at, at.AddDays(1)]);
        ar.Matches![0].Home.ShouldStartWith("فريق");
        en.Matches![0].Home.ShouldStartWith("Team");
        en.Matches![0].HomeScore.ShouldBeNull();
    }

    [Fact]
    public async Task Without_a_schedule_there_is_no_match_data_and_a_kickoff_changes_the_stamp()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));
        var before = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value;
        before.Matches.ShouldBeEmpty();

        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: stages => stages[0].Matches.First().SetKickoff(DateTimeOffset.UtcNow));
        var after = (await Page.Handle(new GetPublicTournamentQuery(1, "en"), Ct)).Value;

        after.Stamp.ShouldNotBe(before.Stamp);
    }
    private GetPublicReportMatchHandler ReportMatch => new(_tournaments, _stages, _teams);

    private void LinkReport(string id, bool played = true)
    {
        Stage? stage = null;
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: stages =>
        {
            stage = stages[0];
            var first = stage.Matches.First();
            first.SetReport(id);
            if (played) first.RecordResult(2, 1, null, null, _clock.Now);
        });
        _stages.FirstOrDefaultAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns(stage);
    }

    [Fact]
    public async Task A_linked_report_gives_its_match_with_both_teams_the_score_and_the_tournament_in_the_asked_language()
    {
        LinkReport("abc_1-X");

        var ar = (await ReportMatch.Handle(new GetPublicReportMatchQuery("abc_1-X", "ar"), Ct)).Value;
        var en = (await ReportMatch.Handle(new GetPublicReportMatchQuery(" abc_1-X ", "en"), Ct)).Value;

        ar.TournamentName.ShouldBe("الدوري");
        ar.Home.ShouldStartWith("فريق");
        en.TournamentName.ShouldBe("League");
        en.Home.ShouldStartWith("Team");
        (en.HomeScore, en.AwayScore).ShouldBe((2, 1));
    }

    [Fact]
    public async Task A_report_nobody_links_a_draft_tournament_and_a_bad_id_are_all_not_found()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League));
        _stages.FirstOrDefaultAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns((Stage?)null);
        (await ReportMatch.Handle(new GetPublicReportMatchQuery("nobody", "en"), Ct)).Status.ShouldBe(ResultStatus.NotFound);

        LinkReport("abc");
        Setup(published: false, new FixtureOptions(FixtureFormats.League));
        (await ReportMatch.Handle(new GetPublicReportMatchQuery("abc", "en"), Ct)).Status.ShouldBe(ResultStatus.NotFound);

        (await ReportMatch.Handle(new GetPublicReportMatchQuery("", "en"), Ct)).Status.ShouldBe(ResultStatus.NotFound);
        (await ReportMatch.Handle(new GetPublicReportMatchQuery(new string('a', 65), "en"), Ct)).Status.ShouldBe(ResultStatus.NotFound);
        (await ReportMatch.Handle(new GetPublicReportMatchQuery("abc", "x\"><"), Ct)).Status.ShouldBe(ResultStatus.Invalid);
    }

    private static Player Named(int id, int teamId, string ar, string? en)
    {
        var player = Player.Create("user-1", teamId, ar, en, id, "midfielder", DateTimeOffset.UnixEpoch);
        typeof(Player).GetProperty(nameof(Player.Id))!.SetValue(player, id);
        return player;
    }

    private void PlayedWithLineup(List<Stage> stages)
    {
        var m = stages[0].Matches.First();
        var home = m.HomeTeamId!.Value;
        m.RecordResult(1, 0, null, null, TestClock.Start);
        m.ReplaceLineup(home, [.. Enumerable.Range(1, 11).Select(i => new LineupEntry(home, i, LineupRoles.Starter, i, i == 1, i - 1)), new LineupEntry(home, 12, LineupRoles.Bench, 12, false, 11)],
            [new Substitution(home, 60, 2, 12, 0)]);
        _players.ListAsync(Arg.Any<ISpecification<Player>>(), Arg.Any<CancellationToken>())
            .Returns(Enumerable.Range(1, 12).Select(i => Named(i, home, $"لاعب {i}", i == 1 ? "Ali" : null)).ToList());
    }

    [Fact]
    public async Task A_match_page_shows_the_announced_lineup_with_the_bench_substitutions_and_minutes_in_the_page_language()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: PlayedWithLineup);

        var page = (await MatchPage.Handle(new GetPublicMatchQuery(1, 1, "en"), Ct)).Value;

        page.Lineups!.Away.ShouldBeNull(); // only the home team announced
        var home = page.Lineups.Home!;
        home.Starters.Count.ShouldBe(11);
        home.Starters[0].ShouldBe(new PublicLineupPlayer("Ali", 1, true, 90)); // English name, captain, a full match
        home.Starters[1].Minutes.ShouldBe(60); // went off at 60
        home.Bench.Single().ShouldBe(new PublicLineupPlayer("لاعب 12", 12, false, 30)); // no English name: the Arabic one
        home.Substitutions.Single().ShouldBe(new PublicSubstitution(60, "لاعب 2", "لاعب 12"));
        page.Html.ShouldContain("Starting line-up");
        page.Html.ShouldContain("<span class=\"lineup-captain\"");
        page.Html.ShouldContain("30 min played");
        page.Html.ShouldContain("<bdi>60'</bdi> <span class=\"sub-off\">off <bdi>لاعب 2</bdi></span>");
    }

    [Fact]
    public async Task The_arabic_match_page_has_arabic_headings_and_a_match_without_lineups_has_none()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: PlayedWithLineup);
        var arabic = (await MatchPage.Handle(new GetPublicMatchQuery(1, 1, "ar", ArabicDigits: true), Ct)).Value;

        arabic.Html.ShouldContain("التشكيلة الأساسية");
        arabic.Html.ShouldContain("الاحتياط");
        arabic.Html.ShouldContain("التبديلات");
        arabic.Html.ShouldContain("لعب ٣٠ دقيقة");
        arabic.Lineups!.Home!.Starters[0].Name.ShouldBe("لاعب 1");

        Setup(published: true, new FixtureOptions(FixtureFormats.League));
        var none = (await MatchPage.Handle(new GetPublicMatchQuery(1, 1, "en"), Ct)).Value;
        none.Lineups.ShouldBeNull();
        none.Html.ShouldNotContain("tournament-lineup");
    }

    [Fact]
    public async Task A_changed_lineup_moves_the_page_stamp()
    {
        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: stages => stages[0].Matches.First().RecordResult(1, 0, null, null, TestClock.Start));
        var before = (await MatchPage.Handle(new GetPublicMatchQuery(1, 1, "en"), Ct)).Value.Stamp;

        Setup(published: true, new FixtureOptions(FixtureFormats.League), play: PlayedWithLineup);
        var after = (await MatchPage.Handle(new GetPublicMatchQuery(1, 1, "en"), Ct)).Value.Stamp;

        after.ShouldBeGreaterThan(before);
    }
}

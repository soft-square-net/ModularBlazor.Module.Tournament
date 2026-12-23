using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.Module.Tournament.Pages;

namespace soft.square.net.Module.Tournament.Tests;

/// <summary>The Results page against a fake API (bUnit): the table, the score inputs and saving. Golden/results.{culture}.html hold its markup.</summary>
public sealed class ResultsPageTests : TournamentTestContext
{
    private IRenderedComponent<Results> Loaded()
    {
        var cut = Render<Results>(p => p.Add(x => x.Id, 8));
        cut.WaitForAssertion(() => cut.FindAll("li[data-match]").Count.ShouldBe(3));
        return cut;
    }

    [Fact]
    public void It_reads_the_fixtures_and_the_standings()
    {
        var cut = Loaded();

        Api.Calls.ShouldContain(("GET", "/api/tournament/tournaments/8/fixtures"));
        Api.Calls.ShouldContain(("GET", "/api/tournament/tournaments/8/standings"));
        cut.FindAll("[data-table=league] tbody tr").Count.ShouldBe(4);
        cut.Find("[data-table=league] tbody tr").TextContent.ShouldContain("Al Ahly");
    }

    [Fact]
    public void A_played_match_shows_its_score_and_a_clear_button_and_an_open_one_does_not()
    {
        var cut = Loaded();

        var played = cut.Find("li[data-match='1']");
        played.QuerySelectorAll("input")[0].GetAttribute("value").ShouldBe("2");
        played.QuerySelectorAll("button").Select(b => b.TextContent.Trim()).ShouldBe(["Save", "Set kickoff", "Clear", "Link report", "Create report"]);
        cut.Find("li[data-match='2']").QuerySelectorAll("button").Select(b => b.TextContent.Trim()).ShouldBe(["Save", "Update live score", "Set kickoff"]);
    }

    [Fact]
    public void A_live_score_goes_to_the_live_endpoint_with_the_match_version()
    {
        var cut = Loaded();
        for (var i = 0; i < 3; i++)
            cut.Find("li[data-match='2']").QuerySelectorAll(".mn-live input")[i].Change(new[] { "1", "0", "37" }[i]);

        cut.Find("li[data-match='2'] .mn-live button").Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/12/live")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        (body.RootElement.GetProperty("homeScore").GetInt32(), body.RootElement.GetProperty("awayScore").GetInt32(), body.RootElement.GetProperty("minute").GetInt32()).ShouldBe((1, 0, 37));
    }

    [Fact]
    public void Linking_a_report_sends_the_post_id_and_the_version_of_the_match()
    {
        var cut = Loaded();
        var played = cut.Find("li[data-match='1']");
        played.QuerySelector("input.mn-report-id")!.Change(" abc-123 ");

        cut.Find("li[data-match='1'] .mn-report button").Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/11/report")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        body.RootElement.GetProperty("publicId").GetString().ShouldBe("abc-123");
    }

    [Fact]
    public void Setting_a_kickoff_sends_it_in_utc_with_the_version_of_the_match()
    {
        var cut = Loaded();
        cut.Find("li[data-match='2'] input.mn-kickoff-at").Change("2027-03-05T18:30");

        cut.Find("li[data-match='2'] .mn-kickoff button").Click();

        cut.WaitForAssertion(() => Api.Calls.Any(c => c.Item1 == "PUT" && c.Item2.EndsWith("/kickoff", StringComparison.Ordinal)).ShouldBeTrue());
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        body.RootElement.GetProperty("kickoffAt").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2027, 3, 5, 18, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Create_report_sends_the_writer_to_contents_with_the_kind_a_title_from_the_result_and_the_way_back()
    {
        var cut = Loaded();

        cut.Find("li[data-match='1'] .mn-create-report").Click();

        var uri = new Uri(Services.GetRequiredService<NavigationManager>().Uri);
        uri.AbsolutePath.ShouldEndWith("/contents");
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        query["newKind"].ShouldBe("post.match-report");
        query["newTitle"].ShouldBe("Al Ahly 2–1 Masry");
        query["returnTo"].ShouldBe("tournament/results/8?match=11");
    }

    [Fact]
    public void Coming_back_with_a_post_id_fills_that_matchs_report_field_and_links_nothing()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("/tournament/results/8?match=11&report=post-42");

        var cut = Loaded();

        cut.WaitForAssertion(() => cut.Find("li[data-match='1'] input.mn-report-id").GetAttribute("value").ShouldBe("post-42"));
        Api.Calls.ShouldNotContain(c => c.Item1 == "PUT");
    }

    [Fact]
    public void A_match_with_a_report_has_no_create_button()
    {
        Api.ReportOfMatch11 = "abc";

        var cut = Loaded();

        cut.FindAll("li[data-match='1'] .mn-create-report").ShouldBeEmpty();
    }

    [Fact]
    public void The_top_scorers_are_listed_and_a_finished_match_links_to_its_goals_and_cards()
    {
        var cut = Loaded();

        Api.Calls.ShouldContain(("GET", "/api/tournament/tournaments/8/scorers"));
        var rows = cut.FindAll("[data-table=scorers] tbody tr");
        rows.Count.ShouldBe(2);
        rows[0].TextContent.ShouldContain("Ali");
        rows[0].TextContent.ShouldContain("Al Ahly");
        cut.Find("li[data-match='1'] a.mn-events-link").GetAttribute("href").ShouldBe("tournament/results/8/events/11");
        cut.FindAll("li[data-match='2'] a.mn-events-link").ShouldBeEmpty();
        cut.Find("li[data-match='1'] a.mn-lineup-link").GetAttribute("href").ShouldBe("tournament/results/8/lineup/11"); // a line-up before the result too
        cut.Find("li[data-match='2'] a.mn-lineup-link").GetAttribute("href").ShouldBe("tournament/results/8/lineup/12");
    }

    [Fact]
    public void An_open_match_has_no_report_field()
    {
        Loaded().Find("li[data-match='2']").QuerySelectorAll("input.mn-report-id").Length.ShouldBe(0);
    }

    [Fact]
    public void A_match_whose_teams_are_not_known_has_no_inputs_only_where_its_teams_come_from()
    {
        var cut = Loaded();

        var knockout = cut.FindAll("li[data-match='1']").Last();
        knockout.QuerySelectorAll("input").Length.ShouldBe(0);
        knockout.TextContent.ShouldContain("Group A, place 1");
    }

    private IRenderedComponent<Results> LoadedAuto()
    {
        Api.AutoReportCategory = "c-sport";
        var cut = Render<Results>(p => p.Add(x => x.Id, 8));
        cut.WaitForAssertion(() => cut.FindAll("li[data-match]").Count.ShouldBe(3));
        return cut;
    }

    private static void SaveMatch2(IRenderedComponent<Results> cut)
    {
        var open = cut.Find("li[data-match='2']");
        open.QuerySelectorAll("input")[0].Change("3");
        open.QuerySelectorAll("input")[1].Change("1");
        cut.Find("li[data-match='2'] button").Click();
    }

    [Fact]
    public void With_the_switch_on_saving_a_result_makes_a_draft_report_and_links_it()
    {
        var cut = LoadedAuto();

        SaveMatch2(cut);

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/12/report")));
        Api.Calls.ShouldContain(("POST", "/api/content/posts"));
        using var post = System.Text.Json.JsonDocument.Parse(Api.PostedReport!);
        post.RootElement.GetProperty("categoryId").GetString().ShouldBe("c-sport");
        post.RootElement.GetProperty("postKind").GetString().ShouldBe("post.match-report");
        post.RootElement.GetProperty("idempotencyKey").GetString().ShouldBe("tournament-8-match-12");
        post.RootElement.GetProperty("title").GetString().ShouldContain("3–1");
        using var link = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        link.RootElement.GetProperty("publicId").GetString().ShouldBe("rep-abc");
    }

    [Fact]
    public void With_the_switch_off_no_report_is_made()
    {
        var cut = Loaded();

        SaveMatch2(cut);

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/12/result")));
        Api.Calls.ShouldNotContain(c => c.Item2.StartsWith("/api/content", StringComparison.Ordinal));
    }

    [Fact]
    public void A_match_that_already_has_a_report_makes_no_second_one()
    {
        Api.ReportOfMatch11 = "post-1";
        Api.AutoReportCategory = "c-sport";
        var cut = Render<Results>(p => p.Add(x => x.Id, 8));
        cut.WaitForAssertion(() => cut.FindAll("li[data-match]").Count.ShouldBe(3));
        var done = cut.Find("li[data-match='1']");
        done.QuerySelectorAll("input")[0].Change("4");
        done.QuerySelectorAll("input")[1].Change("1");

        done.QuerySelector("button")!.Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/11/result")));
        Api.Calls.ShouldNotContain(c => c.Item1 == "POST" && c.Item2 == "/api/content/posts");
    }

    [Fact]
    public void When_Content_refuses_the_result_is_still_saved_and_nothing_is_linked()
    {
        Api.ContentRefuses = true;
        var cut = LoadedAuto();

        SaveMatch2(cut);

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/content/posts")));
        Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/12/result"));
        Api.Calls.ShouldNotContain(("PUT", "/api/tournament/tournaments/8/matches/12/report"));
        cut.Find("li[data-match='2']").QuerySelector(".mn-create-report").ShouldNotBeNull();
    }

    [Fact]
    public void Saving_sends_the_scores_and_the_version_of_the_match()
    {
        var cut = Loaded();
        var open = cut.Find("li[data-match='2']");
        open.QuerySelectorAll("input")[0].Change("3");
        open.QuerySelectorAll("input")[1].Change("1");

        cut.Find("li[data-match='2'] button").Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/12/result")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        body.RootElement.GetProperty("homeScore").GetInt32().ShouldBe(3);
        body.RootElement.GetProperty("awayScore").GetInt32().ShouldBe(1);
        body.RootElement.GetProperty("version").GetInt32().ShouldBe(0);
    }

    [Fact]
    public void Extra_time_and_penalties_are_offered_only_on_the_match_that_decides_a_tie()
    {
        var cut = Render<Results>(p => p.Add(x => x.Id, 9));
        cut.WaitForAssertion(() => cut.FindAll("li[data-match]").Count.ShouldBe(3));

        // A first leg decides nothing: no extra time, no shoot-out. The second leg and the one-match final do.
        cut.Find("li[data-match='1']").QuerySelectorAll(".mn-aet").Length.ShouldBe(0);
        cut.Find("li[data-match='1']").QuerySelectorAll("input[aria-label='Home penalties']").Length.ShouldBe(0);
        cut.Find("li[data-match='2']").QuerySelectorAll("input[aria-label='Home penalties']").Length.ShouldBe(1);
        cut.Find("li[data-match='2']").QuerySelectorAll(".mn-aet").Length.ShouldBe(1);
        cut.Find("li[data-match='3']").QuerySelectorAll(".mn-aet").Length.ShouldBe(1);
    }

    [Fact]
    public void In_arabic_every_text_is_arabic() => InCulture("ar", () =>
    {
        var cut = Loaded();

        cut.Find("[data-table=league] h2").TextContent.ShouldBe("الجدول");
        cut.Find("[data-table=league] thead").TextContent.ShouldContain("نقاط");
        cut.FindAll("li[data-match='1']").Last().TextContent.ShouldContain("المجموعة A، المركز 1");
    });

    [Theory]
    [InlineData("en")]
    [InlineData("ar")]
    public void The_page_matches_its_golden_file(string culture) => InCulture(culture, () =>
        Golden.Match($"results.{culture}", Loaded().Markup));
}

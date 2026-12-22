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
        played.QuerySelectorAll("button").Select(b => b.TextContent.Trim()).ShouldBe(["Save", "Clear", "Link report"]);
        cut.Find("li[data-match='2']").QuerySelectorAll("button").Select(b => b.TextContent.Trim()).ShouldBe(["Save"]);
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

using soft.square.net.Module.Tournament.Pages;

namespace soft.square.net.Module.Tournament.Tests;

/// <summary>The Fixtures page against a fake API (bUnit). Golden/fixtures.{culture}.html hold its markup after a preview.</summary>
public sealed class FixturesPageTests : TournamentTestContext
{
    private IRenderedComponent<Fixtures> Loaded()
    {
        var cut = Render<Fixtures>(p => p.Add(x => x.Id, 7));
        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/tournament/tournaments/7/fixtures")));
        return cut;
    }

    private static void Preview(IRenderedComponent<Fixtures> cut)
    {
        cut.Find("form").Submit();
        cut.WaitForAssertion(() => cut.FindAll("li[data-match]").Count.ShouldBe(3));
    }

    [Fact]
    public void It_reads_the_saved_fixtures_and_starts_with_the_league_format()
    {
        var cut = Loaded();

        cut.Find("#mn-format").GetAttribute("value").ShouldBe("league");
        cut.FindAll("li[data-match]").ShouldBeEmpty();
    }

    [Fact]
    public void The_group_settings_show_only_for_groups_then_knockout()
    {
        var cut = Loaded();
        cut.FindAll("#mn-groups").ShouldBeEmpty();

        cut.Find("#mn-format").Change("groups-knockout");

        cut.FindAll("#mn-groups").Count.ShouldBe(1);
    }

    [Fact]
    public void The_third_place_option_is_for_knockouts_and_goes_with_the_request()
    {
        var cut = Loaded();
        cut.FindAll("#mn-third").ShouldBeEmpty(); // a league has no third place

        cut.Find("#mn-format").Change("knockout");
        cut.Find("#mn-third").Change(true);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/tournament/tournaments/7/fixtures/preview")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        body.RootElement.GetProperty("thirdPlace").GetBoolean().ShouldBeTrue();
        body.RootElement.GetProperty("format").GetString().ShouldBe("knockout");
    }

    [Fact]
    public void The_away_goals_option_shows_only_for_two_legs_and_goes_with_the_request()
    {
        var cut = Loaded();
        cut.Find("#mn-format").Change("knockout");
        cut.FindAll("#mn-awaygoals").ShouldBeEmpty(); // one leg

        cut.Find("#mn-legs").Change("2");
        cut.Find("#mn-awaygoals").Change(true);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/tournament/tournaments/7/fixtures/preview")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        body.RootElement.GetProperty("awayGoals").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public void A_preview_names_the_rounds_from_the_final_and_points_later_rounds_at_earlier_ties()
    {
        var cut = Loaded();

        Preview(cut);

        cut.FindAll("h4").Select(h => h.TextContent).ShouldBe(["Semi-finals", "Final"]);
        cut.FindAll("li[data-match]").Last().TextContent.ShouldContain("Winner of tie 1");
        Api.Calls.ShouldContain(("POST", "/api/tournament/tournaments/7/fixtures/preview"));
    }

    [Fact]
    public void In_arabic_names_and_rounds_are_arabic() => InCulture("ar", () =>
    {
        var cut = Loaded();

        Preview(cut);

        cut.FindAll("h4").Select(h => h.TextContent).ShouldBe(["نصف النهائي", "النهائي"]);
        cut.FindAll("li[data-match]").First().TextContent.ShouldContain("الأهلي");
        cut.FindAll("li[data-match]").Last().TextContent.ShouldContain("الفائز من المواجهة 1");
    });

    [Theory]
    [InlineData("en")]
    [InlineData("ar")]
    public void The_page_matches_its_golden_file(string culture) => InCulture(culture, () =>
    {
        var cut = Loaded();
        Preview(cut);

        Golden.Match($"fixtures.{culture}", cut.Markup);
    });
}

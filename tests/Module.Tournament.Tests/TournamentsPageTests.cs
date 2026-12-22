using soft.square.net.Module.Tournament.Pages;

namespace soft.square.net.Module.Tournament.Tests;

/// <summary>The Tournaments page against a fake API (bUnit). Golden/tournaments.{culture}.html hold its markup.</summary>
public sealed class TournamentsPageTests : TournamentTestContext
{
    private IRenderedComponent<Tournaments> Loaded()
    {
        var cut = Render<Tournaments>();
        cut.WaitForAssertion(() => cut.Find(".mn-pager span").TextContent.ShouldNotBeEmpty());
        return cut;
    }

    [Fact]
    public void It_reads_the_sports_the_teams_and_the_first_page()
    {
        var cut = Loaded();

        Api.Calls.ShouldContain(("GET", "/api/tournament/tournaments/sports"));
        Api.Calls.ShouldContain(("GET", "/api/tournament/tournaments?page=1&pageSize=20"));
        cut.Find(".mn-pager span").TextContent.ShouldBe("Page 1 of 1 (1 tournaments)");
    }

    [Fact]
    public void New_tournament_offers_football_first_and_the_dates()
    {
        var cut = Loaded();

        cut.FindAll(".mn-actions button").Single(b => b.TextContent == "New tournament").Click();

        cut.Find("#mn-sport option").GetAttribute("value").ShouldBe("football");
        cut.Find("#mn-name-ar").GetAttribute("dir").ShouldBe("rtl");
        cut.Find("#mn-starts").GetAttribute("type").ShouldBe("date");
    }

    [Fact]
    public void In_arabic_every_text_is_arabic() => InCulture("ar", () =>
    {
        var cut = Loaded();

        cut.Find(".mn-pager span").TextContent.ShouldBe("الصفحة 1 من 1 (1 بطولة)");
        cut.FindAll(".mn-actions button").Select(b => b.TextContent.Trim()).ShouldContain("بطولة جديدة");
        cut.Find(".mn-actions a").TextContent.ShouldBe("الفرق");
    });

    [Theory]
    [InlineData("en")]
    [InlineData("ar")]
    public void The_page_matches_its_golden_file(string culture) => InCulture(culture, () =>
    {
        var cut = Loaded();
        cut.FindAll(".mn-actions button").Last().Click(); // New tournament: the form too

        Golden.Match($"tournaments.{culture}", cut.Markup);
    });
}

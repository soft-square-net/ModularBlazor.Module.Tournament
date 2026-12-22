using soft.square.net.Module.Tournament.Pages;

namespace soft.square.net.Module.Tournament.Tests;

/// <summary>
/// The Teams page against a fake API (bUnit): it reads the first page, opens the form, and shows every text in the
/// user's language, with what users type marked for its own direction. Golden/teams.{culture}.html hold its markup.
/// </summary>
public sealed class TeamsPageTests : TournamentTestContext
{
    private IRenderedComponent<Teams> Loaded()
    {
        var cut = Render<Teams>();
        cut.WaitForAssertion(() => cut.Find(".mn-pager span").TextContent.ShouldNotBeEmpty());
        return cut;
    }

    [Fact]
    public void It_reads_the_first_page_of_teams()
    {
        var cut = Loaded();

        Api.Calls.ShouldBe([("GET", "/api/tournament/teams?page=1&pageSize=20")]);
        cut.Find(".mn-pager span").TextContent.ShouldBe("Page 1 of 1 (2 teams)");
    }

    [Fact]
    public void New_team_opens_a_form_with_an_arabic_field_that_reads_right_to_left()
    {
        var cut = Loaded();

        cut.FindAll(".mn-actions button").Single(b => b.TextContent == "New team").Click();

        cut.Find(".mn-card h2").TextContent.ShouldBe("New team");
        cut.Find("#mn-name-ar").GetAttribute("dir").ShouldBe("rtl");
        cut.Find("#mn-name-en").GetAttribute("dir").ShouldBe("ltr");
        cut.Find("#mn-short").GetAttribute("dir").ShouldBe("auto");
    }

    [Fact]
    public void In_arabic_every_text_is_arabic() => InCulture("ar", () =>
    {
        var cut = Loaded();

        cut.Find(".mn-pager span").TextContent.ShouldBe("الصفحة 1 من 1 (2 فريقًا)");
        cut.FindAll(".mn-actions button").Select(b => b.TextContent.Trim()).ShouldBe(["بحث", "فريق جديد"]);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("ar")]
    public void The_page_matches_its_golden_file(string culture) => InCulture(culture, () =>
    {
        var cut = Loaded();
        cut.FindAll(".mn-actions button").Last().Click(); // New team: the form too

        Golden.Match($"teams.{culture}", cut.Markup);
    });
}

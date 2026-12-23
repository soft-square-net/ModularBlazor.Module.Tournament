using soft.square.net.ModularBlazor.Abstractions.MudTail;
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

    private async Task OpenSeven(IRenderedComponent<Tournaments> cut) =>
        await cut.InvokeAsync(() => cut.FindComponent<MudTailDataTable>().Instance.OnRowClick.InvokeAsync("7"));

    [Fact]
    public async Task An_open_tournament_offers_the_report_settings_with_the_content_categories()
    {
        var cut = Loaded();

        await OpenSeven(cut);

        cut.WaitForAssertion(() => cut.FindAll("#mn-report-category option").Count.ShouldBe(3));
        cut.FindAll("#mn-report-category option").Select(o => o.TextContent.Trim()).ShouldBe(["Choose a category", "رياضة", "News"]);
        cut.Find("#mn-report-category").HasAttribute("disabled").ShouldBeTrue(); // off: no category yet
        Api.Calls.ShouldContain(("GET", "/api/content/categories"));
    }

    [Fact]
    public async Task Saving_the_report_settings_sends_the_switch_and_the_category()
    {
        var cut = Loaded();
        await OpenSeven(cut);
        cut.WaitForAssertion(() => cut.FindAll("#mn-report-category option").Count.ShouldBe(3));

        cut.Find("#mn-auto-report").Change(true);
        cut.Find("#mn-report-category").Change("c-sport");
        cut.Find(".mn-save-report-settings").Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/7/report-settings")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        body.RootElement.GetProperty("autoReport").GetBoolean().ShouldBeTrue();
        body.RootElement.GetProperty("categoryId").GetString().ShouldBe("c-sport");
        body.RootElement.GetProperty("version").GetInt32().ShouldBe(5);
    }

    [Fact]
    public async Task Without_content_the_settings_say_so_instead_of_listing_categories()
    {
        Api.ContentMissing = true;
        var cut = Loaded();

        await OpenSeven(cut);

        cut.WaitForAssertion(() => cut.Find(".mn-no-content").TextContent.ShouldContain("Content did not answer"));
        cut.FindAll("#mn-report-category").Count.ShouldBe(0);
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

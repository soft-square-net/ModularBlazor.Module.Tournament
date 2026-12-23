using Microsoft.AspNetCore.Components;
using soft.square.net.Module.Tournament.Pages;

namespace soft.square.net.Module.Tournament.Tests;

/// <summary>The goals-and-cards page of a match against a fake API (bUnit): the list, adding, saving. Golden/match-goals.{culture}.html hold its markup.</summary>
public sealed class MatchGoalsPageTests : TournamentTestContext
{
    private IRenderedComponent<MatchGoals> Loaded(int matchId = 11)
    {
        var cut = Render<MatchGoals>(p => p.Add(x => x.Id, 8).Add(x => x.MatchId, matchId));
        cut.WaitForAssertion(() => (cut.FindAll("section[data-match]").Count + cut.FindAll("p.mn-muted").Count).ShouldBeGreaterThan(0));
        return cut;
    }

    [Fact]
    public void The_events_of_the_match_are_listed_with_the_result_in_the_heading()
    {
        Api.EventsListed = true;

        var cut = Loaded();

        Api.Calls.ShouldContain(("GET", "/api/tournament/tournaments/8/fixtures"));
        cut.Find("section[data-match] h2").TextContent.ShouldContain("2–1");
        var rows = cut.FindAll("li.mn-event");
        rows.Count.ShouldBe(2);
        rows[0].QuerySelector("input.mn-player")!.GetAttribute("value").ShouldBe("Ali");
        rows[0].QuerySelector("input.mn-assist")!.GetAttribute("value").ShouldBe("Sami");
        rows[1].QuerySelector("input.mn-assist").ShouldBeNull(); // a card has no assist
    }

    [Fact]
    public void A_team_with_a_lineup_offers_only_its_lineup_players_and_a_team_without_one_its_whole_roster()
    {
        Api.EventsListed = true;
        Api.Team4HasRoster = true;

        var cut = Loaded();

        var rows = cut.FindAll("li.mn-event");
        // Team 1 announced player 5 only; its roster also has player 6. Team 4 has no line-up: both of its (shared fake) roster players.
        var home = rows[0].QuerySelector("select.mn-roster-player")!.QuerySelectorAll("option").Where(o => o.GetAttribute("value") is { Length: > 0 }).Select(o => o.GetAttribute("value")).ToList();
        home.ShouldBe(["5"]);
        var away = rows[1].QuerySelector("select.mn-roster-player")!.QuerySelectorAll("option").Where(o => o.GetAttribute("value") is { Length: > 0 }).Select(o => o.GetAttribute("value")).ToList();
        away.ShouldBe(["5", "6"]);
    }

    [Fact]
    public void A_match_without_a_result_asks_for_the_result_first_and_an_unknown_match_says_so()
    {
        Loaded(12).Markup.ShouldContain("Record the result of the match first.");
        Loaded(999).Markup.ShouldContain("This match was not found.");
    }

    [Fact]
    public void Adding_a_goal_and_saving_sends_the_whole_list_with_the_version_of_the_match()
    {
        var cut = Loaded();
        cut.Find("button.mn-add").Click();
        var row = cut.Find("li.mn-event");
        row.QuerySelector("input.mn-minute")!.Change("12");
        row.QuerySelector("input.mn-player")!.Change("Ali");
        row.QuerySelector("input.mn-assist")!.Change("Sami");

        cut.Find("button.mn-save").Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/11/events")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        body.RootElement.GetProperty("version").GetInt32().ShouldBe(1);
        var e = body.RootElement.GetProperty("events").EnumerateArray().Single();
        e.GetProperty("kind").GetString().ShouldBe("goal");
        e.GetProperty("teamId").GetInt32().ShouldBe(1);
        e.GetProperty("minute").GetInt32().ShouldBe(12);
        e.GetProperty("player").GetString().ShouldBe("Ali");
        e.GetProperty("assist").GetString().ShouldBe("Sami");
    }

    [Fact]
    public void Picking_a_roster_player_fills_the_name_and_sends_the_id()
    {
        var cut = Loaded();
        cut.Find("button.mn-add").Click();
        var row = cut.Find("li.mn-event");
        row.QuerySelector("input.mn-minute")!.Change("12");

        row.QuerySelector("select.mn-roster-player")!.Change("5");
        cut.Find("li.mn-event input.mn-player").GetAttribute("value").ShouldBe("محمد الشناوي");
        cut.Find("button.mn-save").Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/11/events")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        var e = body.RootElement.GetProperty("events").EnumerateArray().Single();
        e.GetProperty("playerId").GetInt32().ShouldBe(5);
        e.GetProperty("player").GetString().ShouldBe("محمد الشناوي");
    }

    [Fact]
    public void Typing_a_name_after_picking_drops_the_link()
    {
        var cut = Loaded();
        cut.Find("button.mn-add").Click();
        var row = cut.Find("li.mn-event");
        row.QuerySelector("input.mn-minute")!.Change("12");
        row.QuerySelector("select.mn-roster-player")!.Change("5");

        cut.Find("li.mn-event input.mn-player").Change("Someone else");
        cut.Find("button.mn-save").Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/11/events")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        var e = body.RootElement.GetProperty("events").EnumerateArray().Single();
        e.GetProperty("player").GetString().ShouldBe("Someone else");
        (e.TryGetProperty("playerId", out var id) ? id.ValueKind : System.Text.Json.JsonValueKind.Null).ShouldBe(System.Text.Json.JsonValueKind.Null);
    }

    [Fact]
    public void Removing_the_last_row_and_saving_sends_an_empty_list()
    {
        Api.EventsListed = true;
        var cut = Loaded();
        foreach (var _ in Enumerable.Range(0, 2)) cut.Find("li.mn-event button").Click();

        cut.Find("button.mn-save").Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/11/events")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        body.RootElement.GetProperty("events").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public void In_english_the_page_matches_its_golden_file()
    {
        Api.EventsListed = true;
        Golden.Match("match-goals.en", Loaded().Markup);
    }

    [Fact]
    public void In_arabic_every_text_is_arabic_and_the_page_matches_its_golden_file() => InCulture("ar", () =>
    {
        Api.EventsListed = true;
        var cut = Loaded();

        cut.Find("section[data-match] h2").TextContent.ShouldContain("الأهلي");
        cut.Find("button.mn-save").TextContent.Trim().ShouldBe("حفظ");
        cut.Find("button.mn-add").TextContent.Trim().ShouldBe("إضافة حدث");
        cut.Find("select.mn-kind option").TextContent.ShouldBe("هدف");
        Golden.Match("match-goals.ar", cut.Markup);
    });
}

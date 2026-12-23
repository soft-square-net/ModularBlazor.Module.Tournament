using soft.square.net.Module.Tournament.Pages;

namespace soft.square.net.Module.Tournament.Tests;

/// <summary>The squads page against a fake API (bUnit): choose a team, tick roster players, save the whole squad. Golden/squads.{culture}.html hold its markup.</summary>
public sealed class SquadsPageTests : TournamentTestContext
{
    private IRenderedComponent<Squads> Loaded()
    {
        var cut = Render<Squads>(p => p.Add(x => x.Id, 8));
        cut.WaitForAssertion(() => cut.FindAll("select.mn-squad-team").Count.ShouldBe(1));
        return cut;
    }

    private IRenderedComponent<Squads> WithTeam()
    {
        var cut = Loaded();
        cut.Find("select.mn-squad-team").Change("1");
        cut.WaitForAssertion(() => cut.FindAll("tr[data-player]").Count.ShouldBe(2));
        return cut;
    }

    [Fact]
    public void Choosing_a_team_lists_its_roster_with_the_squad_players_ticked()
    {
        var cut = WithTeam();

        Api.Calls.ShouldContain(("GET", "/api/tournament/teams/1/players"));
        Api.Calls.ShouldContain(("GET", "/api/tournament/tournaments/8/teams/1/squad"));
        var rows = cut.FindAll("tr[data-player]");
        rows[0].GetAttribute("data-player").ShouldBe("5");
        rows[0].QuerySelector("input.mn-in-squad")!.HasAttribute("checked").ShouldBeTrue();
        rows[1].QuerySelector("input.mn-in-squad")!.HasAttribute("checked").ShouldBeFalse();
        rows[1].QuerySelector("input.mn-squad-number")!.HasAttribute("disabled").ShouldBeTrue(); // a player outside the squad has no number
    }

    [Fact]
    public void Ticking_a_player_and_saving_sends_the_whole_squad()
    {
        var cut = WithTeam();
        var second = cut.FindAll("tr[data-player]")[1];
        second.QuerySelector("input.mn-in-squad")!.Change(true);
        cut.FindAll("tr[data-player]")[1].QuerySelector("input.mn-squad-number")!.Change("17");

        cut.Find("button.mn-save").Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/teams/1/squad")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        var players = body.RootElement.GetProperty("players").EnumerateArray().ToList();
        players.Select(p => p.GetProperty("playerId").GetInt32()).ShouldBe([5, 6]);
        players[1].GetProperty("shirtNumber").GetInt32().ShouldBe(17);
    }
    [Fact]
    public void In_english_the_page_matches_its_golden_file() => Golden.Match("squads.en", WithTeam().Markup);

    [Fact]
    public void In_arabic_every_text_is_arabic_and_the_page_matches_its_golden_file() => InCulture("ar", () =>
    {
        var cut = WithTeam();

        cut.Find("button.mn-save").TextContent.Trim().ShouldBe("حفظ");
        cut.Find("th").TextContent.ShouldBe("في التشكيلة");
        Golden.Match("squads.ar", cut.Markup);
    });
}

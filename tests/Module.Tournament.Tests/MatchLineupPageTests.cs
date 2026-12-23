using soft.square.net.Module.Tournament.Pages;

namespace soft.square.net.Module.Tournament.Tests;

/// <summary>The line-up page of a match against a fake API (bUnit): what is listed, picking roles, the captain, saving.</summary>
public sealed class MatchLineupPageTests : TournamentTestContext
{
    private IRenderedComponent<MatchLineup> Loaded(int matchId = 11)
    {
        Api.Team4HasRoster = true;
        var cut = Render<MatchLineup>(p => p.Add(x => x.Id, 8).Add(x => x.MatchId, matchId));
        cut.WaitForAssertion(() => (cut.FindAll("section.mn-lineup").Count + cut.FindAll("p.mn-muted").Count).ShouldBeGreaterThan(1));
        return cut;
    }

    [Fact]
    public void Each_team_lists_its_squad_or_roster_with_the_saved_role_the_captain_the_counts_and_the_minutes()
    {
        var cut = Loaded();

        var sections = cut.FindAll("section.mn-lineup");
        sections.Count.ShouldBe(2);
        sections[0].GetAttribute("data-team").ShouldBe("1");
        sections[1].GetAttribute("data-team").ShouldBe("4");
        sections[0].QuerySelectorAll("tbody tr").Length.ShouldBe(1); // team 1 has a squad of one
        sections[1].QuerySelectorAll("tbody tr").Length.ShouldBe(2); // team 4 has no squad: its roster
        sections[0].QuerySelector(".mn-starters-count")!.TextContent.ShouldBe("Starters 1 of 11");
        sections[0].QuerySelector(".mn-bench-count")!.TextContent.ShouldBe("Bench 0 of 12");
        sections[0].QuerySelector("tr[data-player='5'] input.mn-captain")!.HasAttribute("checked").ShouldBeTrue();
        sections[0].QuerySelector("tr[data-player='5']")!.TextContent.ShouldContain("Played 90 min");
        sections[1].QuerySelector(".mn-starters-count")!.TextContent.ShouldBe("Starters 0 of 11");
    }

    [Fact]
    public void Picking_roles_and_a_captain_and_saving_sends_that_team_only_with_the_version_read()
    {
        var cut = Loaded();
        var away = cut.Find("section.mn-lineup[data-team='4']");
        away.QuerySelector("tr[data-player='6'] select.mn-role")!.Change("starter");
        away.QuerySelector("tr[data-player='5'] select.mn-role")!.Change("bench");
        cut.Find("section.mn-lineup[data-team='4'] tr[data-player='6'] input.mn-captain").Change(true);

        cut.Find("section.mn-lineup[data-team='4'] button.mn-save").Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/11/lineup/4")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        body.RootElement.GetProperty("version").GetInt32().ShouldBe(4);
        var starter = body.RootElement.GetProperty("starters").EnumerateArray().Single();
        (starter.GetProperty("playerId").GetInt32(), starter.GetProperty("captain").GetBoolean()).ShouldBe((6, true));
        body.RootElement.GetProperty("bench").EnumerateArray().Single().GetProperty("playerId").GetInt32().ShouldBe(5);
        body.RootElement.GetProperty("substitutions").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public void Clearing_sends_an_empty_lineup_and_a_substitution_row_can_be_added_and_removed()
    {
        var cut = Loaded();
        cut.Find("section.mn-lineup[data-team='1'] button.mn-add").Click();
        cut.FindAll("section.mn-lineup[data-team='1'] li.mn-event").Count.ShouldBe(1);
        cut.Find("section.mn-lineup[data-team='1'] li.mn-event button").Click();
        cut.FindAll("section.mn-lineup[data-team='1'] li.mn-event").Count.ShouldBe(0);

        cut.Find("section.mn-lineup[data-team='1'] button.mn-clear").Click();

        cut.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/tournament/tournaments/8/matches/11/lineup/1")));
        using var body = System.Text.Json.JsonDocument.Parse(Api.LastBody!);
        body.RootElement.GetProperty("starters").GetArrayLength().ShouldBe(0);
        body.RootElement.GetProperty("bench").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public void An_unknown_match_says_so_and_the_page_reads_in_arabic()
    {
        Loaded(999).Markup.ShouldContain("This match was not found.");
        InCulture("ar", () =>
        {
            var cut = Loaded();
            cut.Markup.ShouldContain("الأساسيون 1 من 11");
            cut.Markup.ShouldContain("الاحتياط 0 من 12");
            cut.Markup.ShouldContain("لعب 90 دقيقة");
            cut.Markup.ShouldContain("إضافة تبديل");
            cut.Markup.ShouldContain("مسح التشكيلة");
        });
    }
}

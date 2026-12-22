using soft.square.net.WebApi.Modules.Tournament.Core;
using soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.Core;

/// <summary>Result rules and knockout advancement over real stages.</summary>
public class ResultAndAdvancementTests
{
    private static readonly DateTimeOffset Now = TestClock.Start;

    private static List<Stage> Plan(int teams, FixtureOptions options) =>
        [.. FixtureGenerator.Generate(Enumerable.Range(1, teams).ToList(), options).Select(p => Stage.From(1, p))];

    private static Match Find(Stage stage, int number) => stage.Matches.Single(m => m.Number == number);

    private static void Play(Stage stage, int number, int home, int away, int? hp = null, int? ap = null)
    {
        var match = Find(stage, number);
        ResultRules.Validate(stage, match, SportProfile.Football, home, away, hp, ap).ShouldBeNull();
        match.RecordResult(home, away, hp, ap, Now);
    }

    private static void Advance(List<Stage> stages)
    {
        foreach (var (match, (h, a)) in Advancement.Resolve(stages, SportProfile.Football)) match.SetTeams(h, a);
    }

    [Fact]
    public void A_league_match_can_end_level_and_needs_no_penalties()
    {
        var stage = Plan(4, new FixtureOptions(FixtureFormats.League))[0];

        ResultRules.Validate(stage, Find(stage, 1), SportProfile.Football, 1, 1, null, null).ShouldBeNull();
        ResultRules.Validate(stage, Find(stage, 1), SportProfile.Football, 1, 1, 4, 3).ShouldNotBeNull();
    }

    [Fact]
    public void A_sport_without_draws_refuses_a_level_score()
    {
        var stage = Plan(4, new FixtureOptions(FixtureFormats.League))[0];

        ResultRules.Validate(stage, Find(stage, 1), SportProfile.Basketball, 80, 80, null, null).ShouldNotBeNull();
    }

    [Fact]
    public void Scores_must_be_sane()
    {
        var stage = Plan(4, new FixtureOptions(FixtureFormats.League))[0];

        ResultRules.Validate(stage, Find(stage, 1), SportProfile.Football, -1, 0, null, null).ShouldNotBeNull();
        ResultRules.Validate(stage, Find(stage, 1), SportProfile.Football, 1000, 0, null, null).ShouldNotBeNull();
        ResultRules.Validate(stage, Find(stage, 1), SportProfile.Football, 1, 0, 3, null).ShouldNotBeNull(); // one side only
    }

    [Fact]
    public void A_single_leg_knockout_match_needs_a_winner_so_a_level_score_needs_penalties()
    {
        var stage = Plan(4, new FixtureOptions(FixtureFormats.Knockout))[0];
        var match = Find(stage, 1);

        ResultRules.Validate(stage, match, SportProfile.Football, 1, 1, null, null).ShouldNotBeNull();
        ResultRules.Validate(stage, match, SportProfile.Football, 1, 1, 4, 3).ShouldBeNull();
        ResultRules.Validate(stage, match, SportProfile.Football, 1, 1, 3, 3).ShouldNotBeNull();
        ResultRules.Validate(stage, match, SportProfile.Football, 2, 1, 4, 3).ShouldNotBeNull(); // not level: no shoot-out
        ResultRules.Validate(stage, match, SportProfile.Basketball, 80, 80, null, null).ShouldNotBeNull();
    }

    [Fact]
    public void A_match_whose_teams_are_not_known_or_a_bye_has_no_result()
    {
        var stage = Plan(3, new FixtureOptions(FixtureFormats.Knockout))[0];

        ResultRules.Validate(stage, stage.Matches.Single(m => m.IsBye), SportProfile.Football, 1, 0, null, null).ShouldNotBeNull();
        ResultRules.Validate(stage, stage.Matches.Single(m => m.Round == 2), SportProfile.Football, 1, 0, null, null).ShouldBe("The teams of this match are not known yet.");
    }

    [Fact]
    public void Winners_move_into_the_next_round_and_the_champion_is_known()
    {
        var stages = Plan(4, new FixtureOptions(FixtureFormats.Knockout));
        var stage = stages[0];
        Play(stage, 1, 2, 0); // seed 1 beats seed 4
        Play(stage, 2, 0, 1); // seed 3 beats seed 2
        Advance(stages);

        var final = Find(stage, 3);
        (final.HomeTeamId, final.AwayTeamId).ShouldBe((1, 3));
        ResultRules.Validate(stage, final, SportProfile.Football, 1, 1, 5, 4).ShouldBeNull();
    }

    [Fact]
    public void A_shoot_out_decides_who_goes_through()
    {
        var stages = Plan(4, new FixtureOptions(FixtureFormats.Knockout));
        var stage = stages[0];
        Play(stage, 1, 1, 1, 3, 5); // away side (seed 4) wins on penalties
        Play(stage, 2, 1, 0);
        Advance(stages);

        Find(stage, 3).HomeTeamId.ShouldBe(4);
    }

    [Fact]
    public void Corrected_results_move_the_teams_and_unplayed_slots_empty_again()
    {
        var stages = Plan(4, new FixtureOptions(FixtureFormats.Knockout));
        var stage = stages[0];
        Play(stage, 1, 2, 0);
        Advance(stages);
        Find(stage, 3).HomeTeamId.ShouldBe(1);

        Find(stage, 1).ClearResult();
        Advance(stages);

        Find(stage, 3).HomeTeamId.ShouldBeNull();
    }

    [Fact]
    public void A_bye_advances_without_a_result()
    {
        var stages = Plan(3, new FixtureOptions(FixtureFormats.Knockout));
        var stage = stages[0];

        Advance(stages);

        var semi = stage.Matches.Single(m => m.Round == 2);
        semi.HomeTeamId.ShouldBe(1); // seed 1 had the bye
        semi.AwayTeamId.ShouldBeNull();
    }

    [Fact]
    public void Two_legs_use_the_aggregate_and_the_second_leg_needs_the_first()
    {
        var stages = Plan(4, new FixtureOptions(FixtureFormats.Knockout, Legs: 2));
        var stage = stages[0];
        var legTwo = stage.Matches.Single(m => m.Tie == 1 && m.Leg == 2);

        ResultRules.Validate(stage, legTwo, SportProfile.Football, 0, 0, null, null).ShouldBe("Record the first leg first.");

        var legOne = stage.Matches.Single(m => m.Tie == 1 && m.Leg == 1);
        legOne.RecordResult(2, 0, null, null, Now); // home (seed 1) leads 2-0
        ResultRules.Validate(stage, legOne, SportProfile.Football, 2, 0, null, null).ShouldBeNull();
        ResultRules.Validate(stage, legTwo, SportProfile.Football, 3, 1, null, null).ShouldNotBeNull(); // aggregate 3-3: level, needs penalties
        ResultRules.Validate(stage, legTwo, SportProfile.Football, 0, 0, null, null).ShouldBeNull();    // aggregate 2-0: seed 1 goes through
    }

    [Fact]
    public void A_level_aggregate_after_leg_two_goes_to_penalties()
    {
        var stages = Plan(4, new FixtureOptions(FixtureFormats.Knockout, Legs: 2));
        var stage = stages[0];
        stage.Matches.Single(m => m.Tie == 1 && m.Leg == 1).RecordResult(1, 0, null, null, Now); // seed 1 leads 1-0
        var legTwo = stage.Matches.Single(m => m.Tie == 1 && m.Leg == 2);

        ResultRules.Validate(stage, legTwo, SportProfile.Football, 1, 0, null, null).ShouldNotBeNull(); // aggregate 1-1, no penalties
        ResultRules.Validate(stage, legTwo, SportProfile.Football, 1, 0, 4, 2).ShouldBeNull();
        legTwo.RecordResult(1, 0, 4, 2, Now); // seed 4 (home in leg 2) wins the shoot-out
        stage.Matches.Single(m => m.Tie == 2 && m.Leg == 1).RecordResult(1, 0, null, null, Now);
        stage.Matches.Single(m => m.Tie == 2 && m.Leg == 2).RecordResult(0, 1, null, null, Now);
        Advance(stages);

        stage.Matches.Single(m => m.Round == 2).HomeTeamId.ShouldBe(4);
    }

    [Fact]
    public void Group_places_fill_the_knockout_once_a_group_is_finished()
    {
        var stages = Plan(8, new FixtureOptions(FixtureFormats.GroupsKnockout, GroupCount: 2, Advancing: 2));
        var groups = stages[0];
        var knockout = stages[1];
        Advance(stages);
        knockout.Matches.Where(m => m.Round == 1).ShouldAllBe(m => m.HomeTeamId == null && m.AwayTeamId == null);

        // Group A: the lowest team id wins every match.
        foreach (var match in groups.Matches.Where(m => m.Group == "A"))
        {
            var homeWins = match.HomeTeamId < match.AwayTeamId;
            match.RecordResult(homeWins ? 1 : 0, homeWins ? 0 : 1, null, null, Now);
        }
        Advance(stages);

        var groupA = groups.Matches.Where(m => m.Group == "A").SelectMany(m => new[] { m.HomeTeamId!.Value, m.AwayTeamId!.Value }).Distinct().Min();
        knockout.Matches.Single(m => m.HomeSource == "group:A:1").HomeTeamId.ShouldBe(groupA);
        knockout.Matches.Where(m => m.HomeSource == "group:B:1" || m.AwaySource == "group:B:1").ShouldAllBe(m => m.HomeTeamId == null || m.AwayTeamId == null);
    }

    [Fact]
    public void A_third_place_match_takes_the_two_semi_final_losers_and_is_played_before_the_final()
    {
        var stages = Plan(8, new FixtureOptions(FixtureFormats.Knockout, ThirdPlace: true));
        var stage = stages[0];
        var last = stage.Matches.Where(m => m.Round == stage.Matches.Max(x => x.Round)).OrderBy(m => m.Number).ToList();

        last.Count.ShouldBe(2);
        (last[0].HomeSource, last[0].AwaySource).ShouldBe(("loser:5", "loser:6"));
        (last[1].HomeSource, last[1].AwaySource).ShouldBe(("winner:5", "winner:6"));
        last[0].Tie.ShouldNotBe(last[1].Tie);

        // Quarter-finals: 1v8, 4v5, 2v7, 3v6 -> the higher seed wins; semi-finals 1v4 and 2v3.
        Play(stage, 1, 1, 0); Play(stage, 2, 1, 0); Play(stage, 3, 1, 0); Play(stage, 4, 1, 0); Advance(stages);
        Play(stage, 5, 2, 0); Play(stage, 6, 0, 1); Advance(stages);

        var semi1 = Find(stage, 5);
        var semi2 = Find(stage, 6);
        var third = last[0];
        var final = last[1];
        (final.HomeTeamId, final.AwayTeamId).ShouldBe((semi1.HomeTeamId, semi2.AwayTeamId));
        (third.HomeTeamId, third.AwayTeamId).ShouldBe((semi1.AwayTeamId, semi2.HomeTeamId));
    }

    [Fact]
    public void The_loser_of_a_two_leg_semi_final_is_decided_on_aggregate()
    {
        var stages = Plan(4, new FixtureOptions(FixtureFormats.Knockout, Legs: 2, ThirdPlace: true));
        var stage = stages[0];
        // Semi-final ties 1 (1 v 4: matches 1, 2) and 2 (2 v 3: matches 3, 4). Team 1 wins 2-0 on aggregate, team 3 wins 1-0.
        Play(stage, 1, 2, 0); Play(stage, 2, 0, 0);
        Play(stage, 3, 0, 1); Play(stage, 4, 0, 0);
        Advance(stages);

        var third = stage.Matches.Single(m => m.HomeSource == "loser:1");
        (third.HomeTeamId, third.AwayTeamId).ShouldBe((4, 2));
    }

    [Fact]
    public void A_third_place_match_is_refused_without_a_full_semi_final()
    {
        Should.Throw<FixtureException>(() => Plan(3, new FixtureOptions(FixtureFormats.Knockout, ThirdPlace: true)));
        Should.Throw<FixtureException>(() => Plan(2, new FixtureOptions(FixtureFormats.Knockout, ThirdPlace: true)));
        Plan(4, new FixtureOptions(FixtureFormats.Knockout, ThirdPlace: true))[0].Matches.Count.ShouldBe(4);
        Plan(5, new FixtureOptions(FixtureFormats.Knockout, ThirdPlace: true))[0].Matches.Count.ShouldBe(8);
    }

    [Fact]
    public void A_groups_knockout_stage_can_have_a_third_place_match_and_a_league_ignores_the_option()
    {
        var stages = Plan(8, new FixtureOptions(FixtureFormats.GroupsKnockout, GroupCount: 2, Advancing: 2, ThirdPlace: true));
        stages[1].Matches.Count(m => m.HomeSource?.StartsWith("loser:") == true).ShouldBe(1);
        Plan(4, new FixtureOptions(FixtureFormats.League, ThirdPlace: true))[0].Matches.ShouldNotContain(m => m.HomeSource != null);
    }

    [Fact]
    public void Away_goals_decide_a_level_aggregate_before_the_shoot_out()
    {
        var stages = Plan(4, new FixtureOptions(FixtureFormats.Knockout, Legs: 2, AwayGoals: true));
        var stage = stages[0];
        Play(stage, 1, 1, 1);   // team 1 v team 4
        Play(stage, 2, 2, 2);   // team 4 v team 1: 3-3 on aggregate, team 1 scored 2 away, team 4 one
        Advance(stages);

        stage.AwayGoals.ShouldBeTrue();
        var final = stage.Matches.Single(m => m.HomeSource == "winner:1" || m.AwaySource == "winner:1");
        new[] { final.HomeTeamId, final.AwayTeamId }.ShouldContain(1);
    }

    [Fact]
    public void Without_the_rule_a_level_aggregate_needs_the_shoot_out_even_with_away_goals_scored()
    {
        var stage = Plan(4, new FixtureOptions(FixtureFormats.Knockout, Legs: 2))[0];
        Play(stage, 1, 1, 1);

        ResultRules.Validate(stage, Find(stage, 2), SportProfile.Football, 2, 2, null, null).ShouldNotBeNull();
    }

    [Fact]
    public void With_the_rule_equal_away_goals_still_go_to_the_shoot_out()
    {
        var stage = Plan(4, new FixtureOptions(FixtureFormats.Knockout, Legs: 2, AwayGoals: true))[0];
        Play(stage, 1, 1, 1);

        ResultRules.Validate(stage, Find(stage, 2), SportProfile.Football, 1, 1, null, null).ShouldNotBeNull(); // 2-2, one away goal each
        ResultRules.Validate(stage, Find(stage, 2), SportProfile.Football, 1, 1, 4, 3).ShouldBeNull();
    }

    [Fact]
    public void The_away_goals_rule_needs_two_legs()
    {
        Should.Throw<FixtureException>(() => Plan(4, new FixtureOptions(FixtureFormats.Knockout, Legs: 1, AwayGoals: true)));
        Plan(4, new FixtureOptions(FixtureFormats.League, AwayGoals: true))[0].AwayGoals.ShouldBeFalse();
    }

    [Fact]
    public void Extra_time_is_for_a_knockout_match_that_decides_the_tie_in_a_sport_that_has_it()
    {
        var stages = Plan(4, new FixtureOptions(FixtureFormats.Knockout, Legs: 2));
        var stage = stages[0];
        var firstLeg = Find(stage, 1);
        var secondLeg = Find(stage, 2);
        Play(stage, 1, 0, 0);

        ResultRules.Validate(stage, firstLeg, SportProfile.Football, 1, 0, null, null, extraTime: true).ShouldNotBeNull();   // first leg: nothing to decide
        ResultRules.Validate(stage, secondLeg, SportProfile.Football, 1, 0, null, null, extraTime: true).ShouldBeNull();
        ResultRules.Validate(stage, secondLeg, SportProfile.Volleyball, 3, 0, null, null, extraTime: true).ShouldNotBeNull(); // no extra time in volleyball

        var league = Plan(4, new FixtureOptions(FixtureFormats.League))[0];
        ResultRules.Validate(league, Find(league, 1), SportProfile.Football, 1, 0, null, null, extraTime: true).ShouldNotBeNull();

        secondLeg.RecordResult(1, 0, null, null, Now, extraTime: true);
        secondLeg.ExtraTime.ShouldBeTrue();
        secondLeg.ClearResult();
        secondLeg.ExtraTime.ShouldBeFalse();
    }

    [Fact]
    public void A_live_score_needs_known_teams_and_no_result_and_never_counts_as_a_result()
    {
        var stages = Plan(4, new FixtureOptions(FixtureFormats.Knockout));
        var stage = stages[0];
        var match = Find(stage, 1);

        LiveRules.Validate(match, 1, 0, 23).ShouldBeNull();
        LiveRules.Validate(match, 1, null, null).ShouldNotBeNull();     // both or neither
        LiveRules.Validate(match, -1, 0, null).ShouldNotBeNull();
        LiveRules.Validate(match, 1, 0, 151).ShouldNotBeNull();
        LiveRules.Validate(Find(stage, 3), 1, 0, 10).ShouldNotBeNull(); // the final: teams unknown

        match.SetLive(1, 0, 23);
        match.IsLive.ShouldBeTrue();
        match.HasResult.ShouldBeFalse();

        match.RecordResult(2, 1, null, null, Now);
        match.IsLive.ShouldBeFalse();
        LiveRules.Validate(match, 2, 1, 90).ShouldNotBeNull();          // finished
        LiveRules.Validate(match, null, null, null).ShouldBeNull();     // ending is always fine
    }

    [Fact]
    public void Ending_a_live_display_clears_the_minute_and_taking_a_result_back_clears_live()
    {
        var match = Find(Plan(4, new FixtureOptions(FixtureFormats.League))[0], 1);
        match.SetLive(1, 1, 60);
        match.SetLive(null, null, 60);

        (match.IsLive, match.LiveMinute).ShouldBe((false, (int?)null));
    }
}

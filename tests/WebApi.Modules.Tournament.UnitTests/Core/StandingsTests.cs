using soft.square.net.WebApi.Modules.Tournament.Core;
using soft.square.net.WebApi.Modules.Tournament.Core.Standings;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.Core;

/// <summary>Tables and tie-breaks.</summary>
public class StandingsTests
{
    private static PlayedMatch M(int h, int a, int hs, int @as) => new(h, a, hs, @as);

    [Fact]
    public void Football_gives_three_one_zero_and_counts_goals()
    {
        var table = StandingsCalculator.Compute([1, 2, 3], [M(1, 2, 2, 0), M(2, 3, 1, 1), M(3, 1, 0, 0)], SportProfile.Football);

        table.Select(r => (r.TeamId, r.Points)).ShouldBe([(1, 4), (3, 2), (2, 1)]);
        var first = table[0];
        (first.Played, first.Won, first.Drawn, first.Lost, first.GoalsFor, first.GoalsAgainst, first.GoalDifference).ShouldBe((2, 1, 1, 0, 2, 0, 2));
        table.Select(r => r.Rank).ShouldBe([1, 2, 3]);
    }

    [Fact]
    public void A_team_with_no_matches_still_has_a_row()
    {
        var table = StandingsCalculator.Compute([1, 2, 3], [M(1, 2, 1, 0)], SportProfile.Football);

        table.Count.ShouldBe(3);
        table.Single(r => r.TeamId == 3).Played.ShouldBe(0);
    }

    [Fact]
    public void Level_on_points_the_head_to_head_comes_first()
    {
        // 1 and 2 both have 6 points; 2 has the better overall goal difference but 1 won the match between them.
        var matches = new[] { M(1, 2, 1, 0), M(2, 3, 5, 0), M(1, 3, 0, 1), M(3, 4, 0, 0), M(1, 4, 1, 0), M(2, 4, 3, 0) };

        var table = StandingsCalculator.Compute([1, 2, 3, 4], matches, SportProfile.Football);

        table.Select(r => r.TeamId).Take(2).ShouldBe([1, 2]);
        table[0].Points.ShouldBe(table[1].Points);
        table[1].GoalDifference.ShouldBeGreaterThan(table[0].GoalDifference);
    }

    [Fact]
    public void A_dead_heat_falls_back_to_overall_goal_difference_then_seed()
    {
        var table = StandingsCalculator.Compute([5, 6], [M(5, 6, 1, 1)], SportProfile.Football);

        table.Select(r => r.TeamId).ShouldBe([5, 6]); // identical: the seed order decides
    }

    [Fact]
    public void Basketball_has_no_draw_points_and_a_point_for_a_loss()
    {
        var table = StandingsCalculator.Compute([1, 2], [M(1, 2, 90, 80)], SportProfile.Basketball);

        table.Single(r => r.TeamId == 1).Points.ShouldBe(2);
        table.Single(r => r.TeamId == 2).Points.ShouldBe(1);
    }

    [Fact]
    public void Three_way_ties_use_only_the_matches_among_the_three()
    {
        // 1 beats 2, 2 beats 3, 3 beats 1, all 1-0: a perfect circle. Then a big win over 4 puts 3 ahead on overall goals.
        var matches = new[] { M(1, 2, 1, 0), M(2, 3, 1, 0), M(3, 1, 1, 0), M(1, 4, 1, 0), M(2, 4, 1, 0), M(3, 4, 9, 0) };

        var table = StandingsCalculator.Compute([1, 2, 3, 4], matches, SportProfile.Football);

        table.Select(r => r.TeamId).ShouldBe([3, 1, 2, 4]);
    }
}

using soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.Core;

/// <summary>The generators' rules, checked for every team count from 2 to 33 (odd and even, powers of two and not).</summary>
public class FixtureGeneratorTests
{
    private static List<int> Teams(int n) => Enumerable.Range(1, n).ToList();
    public static IEnumerable<object[]> Counts => Enumerable.Range(2, 32).Select(n => new object[] { n });

    private static IReadOnlyList<PlannedMatch> League(int n, int legs) =>
        FixtureGenerator.Generate(Teams(n), new FixtureOptions(FixtureFormats.League, legs)).Single().Matches;

    [Theory, MemberData(nameof(Counts))]
    public void In_a_league_everyone_plays_everyone_once_per_leg(int n)
    {
        var matches = League(n, 1);

        matches.Count.ShouldBe(n * (n - 1) / 2);
        var pairs = matches.Select(m => (Math.Min(m.HomeTeamId!.Value, m.AwayTeamId!.Value), Math.Max(m.HomeTeamId.Value, m.AwayTeamId.Value))).ToList();
        pairs.Distinct().Count().ShouldBe(pairs.Count);
        matches.SelectMany(m => new[] { m.HomeTeamId!.Value, m.AwayTeamId!.Value }).GroupBy(t => t).ShouldAllBe(g => g.Count() == n - 1);
    }

    [Theory, MemberData(nameof(Counts))]
    public void Nobody_plays_twice_in_a_round_and_the_rounds_are_tight(int n)
    {
        var matches = League(n, 2);

        foreach (var round in matches.GroupBy(m => m.Round))
        {
            var teams = round.SelectMany(m => new[] { m.HomeTeamId!.Value, m.AwayTeamId!.Value }).ToList();
            teams.Distinct().Count().ShouldBe(teams.Count);
        }
        matches.Max(m => m.Round).ShouldBe((n % 2 == 0 ? n - 1 : n) * 2);
    }

    [Theory, MemberData(nameof(Counts))]
    public void Two_legs_play_each_pairing_home_and_away(int n)
    {
        var matches = League(n, 2);

        matches.Count.ShouldBe(n * (n - 1));
        matches.Select(m => (m.HomeTeamId, m.AwayTeamId)).Distinct().Count().ShouldBe(matches.Count);
        matches.Where(m => m.Leg == 1).Select(m => (m.AwayTeamId, m.HomeTeamId)).ToHashSet()
            .SetEquals(matches.Where(m => m.Leg == 2).Select(m => (m.HomeTeamId, m.AwayTeamId))).ShouldBeTrue();
    }

    [Theory, MemberData(nameof(Counts))]
    public void Home_and_away_stay_balanced(int n)
    {
        var matches = League(n, 1);

        foreach (var team in Teams(n))
        {
            var home = matches.Count(m => m.HomeTeamId == team);
            var away = matches.Count(m => m.AwayTeamId == team);
            Math.Abs(home - away).ShouldBeLessThanOrEqualTo(2);
        }
    }

    [Theory]
    [InlineData(4, new[] { 1, 4, 2, 3 })]
    [InlineData(8, new[] { 1, 8, 4, 5, 2, 7, 3, 6 })]
    public void The_bracket_order_is_the_standard_one(int size, int[] expected) =>
        FixtureGenerator.SeedOrder(size).ShouldBe(expected);

    [Theory, MemberData(nameof(Counts))]
    public void A_knockout_has_one_champion_and_byes_for_the_top_seeds(int n)
    {
        var stage = FixtureGenerator.Generate(Teams(n), new FixtureOptions(FixtureFormats.Knockout)).Single();
        var size = 1; while (size < n) size *= 2;

        stage.Rounds.ShouldBe((int)Math.Log2(size));
        stage.Matches.Count(m => m.Round == stage.Rounds).ShouldBe(1);
        stage.Matches.Count(m => !m.IsBye).ShouldBe(n - 1); // every real match knocks one team out
        stage.Matches.Count(m => m.IsBye).ShouldBe(size - n);
        stage.Matches.Where(m => m.IsBye).ShouldAllBe(m => m.HomeTeamId <= size - n); // the best seeds rest
        stage.Matches.Where(m => m.Round == 1).SelectMany(m => new[] { m.HomeTeamId, m.AwayTeamId }).Where(t => t is not null)
            .OrderBy(t => t).ShouldBe(Teams(n).Cast<int?>());
    }

    [Fact]
    public void Seeds_one_and_two_can_only_meet_in_the_final()
    {
        var stage = FixtureGenerator.Generate(Teams(16), new FixtureOptions(FixtureFormats.Knockout)).Single();

        var firstRound = stage.Matches.Where(m => m.Round == 1).ToList();
        firstRound.ShouldNotContain(m => (m.HomeTeamId == 1 && m.AwayTeamId == 2) || (m.HomeTeamId == 2 && m.AwayTeamId == 1));
        // Seed 1 and seed 2 are in different halves of the bracket: their first-round ties are in different halves.
        var tie1 = firstRound.Single(m => m.HomeTeamId == 1).Tie;
        var tie2 = firstRound.Single(m => m.HomeTeamId == 2).Tie;
        (tie1 <= 4).ShouldNotBe(tie2 <= 4);
    }

    [Fact]
    public void Later_rounds_point_at_earlier_ties()
    {
        var stage = FixtureGenerator.Generate(Teams(8), new FixtureOptions(FixtureFormats.Knockout)).Single();

        var round2 = stage.Matches.Where(m => m.Round == 2).ToList();
        round2.Select(m => (m.HomeSource, m.AwaySource)).ShouldBe([("winner:1", "winner:2"), ("winner:3", "winner:4")]);
        round2.ShouldAllBe(m => m.HomeTeamId == null && m.AwayTeamId == null);
        stage.Matches.Single(m => m.Round == 3).HomeSource.ShouldBe("winner:5");
    }

    [Fact]
    public void Two_legged_ties_have_a_second_match_with_sides_swapped_and_a_single_final()
    {
        var stage = FixtureGenerator.Generate(Teams(8), new FixtureOptions(FixtureFormats.Knockout, Legs: 2)).Single();

        stage.Matches.Count.ShouldBe(4 * 2 + 2 * 2 + 1);
        var first = stage.Matches.Where(m => m.Tie == 1).OrderBy(m => m.Leg).ToList();
        first.Select(m => m.Leg).ShouldBe([1, 2]);
        (first[1].HomeTeamId, first[1].AwayTeamId).ShouldBe((first[0].AwayTeamId, first[0].HomeTeamId));
        stage.Matches.Single(m => m.Round == 3).Leg.ShouldBe(1);
        stage.Matches.Select(m => m.Number).ShouldBe(Enumerable.Range(1, stage.Matches.Count));
    }

    [Fact]
    public void Two_teams_play_one_final()
    {
        var stage = FixtureGenerator.Generate(Teams(2), new FixtureOptions(FixtureFormats.Knockout, Legs: 2)).Single();

        stage.Matches.Count.ShouldBe(1);
        stage.Rounds.ShouldBe(1);
    }

    [Theory]
    [InlineData(8, 2, 2)]
    [InlineData(12, 4, 2)]
    [InlineData(11, 3, 1)]
    [InlineData(16, 4, 1)]
    public void Groups_play_round_robins_and_the_best_go_through(int n, int groups, int advancing)
    {
        var stages = FixtureGenerator.Generate(Teams(n), new FixtureOptions(FixtureFormats.GroupsKnockout, GroupCount: groups, Advancing: advancing));

        stages.Count.ShouldBe(2);
        var groupMatches = stages[0].Matches;
        groupMatches.Select(m => m.Group).Distinct().Count().ShouldBe(groups);
        foreach (var g in groupMatches.GroupBy(m => m.Group))
        {
            var teams = g.SelectMany(m => new[] { m.HomeTeamId!.Value, m.AwayTeamId!.Value }).Distinct().Count();
            g.Count().ShouldBe(teams * (teams - 1) / 2);
        }
        groupMatches.SelectMany(m => new[] { m.HomeTeamId!.Value, m.AwayTeamId!.Value }).Distinct().Count().ShouldBe(n);
        groupMatches.Select(m => m.Number).ShouldBe(Enumerable.Range(1, groupMatches.Count));

        var qualifiers = groups * advancing;
        var knockout = stages[1];
        knockout.Matches.Count(m => !m.IsBye).ShouldBe(qualifiers - 1);
        knockout.Matches.Where(m => m.Round == 1).SelectMany(m => new[] { m.HomeSource, m.AwaySource }).Where(s => s is not null)
            .Distinct().Count().ShouldBe(qualifiers);
    }

    [Fact]
    public void Group_winners_do_not_meet_their_own_group_in_the_first_round()
    {
        var stages = FixtureGenerator.Generate(Teams(16), new FixtureOptions(FixtureFormats.GroupsKnockout, GroupCount: 4, Advancing: 2));

        foreach (var m in stages[1].Matches.Where(m => m.Round == 1))
            m.HomeSource!.Split(':')[1].ShouldNotBe(m.AwaySource!.Split(':')[1]);
    }

    [Fact]
    public void Groups_are_drawn_in_a_snake_so_the_top_seeds_are_apart()
    {
        var stages = FixtureGenerator.Generate(Teams(8), new FixtureOptions(FixtureFormats.GroupsKnockout, GroupCount: 2, Advancing: 2));

        var groupOf = stages[0].Matches.SelectMany(m => new[] { (m.HomeTeamId!.Value, m.Group), (m.AwayTeamId!.Value, m.Group) }).Distinct().ToDictionary(x => x.Item1, x => x.Group);
        groupOf[1].ShouldNotBe(groupOf[2]);
        groupOf[2].ShouldBe(groupOf[3]); // snake: A B / B A
    }

    [Fact]
    public void A_shuffle_seed_gives_the_same_order_every_time_and_keeps_every_team()
    {
        var a = FixtureGenerator.Shuffle(Teams(12), 42);
        var b = FixtureGenerator.Shuffle(Teams(12), 42);

        a.ShouldBe(b);
        a.Order().ShouldBe(Teams(12));
        a.ShouldNotBe(Teams(12));
    }

    [Fact]
    public void Bad_requests_are_refused()
    {
        Should.Throw<FixtureException>(() => FixtureGenerator.Generate([1], new FixtureOptions(FixtureFormats.League)));
        Should.Throw<FixtureException>(() => FixtureGenerator.Generate([1, 1], new FixtureOptions(FixtureFormats.League)));
        Should.Throw<FixtureException>(() => FixtureGenerator.Generate(Teams(4), new FixtureOptions(FixtureFormats.League, Legs: 3)));
        Should.Throw<FixtureException>(() => FixtureGenerator.Generate(Teams(4), new FixtureOptions("swiss")));
        Should.Throw<FixtureException>(() => FixtureGenerator.Generate(Teams(5), new FixtureOptions(FixtureFormats.GroupsKnockout, GroupCount: 2, Advancing: 2)));
        Should.Throw<FixtureException>(() => FixtureGenerator.Generate(Teams(4), new FixtureOptions(FixtureFormats.GroupsKnockout, GroupCount: 1)));
    }

    [Fact]
    public void Group_names_run_a_to_z_then_aa()
    {
        FixtureGenerator.GroupName(0).ShouldBe("A");
        FixtureGenerator.GroupName(25).ShouldBe("Z");
        FixtureGenerator.GroupName(26).ShouldBe("AA");
    }
}

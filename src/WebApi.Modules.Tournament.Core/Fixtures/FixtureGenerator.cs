namespace soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;

/// <summary>The competition formats the generator knows.</summary>
public static class FixtureFormats
{
    /// <summary>Everyone plays everyone, once per leg (legs 1 = single round robin, 2 = home and away).</summary>
    public const string League = "league";
    /// <summary>Single elimination with byes for the top seeds; a tie has one or two legs.</summary>
    public const string Knockout = "knockout";
    /// <summary>Groups of round robins, then a knockout of the best of each group.</summary>
    public const string GroupsKnockout = "groups-knockout";

    public static IReadOnlyList<string> All { get; } = [League, Knockout, GroupsKnockout];
}

/// <summary>What the user asks for. Teams are given in seed order; <see cref="ShuffleSeed"/> shuffles them first (the same number gives the same order).</summary>
/// <param name="Format">One of <see cref="FixtureFormats"/>.</param>
/// <param name="Legs">1 or 2: legs of a round-robin pairing, or of a knockout tie (the final is always one leg).</param>
/// <param name="GroupCount">Groups for <see cref="FixtureFormats.GroupsKnockout"/> (at least 2).</param>
/// <param name="Advancing">Teams that go on from each group (at least 1).</param>
/// <param name="AwayGoals">In a two-leg knockout tie, a level aggregate is decided by the goals each side scored away from home, before the shoot-out.</param>
/// <param name="ThirdPlace">A knockout also plays a match between the two losing semi-finalists (sources <c>loser:{tie}</c>), before the final.</param>
public sealed record FixtureOptions(string Format, int Legs = 1, int GroupCount = 2, int Advancing = 2, int? ShuffleSeed = null, bool ThirdPlace = false, bool AwayGoals = false);

/// <summary>One planned match. A team is a known id or, for a later knockout round, a <c>source</c> such as <c>winner:3</c> (the winner of tie 3) or <c>group:A:1</c> (first of group A).</summary>
public sealed record PlannedMatch(int Round, int Number, int Tie, int Leg, string? Group, int? HomeTeamId, int? AwayTeamId,
    string? HomeSource, string? AwaySource, bool IsBye);

/// <summary>One planned stage: its kind, and its matches in play order.</summary>
public sealed record PlannedStage(string Kind, int Order, int Legs, int Rounds, IReadOnlyList<PlannedMatch> Matches, bool AwayGoals = false);

/// <summary>Why a request can't be planned.</summary>
public sealed class FixtureException(string message) : Exception(message);

/// <summary>
/// Pure fixture generators: teams in, planned stages out, no database. Every rule here is covered by property tests
/// (everyone plays everyone, nobody plays twice in a round, seeds 1 and 2 meet only in the final).
/// </summary>
public static class FixtureGenerator
{
    public const int MaxTeams = 128;

    public static IReadOnlyList<PlannedStage> Generate(IReadOnlyList<int> teams, FixtureOptions options)
    {
        if (teams.Count < 2) throw new FixtureException("At least 2 teams are needed.");
        if (teams.Count > MaxTeams) throw new FixtureException($"At most {MaxTeams} teams are supported.");
        if (teams.Distinct().Count() != teams.Count) throw new FixtureException("A team appears twice.");
        if (options.Legs is < 1 or > 2) throw new FixtureException("Legs are 1 or 2.");
        if (options.AwayGoals && options.Format != FixtureFormats.League && options.Legs != 2) throw new FixtureException("The away-goals rule needs two legs.");

        var seeded = options.ShuffleSeed is int seed ? Shuffle(teams, seed) : [.. teams];
        return options.Format switch
        {
            FixtureFormats.League => [RoundRobin(seeded, options.Legs, order: 1, group: null, kind: FixtureFormats.League)],
            FixtureFormats.Knockout => [Knockout(seeded.Select(t => (int?)t).ToList(), options.Legs, order: 1, thirdPlace: options.ThirdPlace, awayGoals: options.AwayGoals)],
            FixtureFormats.GroupsKnockout => GroupsThenKnockout(seeded, options),
            _ => throw new FixtureException($"Unknown format '{options.Format}'."),
        };
    }

    /// <summary>Fisher-Yates with a seeded generator: the same seed always gives the same order.</summary>
    public static List<int> Shuffle(IReadOnlyList<int> teams, int seed)
    {
        var list = new List<int>(teams);
        var random = new Random(seed);
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    /// <summary>
    /// The circle method: n teams (a bye is added when n is odd) play n-1 rounds, each team once per round. Home and away
    /// alternate by round so nobody has long runs. With two legs the second half repeats the pairings, sides swapped.
    /// </summary>
    internal static PlannedStage RoundRobin(IReadOnlyList<int> teams, int legs, int order, string? group, string kind, int firstNumber = 1)
    {
        var ring = teams.Select(t => (int?)t).ToList();
        if (ring.Count % 2 == 1) ring.Add(null); // the bye
        var n = ring.Count;
        var rounds = n - 1;
        var matches = new List<PlannedMatch>();
        var number = firstNumber;
        for (var leg = 1; leg <= legs; leg++)
        {
            var current = new List<int?>(ring);
            for (var r = 0; r < rounds; r++)
            {
                for (var i = 0; i < n / 2; i++)
                {
                    var a = current[i];
                    var b = current[n - 1 - i];
                    if (a is null || b is null) continue; // resting this round
                    var swap = i == 0 ? r % 2 == 1 : i % 2 == 1; // balance home and away within the leg (never more than 2 apart)
                    if (leg == 2) swap = !swap;
                    var (home, away) = swap ? (b, a) : (a, b);
                    var round = (leg - 1) * rounds + r + 1;
                    matches.Add(new PlannedMatch(round, number, number, leg, group, home, away, null, null, false));
                    number++;
                }
                // Keep the first team fixed and rotate the rest.
                var last = current[^1];
                current.RemoveAt(current.Count - 1);
                current.Insert(1, last);
            }
        }
        return new PlannedStage(kind, order, legs, rounds * legs, matches);
    }

    /// <summary>
    /// A single-elimination bracket for the given seeds (seed 1 first; a null entry is a source not yet known and needs a
    /// label, see the overload). Byes go to the best seeds. Later rounds point at the winners of earlier ties.
    /// </summary>
    internal static PlannedStage Knockout(IReadOnlyList<int?> seeds, int legs, int order, IReadOnlyList<string>? labels = null, bool thirdPlace = false, bool awayGoals = false)
    {
        var n = seeds.Count;
        var size = 1;
        while (size < n) size *= 2;
        // The semi-finals need two real ties each: with 3 teams one semi-final is a bye and has no loser.
        if (thirdPlace && (size < 4 || n == 3)) throw new FixtureException("A third-place match needs at least 4 teams in the knockout.");
        var order1 = SeedOrder(size);
        var matches = new List<PlannedMatch>();
        var number = 1;
        var tie = 1;
        var rounds = (int)Math.Log2(size);

        // Round 1: pairs of seed positions; a position above n is empty, so its partner has a bye.
        var previous = new List<int>(); // tie numbers of the last round, in bracket order
        for (var i = 0; i < size; i += 2)
        {
            var s1 = order1[i];
            var s2 = order1[i + 1];
            var home = s1 <= n ? SeedRef(seeds, labels, s1) : default;
            var away = s2 <= n ? SeedRef(seeds, labels, s2) : default;
            var bye = s2 > n; // the higher seed always has the lower number, so only the second can be missing
            matches.Add(new PlannedMatch(1, number++, tie, 1, null, home.Team, bye ? null : away.Team, home.Source, bye ? null : away.Source, bye));
            if (!bye && legs == 2 && rounds > 1)
                matches.Add(new PlannedMatch(1, number++, tie, 2, null, bye ? null : away.Team, home.Team, bye ? null : away.Source, home.Source, false));
            previous.Add(tie++);
        }

        for (var round = 2; round <= rounds; round++)
        {
            var next = new List<int>();
            var isFinal = round == rounds;
            var tieLegs = isFinal ? 1 : legs; // the final is one match
            if (isFinal && thirdPlace)
            {
                // Played before the final: the losers of the two semi-finals, one match.
                matches.Add(new PlannedMatch(round, number++, tie, 1, null, null, null, $"loser:{previous[0]}", $"loser:{previous[1]}", false));
                tie++;
            }
            for (var i = 0; i < previous.Count; i += 2)
            {
                var home = $"winner:{previous[i]}";
                var away = $"winner:{previous[i + 1]}";
                matches.Add(new PlannedMatch(round, number++, tie, 1, null, null, null, home, away, false));
                if (tieLegs == 2) matches.Add(new PlannedMatch(round, number++, tie, 2, null, null, null, away, home, false));
                next.Add(tie++);
            }
            previous = next;
        }
        return new PlannedStage(FixtureFormats.Knockout, order, legs, rounds, matches, awayGoals && legs == 2);
    }

    private static (int? Team, string? Source) SeedRef(IReadOnlyList<int?> seeds, IReadOnlyList<string>? labels, int seed) =>
        labels is not null ? (null, labels[seed - 1]) : (seeds[seed - 1], null);

    /// <summary>
    /// The bracket order of seeds: <c>[1, 4, 2, 3]</c> for 4, <c>[1, 8, 4, 5, 2, 7, 3, 6]</c> for 8. Neighbours play each
    /// other, and seeds 1 and 2 are on opposite halves so they can only meet in the final.
    /// </summary>
    public static IReadOnlyList<int> SeedOrder(int size)
    {
        var order = new List<int> { 1 };
        while (order.Count < size)
        {
            var total = order.Count * 2 + 1;
            order = [.. order.SelectMany(s => new[] { s, total - s })];
        }
        return order;
    }

    private static IReadOnlyList<PlannedStage> GroupsThenKnockout(IReadOnlyList<int> teams, FixtureOptions options)
    {
        var groups = options.GroupCount;
        if (groups < 2) throw new FixtureException("A group stage needs at least 2 groups.");
        if (options.Advancing < 1) throw new FixtureException("At least 1 team advances from each group.");
        if (teams.Count < groups * 2) throw new FixtureException("Every group needs at least 2 teams.");
        if (options.Advancing * groups < 2) throw new FixtureException("At least 2 teams must go through.");

        // Snake draw: seed 1 to A, 2 to B, ..., then back: so the groups are balanced.
        var members = Enumerable.Range(0, groups).Select(_ => new List<int>()).ToList();
        for (var i = 0; i < teams.Count; i++)
        {
            var row = i / groups;
            var col = i % groups;
            members[row % 2 == 0 ? col : groups - 1 - col].Add(teams[i]);
        }
        if (members.Any(g => g.Count <= options.Advancing))
            throw new FixtureException("Every group must have more teams than advance from it.");

        var matches = new List<PlannedMatch>();
        var number = 1;
        var rounds = 0;
        for (var g = 0; g < groups; g++)
        {
            var name = GroupName(g);
            var stage = RoundRobin(members[g], options.Legs, 1, name, FixtureFormats.GroupsKnockout, number);
            matches.AddRange(stage.Matches);
            number += stage.Matches.Count;
            rounds = Math.Max(rounds, stage.Rounds);
        }
        var groupStage = new PlannedStage(FixtureFormats.GroupsKnockout, 1, options.Legs, rounds, matches);

        // Rank-major seeding (A1, B1, ..., A2, B2, ...): the winners meet runners-up of another group first.
        var labels = new List<string>();
        for (var rank = 1; rank <= options.Advancing; rank++)
            for (var g = 0; g < groups; g++) labels.Add($"group:{GroupName(g)}:{rank}");
        var knockout = Knockout(new int?[labels.Count], options.Legs, 2, labels, options.ThirdPlace, options.AwayGoals);
        return [groupStage, knockout];
    }

    /// <summary>A, B, ..., Z, then AA, AB, ...</summary>
    public static string GroupName(int index) => index < 26 ? ((char)('A' + index)).ToString() : GroupName(index / 26 - 1) + GroupName(index % 26);
}

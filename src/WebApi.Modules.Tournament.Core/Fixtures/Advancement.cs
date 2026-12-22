using soft.square.net.WebApi.Modules.Tournament.Core.Standings;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;

/// <summary>
/// Works out who plays the knockout matches whose sides are still a source (<c>winner:3</c>, <c>group:A:1</c>) from the
/// results so far. Pure: it returns the sides each such match should have and changes nothing, so the caller can refuse a
/// correction that would move a team out of a match that was already played.
/// </summary>
public static class Advancement
{
    public static Dictionary<Match, (int? Home, int? Away)> Resolve(IReadOnlyList<Stage> stages, SportProfile sport)
    {
        var result = new Dictionary<Match, (int? Home, int? Away)>();
        var groupStages = stages.Where(s => !s.IsKnockout).ToList();

        foreach (var stage in stages.Where(s => s.IsKnockout))
        {
            var winners = new Dictionary<int, int?>(); // tie -> winning team
            var losers = new Dictionary<int, int?>();  // tie -> losing team (for the third-place match)
            var sides = new Dictionary<Match, (int? Home, int? Away)>();
            foreach (var round in stage.Matches.GroupBy(m => m.Round).OrderBy(g => g.Key))
            {
                foreach (var match in round)
                {
                    var home = match.HomeSource is null ? match.HomeTeamId : Source(match.HomeSource, winners, losers, groupStages, sport);
                    var away = match.AwaySource is null ? match.AwayTeamId : Source(match.AwaySource, winners, losers, groupStages, sport);
                    sides[match] = (home, away);
                    if (match.HomeSource is not null || match.AwaySource is not null) result[match] = (home, away);
                }
                foreach (var tie in round.GroupBy(m => m.Tie))
                {
                    var winner = Winner([.. tie.OrderBy(m => m.Leg)], sides, stage.AwayGoals);
                    winners[tie.Key] = winner;
                    losers[tie.Key] = winner is null ? null : Other(tie.OrderBy(m => m.Leg).First(), sides, winner.Value);
                }
            }
        }
        return result;
    }

    private static int? Source(string source, Dictionary<int, int?> winners, Dictionary<int, int?> losers, List<Stage> groupStages, SportProfile sport)
    {
        var parts = source.Split(':');
        if (parts is ["winner", var tie] && int.TryParse(tie, out var t)) return winners.GetValueOrDefault(t);
        if (parts is ["loser", var lost] && int.TryParse(lost, out var l)) return losers.GetValueOrDefault(l);
        if (parts is ["group", var group, var place] && int.TryParse(place, out var rank))
        {
            foreach (var stage in groupStages)
            {
                var matches = stage.Matches.Where(m => m.Group == group).ToList();
                if (matches.Count == 0 || matches.Any(m => !m.HasResult)) continue; // the group isn't finished
                var teams = matches.SelectMany(m => new[] { m.HomeTeamId!.Value, m.AwayTeamId!.Value }).Distinct().OrderBy(x => x).ToList();
                var table = StandingsCalculator.Compute(teams, matches.Select(m => new PlayedMatch(m.HomeTeamId!.Value, m.AwayTeamId!.Value, m.HomeScore!.Value, m.AwayScore!.Value)), sport);
                return rank <= table.Count ? table[rank - 1].TeamId : null;
            }
        }
        return null;
    }

    /// <summary>The other side of a decided tie (a bye has none).</summary>
    private static int? Other(Match first, Dictionary<Match, (int? Home, int? Away)> sides, int winner)
    {
        if (first.IsBye) return null;
        var (a, b) = sides[first];
        return winner == a ? b : a;
    }

    /// <summary>The team that wins a tie: the bye's team, the better of the score or aggregate, or the shoot-out. Null while undecided.</summary>
    private static int? Winner(List<Match> legs, Dictionary<Match, (int? Home, int? Away)> sides, bool awayGoals)
    {
        var first = legs[0];
        if (first.IsBye) return sides[first].Home;
        if (legs.Any(m => !m.HasResult)) return null;
        var (a, b) = sides[first];
        if (a is null || b is null) return null;

        var aGoals = first.HomeScore!.Value;
        var bGoals = first.AwayScore!.Value;
        var last = first;
        if (legs.Count == 2)
        {
            last = legs[1];
            aGoals += last.AwayScore!.Value;
            bGoals += last.HomeScore!.Value;
        }
        if (aGoals != bGoals) return aGoals > bGoals ? a : b;
        if (awayGoals && legs.Count == 2)
        {
            // a was away in the second leg, b in the first.
            var aAway = last.AwayScore!.Value;
            var bAway = first.AwayScore!.Value;
            if (aAway != bAway) return aAway > bAway ? a : b;
        }
        if (last.HomePenalties is null || last.AwayPenalties is null) return null;
        var lastSides = sides[last];
        return last.HomePenalties > last.AwayPenalties ? lastSides.Home : lastSides.Away;
    }
}

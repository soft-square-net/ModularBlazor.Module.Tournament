namespace soft.square.net.WebApi.Modules.Tournament.Core.Standings;

/// <summary>One result between two teams, the home side first.</summary>
public readonly record struct PlayedMatch(int HomeTeamId, int AwayTeamId, int HomeScore, int AwayScore);

/// <summary>One line of a table.</summary>
public sealed record StandingRow(int Rank, int TeamId, int Played, int Won, int Drawn, int Lost, int GoalsFor, int GoalsAgainst, int Points)
{
    public int GoalDifference => GoalsFor - GoalsAgainst;
}

/// <summary>
/// A league table from results, with the sport's points. Teams level on points are separated by their matches against
/// each other (points, goal difference, goals), then by the whole table (goal difference, goals scored), and last by
/// the order the teams were given (the seed), so a table never depends on chance.
/// </summary>
public static class StandingsCalculator
{
    public static IReadOnlyList<StandingRow> Compute(IReadOnlyList<int> teams, IEnumerable<PlayedMatch> matches, SportProfile sport)
    {
        var played = matches.ToList();
        var all = Totals(teams, played, sport);
        var seed = teams.Select((t, i) => (t, i)).ToDictionary(x => x.t, x => x.i);

        var ordered = new List<StandingRow>();
        foreach (var tier in all.GroupBy(r => r.Points).OrderByDescending(g => g.Key))
        {
            var tied = tier.ToList();
            if (tied.Count == 1) { ordered.AddRange(tied); continue; }

            // Head to head: only the matches among the tied teams.
            var ids = tied.Select(r => r.TeamId).ToHashSet();
            var mini = Totals([.. ids], played.Where(m => ids.Contains(m.HomeTeamId) && ids.Contains(m.AwayTeamId)).ToList(), sport)
                .ToDictionary(r => r.TeamId);
            ordered.AddRange(tied
                .OrderByDescending(r => mini[r.TeamId].Points)
                .ThenByDescending(r => mini[r.TeamId].GoalDifference)
                .ThenByDescending(r => mini[r.TeamId].GoalsFor)
                .ThenByDescending(r => r.GoalDifference)
                .ThenByDescending(r => r.GoalsFor)
                .ThenBy(r => seed[r.TeamId]));
        }
        return [.. ordered.Select((r, i) => r with { Rank = i + 1 })];
    }

    private static List<StandingRow> Totals(IReadOnlyList<int> teams, IReadOnlyList<PlayedMatch> matches, SportProfile sport)
    {
        var rows = teams.ToDictionary(t => t, _ => new int[6]); // played, won, drawn, lost, for, against
        foreach (var m in matches)
        {
            Add(rows[m.HomeTeamId], m.HomeScore, m.AwayScore);
            Add(rows[m.AwayTeamId], m.AwayScore, m.HomeScore);
        }
        return [.. teams.Select(t =>
        {
            var r = rows[t];
            var points = r[1] * sport.WinPoints + r[2] * (sport.AllowsDraw ? sport.DrawPoints : 0) + r[3] * sport.LossPoints;
            return new StandingRow(0, t, r[0], r[1], r[2], r[3], r[4], r[5], points);
        })];

        static void Add(int[] row, int scored, int conceded)
        {
            row[0]++;
            row[4] += scored;
            row[5] += conceded;
            if (scored > conceded) row[1]++; else if (scored == conceded) row[2]++; else row[3]++;
        }
    }
}

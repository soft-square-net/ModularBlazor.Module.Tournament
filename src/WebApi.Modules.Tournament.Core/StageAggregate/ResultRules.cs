namespace soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;

/// <summary>
/// The rules a result must follow, as data in, message out (null = fine): sane scores; no draw in a sport that can't draw;
/// a level single-leg knockout match, or a level aggregate after the second leg, is decided on penalties (where the sport
/// has them); penalties only where they decide something.
/// </summary>
public static class ResultRules
{
    public const int MaxScore = 999;

    public static string? Validate(Stage stage, Match match, SportProfile sport, int home, int away, int? homePens, int? awayPens, bool extraTime = false)
    {
        if (match.IsBye) return "A bye has no result.";
        if (match.HomeTeamId is null || match.AwayTeamId is null) return "The teams of this match are not known yet.";
        if (home is < 0 or > MaxScore || away is < 0 or > MaxScore) return $"Scores are 0 to {MaxScore}.";
        if ((homePens is null) != (awayPens is null)) return "Enter the penalties of both teams, or neither.";
        var hasPens = homePens is not null;
        if (hasPens && (homePens < 0 || awayPens < 0 || homePens > MaxScore || awayPens > MaxScore)) return $"Penalties are 0 to {MaxScore}.";

        // Is this match the one that has to produce a winner, and is it level going into the shoot-out?
        var level = home == away;
        var decides = false;
        if (stage.IsKnockout)
        {
            var twoLegs = stage.Matches.Count(m => m.Tie == match.Tie) == 2;
            if (!twoLegs) { decides = true; }
            else if (match.Leg == 2)
            {
                var first = stage.Matches.Single(m => m.Tie == match.Tie && m.Leg == 1);
                if (!first.HasResult) return "Record the first leg first.";
                // The first leg's home side is this leg's away side.
                var aggregateHome = first.HomeScore!.Value + away;
                var aggregateAway = first.AwayScore!.Value + home;
                level = aggregateHome == aggregateAway;
                // Away goals: A (first leg's home side) scored `away` away from home here, B scored first.AwayScore in the first leg.
                if (level && stage.AwayGoals) level = away == first.AwayScore!.Value;
                decides = true;
            }
        }

        if (extraTime)
        {
            if (!sport.HasExtraTime) return "This sport has no extra time.";
            if (!decides) return "Extra time is only for a knockout match that decides the tie.";
        }
        if (!sport.AllowsDraw && home == away) return "This sport has no draws.";
        if (hasPens)
        {
            if (!sport.HasPenalties) return "This sport has no penalty shoot-outs.";
            if (!decides || !level) return "Penalties are only for a knockout tie that is level.";
            if (homePens == awayPens) return "A penalty shoot-out has a winner.";
            return null;
        }
        if (decides && level)
            return sport.HasPenalties ? "A level knockout tie needs the penalty shoot-out result." : "A knockout match cannot end level.";
        return null;
    }
}

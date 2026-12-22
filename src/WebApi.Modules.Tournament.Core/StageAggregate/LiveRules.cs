namespace soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;

/// <summary>The rules of a live score, as data in, message out (null = fine): both scores or neither; a match with both teams known and no result yet.</summary>
public static class LiveRules
{
    public static string? Validate(Match match, int? home, int? away, int? minute)
    {
        if (home is null && away is null) return null; // ends the live display; always allowed
        if ((home is null) != (away is null)) return "Enter the live score of both teams.";
        if (match.IsBye) return "A bye is not played.";
        if (match.HomeTeamId is null || match.AwayTeamId is null) return "The teams of this match are not known yet.";
        if (match.HasResult) return "The match is finished: correct its result instead.";
        if (home is < 0 or > ResultRules.MaxScore || away is < 0 or > ResultRules.MaxScore) return $"Scores are 0 to {ResultRules.MaxScore}.";
        if (minute is < 0 or > Match.MaxLiveMinute) return $"The minute is 0 to {Match.MaxLiveMinute}.";
        return null;
    }
}

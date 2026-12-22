using soft.square.net.WebApi.SharedKernel;

namespace soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;

/// <summary>The kinds of event a match records: goals (open play, penalty, own goal) and cards.</summary>
public static class MatchEventKinds
{
    public const string Goal = "goal";
    public const string Penalty = "penalty";
    public const string OwnGoal = "own-goal";
    public const string Yellow = "yellow";
    public const string Red = "red";

    public static IReadOnlyList<string> All { get; } = [Goal, Penalty, OwnGoal, Yellow, Red];

    public static bool IsGoal(string kind) => kind is Goal or Penalty or OwnGoal;
    public static bool IsCard(string kind) => kind is Yellow or Red;
}

/// <summary>
/// A goal or a card in one match. <see cref="TeamId"/> is the team of the player (so an own goal is the player's team, and
/// counts for the other side). Players are names as written (the module keeps no squads).
/// </summary>
public sealed class MatchEvent : ITenantOwned
{
    public const int MaxPlayerLength = 80;
    public const int MaxMinute = 150;
    public const int MaxPerMatch = 100;

    private MatchEvent() { } // EF Core

    public MatchEvent(string kind, int teamId, int minute, string player, string? assist)
    {
        Kind = kind;
        TeamId = teamId;
        Minute = minute;
        Player = player.Trim();
        Assist = string.IsNullOrWhiteSpace(assist) ? null : assist.Trim();
    }

    public int Id { get; private set; }
    public string TenantId { get; set; } = "";
    public int MatchId { get; private set; }
    public int TournamentId { get; private set; }
    public string Kind { get; private set; } = "";
    public int TeamId { get; private set; }
    public int Minute { get; private set; }
    public string Player { get; private set; } = "";
    public string? Assist { get; private set; }

    internal void Place(int tournamentId) => TournamentId = tournamentId;
}

/// <summary>The rules for the events of one match (null = fine, else a message): a finished match, known teams, sane values, and no more goals listed for a side than it scored.</summary>
public static class EventRules
{
    /// <summary>The side a goal counts for: the scorer's team, or the other team for an own goal.</summary>
    public static int? CreditedTo(Match match, string kind, int teamId) =>
        !MatchEventKinds.IsGoal(kind) ? null : kind == MatchEventKinds.OwnGoal ? (teamId == match.HomeTeamId ? match.AwayTeamId : match.HomeTeamId) : teamId;

    public static string? Validate(Match match, IReadOnlyList<MatchEvent> events)
    {
        if (events.Count > 0 && !match.HasResult) return "Record the result before listing goals and cards.";
        if (events.Count > MatchEvent.MaxPerMatch) return $"A match has at most {MatchEvent.MaxPerMatch} events.";
        foreach (var e in events)
        {
            if (!MatchEventKinds.All.Contains(e.Kind)) return $"Unknown event kind '{e.Kind}'.";
            if (e.TeamId != match.HomeTeamId && e.TeamId != match.AwayTeamId) return "An event belongs to one of the two teams of the match.";
            if (e.Minute is < 1 or > MatchEvent.MaxMinute) return $"The minute is 1 to {MatchEvent.MaxMinute}.";
            if (e.Player.Length is 0 or > MatchEvent.MaxPlayerLength) return $"The player's name is 1 to {MatchEvent.MaxPlayerLength} characters.";
            if (e.Assist is { Length: > MatchEvent.MaxPlayerLength }) return $"The assist's name is at most {MatchEvent.MaxPlayerLength} characters.";
            if (e.Assist is not null && e.Kind is not (MatchEventKinds.Goal))
                return "Only a goal in open play has an assist.";
            if (e.Assist is not null && string.Equals(e.Assist, e.Player, StringComparison.OrdinalIgnoreCase)) return "A player cannot assist their own goal.";
        }
        return GoalsExceed(match, events, match.HomeScore ?? 0, match.AwayScore ?? 0);
    }

    /// <summary>A message when the goals listed credit a side with more than <paramref name="home"/> / <paramref name="away"/>, else null.</summary>
    public static string? GoalsExceed(Match match, IEnumerable<MatchEvent> events, int home, int away)
    {
        var list = events.ToList();
        var homeGoals = list.Count(e => CreditedTo(match, e.Kind, e.TeamId) == match.HomeTeamId);
        var awayGoals = list.Count(e => CreditedTo(match, e.Kind, e.TeamId) == match.AwayTeamId);
        return homeGoals > home || awayGoals > away
            ? $"The goals listed ({homeGoals}–{awayGoals}) are more than the score ({home}–{away})."
            : null;
    }
}

using soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;
using soft.square.net.WebApi.SharedKernel;

namespace soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;

/// <summary>
/// One stage of a tournament (the league table, the group stage, the knockout) and its matches. Fixtures are planned by
/// <see cref="FixtureGenerator"/> and saved as a draft: matches carry teams, or a source for a later round.
/// </summary>
public sealed class Stage : AggregateRoot<int>, ITenantOwned
{
    private readonly List<Match> _matches = [];

    private Stage() { } // EF Core

    public string TenantId { get; set; } = "";
    public int TournamentId { get; private set; }
    public int Order { get; private set; }
    public string Kind { get; private set; } = "";
    public int Legs { get; private set; }
    public int Rounds { get; private set; }
    /// <summary>Two-leg knockout ties: a level aggregate goes to the goals scored away from home before the shoot-out.</summary>
    public bool AwayGoals { get; private set; }

    public IReadOnlyList<Match> Matches => _matches;

    /// <summary>Knockout stages decide ties (a winner moves on); league and group stages are tables.</summary>
    public bool IsKnockout => Kind == FixtureFormats.Knockout;

    public static Stage From(int tournamentId, PlannedStage plan)
    {
        var stage = new Stage { TournamentId = tournamentId, Order = plan.Order, Kind = plan.Kind, Legs = plan.Legs, Rounds = plan.Rounds, AwayGoals = plan.AwayGoals };
        stage._matches.AddRange(plan.Matches.Select(m => new Match(tournamentId, m)));
        return stage;
    }
}

/// <summary>One match. Teams are known ids, or null with a source ("winner:3", "group:A:1") until earlier matches decide them.</summary>
public sealed class Match : ITenantOwned
{
    private Match() { } // EF Core

    internal Match(int tournamentId, PlannedMatch plan)
    {
        TournamentId = tournamentId;
        Round = plan.Round;
        Number = plan.Number;
        Tie = plan.Tie;
        Leg = plan.Leg;
        Group = plan.Group;
        HomeTeamId = plan.HomeTeamId;
        AwayTeamId = plan.AwayTeamId;
        HomeSource = plan.HomeSource;
        AwaySource = plan.AwaySource;
        IsBye = plan.IsBye;
    }

    public int Id { get; private set; }
    public string TenantId { get; set; } = "";
    public int StageId { get; private set; }
    public int TournamentId { get; private set; }
    public int Round { get; private set; }
    public int Number { get; private set; }
    public int Tie { get; private set; }
    public int Leg { get; private set; }
    public string? Group { get; private set; }
    public int? HomeTeamId { get; private set; }
    public int? AwayTeamId { get; private set; }
    public string? HomeSource { get; private set; }
    public string? AwaySource { get; private set; }
    public bool IsBye { get; private set; }

    /// <summary>Goals (or points, or sets) of each side after the match; both null until a result is recorded.</summary>
    public int? HomeScore { get; private set; }
    public int? AwayScore { get; private set; }
    /// <summary>The penalty shoot-out of a knockout match that was level; both null otherwise.</summary>
    public int? HomePenalties { get; private set; }
    public int? AwayPenalties { get; private set; }
    /// <summary>The scores include extra time (a knockout match that decides the tie went past the regular time).</summary>
    public bool ExtraTime { get; private set; }
    /// <summary>The running score of a match being played; both null when the match is not live. A live score never counts in standings or advancement: only <see cref="HomeScore"/> and <see cref="AwayScore"/> do.</summary>
    public int? LiveHomeScore { get; private set; }
    public int? LiveAwayScore { get; private set; }
    /// <summary>The minute of play shown with the live score (0 to <see cref="MaxLiveMinute"/>); null when not given.</summary>
    public int? LiveMinute { get; private set; }
    public const int MaxLiveMinute = 150;
    public bool IsLive => LiveHomeScore is not null && LiveAwayScore is not null;
    public DateTimeOffset? PlayedAt { get; private set; }

    /// <summary>When the match is to be played (UTC); null while it is not scheduled. Used by the public page's structured data (schema.org <c>SportsEvent</c>).</summary>
    public DateTimeOffset? KickoffAt { get; private set; }
    public int Version { get; private set; }

    /// <summary>The public id of the Content post that reports on this match (a post of any kind); null: no report. Only a finished match has one.</summary>
    public string? ReportPublicId { get; private set; }

    public const int MaxReportIdLength = 64;

    /// <summary>A public id is letters, digits, '-' and '_' (what Content issues), at most <see cref="MaxReportIdLength"/>.</summary>
    public static bool IsReportId(string? id) => id is { Length: > 0 and <= MaxReportIdLength } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public bool HasResult => HomeScore is not null && AwayScore is not null;

    private readonly List<MatchEvent> _events = [];

    /// <summary>The goals and cards of the match, in minute order. Only a finished match has any.</summary>
    public IReadOnlyList<MatchEvent> Events => _events;

    /// <summary>Replaces the goals and cards. The rules are checked by <see cref="EventRules"/> before this.</summary>
    public void SetEvents(IEnumerable<MatchEvent> events)
    {
        _events.Clear();
        foreach (var e in events.OrderBy(e => e.Minute).ThenBy(e => e.Kind, StringComparer.Ordinal))
        {
            e.Place(TournamentId);
            _events.Add(e);
        }
        Version++;
    }

    private readonly List<LineupEntry> _lineup = [];
    private readonly List<Substitution> _substitutions = [];

    /// <summary>The players of both teams' line-ups (starters then bench, in the organiser's order); empty until a line-up is announced.</summary>
    public IReadOnlyList<LineupEntry> Lineup => _lineup;
    public IReadOnlyList<Substitution> Substitutions => _substitutions;

    /// <summary>Replaces one team's line-up and substitutions (both empty: clears them). The rules are checked by <see cref="LineupRules"/> before this.</summary>
    public void ReplaceLineup(int teamId, IEnumerable<LineupEntry> entries, IEnumerable<Substitution> substitutions)
    {
        _lineup.RemoveAll(e => e.TeamId == teamId);
        _substitutions.RemoveAll(s => s.TeamId == teamId);
        foreach (var entry in entries) { entry.Place(TournamentId); _lineup.Add(entry); }
        foreach (var sub in substitutions) { sub.Place(TournamentId); _substitutions.Add(sub); }
        Version++;
    }

    /// <summary>Records (or corrects) the result. The rules of the result are checked by <see cref="ResultRules"/> before this.</summary>
    public void RecordResult(int homeScore, int awayScore, int? homePenalties, int? awayPenalties, DateTimeOffset now, bool extraTime = false)
    {
        ExtraTime = extraTime;
        LiveHomeScore = LiveAwayScore = LiveMinute = null; // the final result ends the live score
        HomeScore = homeScore;
        AwayScore = awayScore;
        HomePenalties = homePenalties;
        AwayPenalties = awayPenalties;
        PlayedAt = now;
        Version++;
    }

    /// <summary>Sets the running score (and minute), or with null scores ends the live display. The rules are checked by <see cref="LiveRules"/> before this.</summary>
    public void SetLive(int? home, int? away, int? minute)
    {
        LiveHomeScore = home;
        LiveAwayScore = away;
        LiveMinute = home is null ? null : minute;
        Version++;
    }

    /// <summary>Schedules the match (or, with null, unschedules it).</summary>
    public void SetKickoff(DateTimeOffset? at)
    {
        KickoffAt = at?.ToUniversalTime();
        Version++;
    }

    /// <summary>Links (or, with null, unlinks) the match report.</summary>
    public void SetReport(string? publicId)
    {
        ReportPublicId = publicId;
        Version++;
    }

    public void ClearResult()
    {
        HomeScore = AwayScore = HomePenalties = AwayPenalties = null;
        ExtraTime = false;
        LiveHomeScore = LiveAwayScore = LiveMinute = null;
        PlayedAt = null;
        ReportPublicId = null;
        _events.Clear();
        Version++;
    }

    /// <summary>Fills (or empties) the sides a knockout match gets from earlier results; false when nothing changed.</summary>
    public bool SetTeams(int? home, int? away)
    {
        if (HomeTeamId == home && AwayTeamId == away) return false;
        HomeTeamId = home;
        AwayTeamId = away;
        Version++;
        return true;
    }
}

using soft.square.net.WebApi.SharedKernel;

namespace soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;

/// <summary>Where a player of a line-up starts: on the field or on the bench.</summary>
public static class LineupRoles
{
    public const string Starter = "starter";
    public const string Bench = "bench";
}

/// <summary>
/// One player of a team's line-up in one match: a roster player who starts or sits on the bench. The shirt number is copied from the
/// squad (or the roster) when the line-up is saved, so a later squad change does not rewrite a match already announced.
/// </summary>
public sealed class LineupEntry : ITenantOwned
{
    private LineupEntry() { } // EF Core

    public LineupEntry(int teamId, int playerId, string role, int? shirtNumber, bool captain, int order)
    {
        TeamId = teamId;
        PlayerId = playerId;
        Role = role;
        ShirtNumber = shirtNumber;
        Captain = captain;
        Order = order;
    }

    public int Id { get; private set; }
    public string TenantId { get; set; } = "";
    public int MatchId { get; private set; }
    public int TournamentId { get; private set; }
    public int TeamId { get; private set; }
    public int PlayerId { get; private set; }
    public string Role { get; private set; } = LineupRoles.Starter;
    public int? ShirtNumber { get; private set; }
    public bool Captain { get; private set; }
    /// <summary>The position in the list as the organiser arranged it (starters first).</summary>
    public int Order { get; private set; }

    internal void Place(int tournamentId) => TournamentId = tournamentId;
}

/// <summary>A substitution of one team in one match: <see cref="PlayerOffId"/> leaves the field and <see cref="PlayerOnId"/> comes on, at <see cref="Minute"/>.</summary>
public sealed class Substitution : ITenantOwned
{
    public const int MaxMinute = MatchEvent.MaxMinute;

    private Substitution() { } // EF Core

    public Substitution(int teamId, int minute, int playerOffId, int playerOnId, int order)
    {
        TeamId = teamId;
        Minute = minute;
        PlayerOffId = playerOffId;
        PlayerOnId = playerOnId;
        Order = order;
    }

    public int Id { get; private set; }
    public string TenantId { get; set; } = "";
    public int MatchId { get; private set; }
    public int TournamentId { get; private set; }
    public int TeamId { get; private set; }
    public int Minute { get; private set; }
    public int PlayerOffId { get; private set; }
    public int PlayerOnId { get; private set; }
    public int Order { get; private set; }

    internal void Place(int tournamentId) => TournamentId = tournamentId;
}

/// <summary>The time one player was on the field: <paramref name="From"/> to <paramref name="To"/> minutes.</summary>
public sealed record PlayerMinutes(int PlayerId, int From, int To)
{
    public int Minutes => To - From;
}

/// <summary>The rules of one team's line-up in one match (null = fine, else a message).</summary>
public static class LineupRules
{
    /// <param name="squad">The players the team may field: its squad for the tournament, or its roster when no squad is set.</param>
    public static string? Validate(SportProfile sport, Match match, int teamId, IReadOnlyList<LineupEntry> entries, IReadOnlyList<Substitution> subs, IReadOnlySet<int> squad)
    {
        if (match.IsBye) return "A bye has no line-up.";
        if (teamId != match.HomeTeamId && teamId != match.AwayTeamId) return "A line-up belongs to one of the two teams of the match.";
        if (entries.Count == 0) return subs.Count == 0 ? null : "Substitutions need a line-up.";
        if (sport.SideSize is not int side) return "This sport has no line-ups.";

        var starters = entries.Where(e => e.Role == LineupRoles.Starter).ToList();
        var bench = entries.Where(e => e.Role == LineupRoles.Bench).ToList();
        if (starters.Count + bench.Count != entries.Count) return "A player starts or sits on the bench.";
        if (starters.Count != side) return $"A side starts with {side} players.";
        if (bench.Count > sport.MaxBench) return $"The bench holds at most {sport.MaxBench} players.";
        if (entries.Select(e => e.PlayerId).Distinct().Count() != entries.Count) return "A player is listed once in a line-up.";
        if (entries.FirstOrDefault(e => !squad.Contains(e.PlayerId)) is not null) return "A player of the line-up is not in this team's squad.";
        if (entries.Count(e => e.Captain) > 1) return "A team has one captain.";
        if (entries.Any(e => e.Captain && e.Role != LineupRoles.Starter)) return "The captain starts the match.";
        var numbers = entries.Where(e => e.ShirtNumber is not null).Select(e => e.ShirtNumber).ToList();
        if (numbers.Distinct().Count() != numbers.Count) return "Two players of the line-up cannot wear the same shirt number.";

        if (sport.MaxSubstitutions is int cap && subs.Count > cap) return $"A team makes at most {cap} substitutions.";
        var onField = starters.Select(e => e.PlayerId).ToHashSet();
        var waiting = bench.Select(e => e.PlayerId).ToHashSet();
        foreach (var sub in subs.OrderBy(s => s.Minute).ThenBy(s => s.Order))
        {
            if (sub.Minute is < 1 or > Substitution.MaxMinute) return $"The minute is 1 to {Substitution.MaxMinute}.";
            if (!onField.Remove(sub.PlayerOffId)) return "A player who goes off must be on the field.";
            if (!waiting.Remove(sub.PlayerOnId)) return "A player who comes on must be on the bench and not have played.";
            onField.Add(sub.PlayerOnId);
        }
        return null;
    }
}

/// <summary>
/// Works out who played how long, from the line-up, the substitutions and the red cards. Never stored: a corrected substitution or
/// card changes the answer the next time it is asked for.
/// </summary>
public static class MinutesPlayed
{
    /// <summary>
    /// The end of the match: the regular length of the sport (plus the extra time of a match that went past it), pushed out when an
    /// event or substitution is later (added time). Null when the sport does not work out minutes.
    /// </summary>
    public static int? EndOf(SportProfile sport, Match match, IEnumerable<int> otherMinutes)
    {
        if (sport.RegularMinutes is not int regular) return null;
        var end = regular + (match.ExtraTime && sport.HasExtraTime ? 30 : 0);
        foreach (var minute in otherMinutes) end = Math.Max(end, minute);
        return end;
    }

    public static IReadOnlyList<PlayerMinutes> Compute(SportProfile sport, Match match, int teamId)
    {
        var entries = match.Lineup.Where(e => e.TeamId == teamId).ToList();
        var subs = match.Substitutions.Where(s => s.TeamId == teamId).OrderBy(s => s.Minute).ThenBy(s => s.Order).ToList();
        var end = EndOf(sport, match, match.Events.Select(e => e.Minute).Concat(subs.Select(s => s.Minute)));
        if (end is not int last || entries.Count == 0) return [];

        var started = new Dictionary<int, int>();
        var finished = new Dictionary<int, int>();
        foreach (var starter in entries.Where(e => e.Role == LineupRoles.Starter)) started[starter.PlayerId] = 0;
        foreach (var sub in subs)
        {
            finished[sub.PlayerOffId] = sub.Minute;
            started[sub.PlayerOnId] = sub.Minute;
        }
        foreach (var red in match.Events.Where(e => e.Kind == MatchEventKinds.Red && e.PlayerId is not null))
            if (started.ContainsKey(red.PlayerId!.Value))
                finished[red.PlayerId.Value] = Math.Min(finished.GetValueOrDefault(red.PlayerId.Value, last), red.Minute);

        return [.. entries.Where(e => started.ContainsKey(e.PlayerId)).OrderBy(e => e.Order)
            .Select(e => new PlayerMinutes(e.PlayerId, started[e.PlayerId], Math.Max(started[e.PlayerId], finished.GetValueOrDefault(e.PlayerId, last))))];
    }
}

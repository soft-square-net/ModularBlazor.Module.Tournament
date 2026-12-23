namespace soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;

/// <summary>
/// One tournament edition (a league season, a cup, a group stage plus knockout): its names, its sport, its dates and
/// the teams taking part. It is a draft until published; only a published tournament is public. Fixtures, results
/// and standings come in later phases. Rules live here and throw <see cref="DomainException"/> (409 at the API).
/// </summary>
public sealed class Competition : AggregateRoot<int>, ITenantOwned
{
    public const int NameMaxLength = 160;
    public const int MinTeamsToPublish = 2;
    public const int CategoryIdMaxLength = 64;

    private readonly List<Participant> _teams = [];

    private Competition() { } // EF Core

    public string TenantId { get; set; } = "";
    public string NameAr { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    /// <summary>A <see cref="SportProfile"/> key.</summary>
    public string Sport { get; private set; } = SportProfile.DefaultKey;
    public DateOnly? StartsOn { get; private set; }
    public DateOnly? EndsOn { get; private set; }
    public bool Published { get; private set; }
    /// <summary>
    /// Whether saving a result makes a draft report in Content (done by the Results page, as the person who saved it). It needs
    /// <see cref="ReportCategoryId"/>: the Content category the draft is written in.
    /// </summary>
    public bool AutoReport { get; private set; }
    /// <summary>The id of the Content category the automatic draft report is written in (at most <see cref="CategoryIdMaxLength"/> characters).</summary>
    public string? ReportCategoryId { get; private set; }
    public string CreatedBy { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public int Version { get; private set; }

    public IReadOnlyList<Participant> Teams => _teams;

    public static Competition Create(string createdBy, string nameAr, string? nameEn, string? sport, DateOnly? startsOn, DateOnly? endsOn, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(createdBy)) throw new DomainException("A tournament needs its creator.");
        var tournament = new Competition { CreatedBy = createdBy, CreatedAt = now, UpdatedAt = now };
        tournament.SetDetails(nameAr, nameEn, sport, startsOn, endsOn);
        return tournament;
    }

    public void Edit(string nameAr, string? nameEn, string? sport, DateOnly? startsOn, DateOnly? endsOn, DateTimeOffset now)
    {
        if (Published && sport is { Length: > 0 } && sport != Sport)
            throw new DomainException("The sport of a published tournament cannot change.");
        SetDetails(nameAr, nameEn, sport, startsOn, endsOn);
        Touch(now);
    }

    /// <summary>
    /// Sets whether results make a draft report, and the Content category it is written in. A switch that is on needs a category;
    /// a switch that is off forgets it. Counts as a change (the version grows) but is not a public change: nothing is published.
    /// </summary>
    public void SetReportSettings(bool autoReport, string? categoryId, DateTimeOffset now)
    {
        var category = string.IsNullOrWhiteSpace(categoryId) ? null : categoryId.Trim();
        if (category is { Length: > CategoryIdMaxLength })
            throw new DomainException($"The category id is at most {CategoryIdMaxLength} characters.");
        if (autoReport && category is null)
            throw new DomainException("Choose the Content category the reports are written in.");
        AutoReport = autoReport;
        ReportCategoryId = autoReport ? category : null;
        Touch(now);
    }

    public void AddTeam(int teamId, DateTimeOffset now)
    {
        if (_teams.Any(t => t.TeamId == teamId)) throw new DomainException("The team already takes part.");
        _teams.Add(new Participant(teamId));
        Touch(now);
    }

    /// <summary>
    /// Replaces the squad a team brings to this tournament. A squad lists roster players (the caller checks they belong to the team),
    /// each once, with an optional shirt number for this tournament that no one else in the squad wears.
    /// </summary>
    public void SetSquad(int teamId, IReadOnlyList<SquadEntry> entries, DateTimeOffset now)
    {
        var entry = _teams.FirstOrDefault(t => t.TeamId == teamId) ?? throw new DomainException("The team does not take part.");
        entry.SetSquad(entries);
        Touch(now);
    }

    public void RemoveTeam(int teamId, DateTimeOffset now)
    {
        var entry = _teams.FirstOrDefault(t => t.TeamId == teamId) ?? throw new DomainException("The team does not take part.");
        if (Published) throw new DomainException("Unpublish the tournament before removing a team.");
        _teams.Remove(entry);
        Touch(now);
    }

    public void Publish(DateTimeOffset now)
    {
        if (Published) return;
        if (_teams.Count < MinTeamsToPublish)
            throw new DomainException($"A tournament needs at least {MinTeamsToPublish} teams to be published.");
        Published = true;
        Touch(now);
    }

    public void Unpublish(DateTimeOffset now)
    {
        if (!Published) return;
        Published = false;
        Touch(now);
    }

    /// <summary>The fixtures were planned or cleared: counts as a change, so readers reload.</summary>
    public void FixturesChanged(DateTimeOffset now) => Touch(now);

    private void Touch(DateTimeOffset now)
    {
        UpdatedAt = now;
        Version++;
    }

    private void SetDetails(string nameAr, string? nameEn, string? sport, DateOnly? startsOn, DateOnly? endsOn)
    {
        if (string.IsNullOrWhiteSpace(nameAr) || nameAr.Trim().Length > NameMaxLength)
            throw new DomainException($"A tournament needs an Arabic name (at most {NameMaxLength} characters).");
        if (nameEn is { Length: > NameMaxLength })
            throw new DomainException($"The English name is at most {NameMaxLength} characters.");
        if (!string.IsNullOrEmpty(sport) && !SportProfile.IsKnown(sport))
            throw new DomainException($"Unknown sport '{sport}'.");
        if (startsOn is not null && endsOn is not null && endsOn < startsOn)
            throw new DomainException("A tournament cannot end before it starts.");
        NameAr = nameAr.Trim();
        NameEn = nameEn?.Trim() ?? "";
        if (!string.IsNullOrEmpty(sport)) Sport = sport;
        StartsOn = startsOn;
        EndsOn = endsOn;
    }
}

/// <summary>A team taking part in a tournament.</summary>
public sealed class Participant : ITenantOwned
{
    private Participant() { } // EF Core
    public Participant(int teamId) => TeamId = teamId;

    public int Id { get; private set; }
    public string TenantId { get; set; } = "";
    public int TournamentId { get; private set; }
    public int TeamId { get; private set; }

    /// <summary>The most players one squad holds.</summary>
    public const int MaxSquad = 60;
    public const int MaxShirtNumber = 99;

    private readonly List<SquadMember> _squad = [];
    public IReadOnlyList<SquadMember> Squad => _squad;

    public void SetSquad(IReadOnlyList<SquadEntry> entries)
    {
        if (entries.Count > MaxSquad) throw new DomainException($"A squad holds at most {MaxSquad} players.");
        if (entries.Select(e => e.PlayerId).Distinct().Count() != entries.Count) throw new DomainException("A player is listed once in a squad.");
        if (entries.Any(e => e.ShirtNumber is < 0 or > MaxShirtNumber)) throw new DomainException($"The shirt number is 0 to {MaxShirtNumber}.");
        var numbers = entries.Where(e => e.ShirtNumber is not null).Select(e => e.ShirtNumber).ToList();
        if (numbers.Distinct().Count() != numbers.Count) throw new DomainException("Two players of the squad cannot wear the same shirt number.");
        _squad.Clear();
        _squad.AddRange(entries.Select(e => new SquadMember(e.PlayerId, e.ShirtNumber)));
    }
}

/// <summary>One line of a squad as requested: a roster player and the shirt number for this tournament (null keeps the roster's own).</summary>
public sealed record SquadEntry(int PlayerId, int? ShirtNumber);

/// <summary>A roster player in a team's squad for one tournament.</summary>
public sealed class SquadMember : ITenantOwned
{
    private SquadMember() { } // EF Core
    public SquadMember(int playerId, int? shirtNumber) { PlayerId = playerId; ShirtNumber = shirtNumber; }

    public int Id { get; private set; }
    public string TenantId { get; set; } = "";
    public int ParticipantId { get; private set; }
    public int PlayerId { get; private set; }
    /// <summary>The shirt number for this tournament, or null to use the player's roster number.</summary>
    public int? ShirtNumber { get; private set; }
}

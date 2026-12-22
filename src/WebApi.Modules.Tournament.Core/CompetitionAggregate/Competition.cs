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

    public void AddTeam(int teamId, DateTimeOffset now)
    {
        if (_teams.Any(t => t.TeamId == teamId)) throw new DomainException("The team already takes part.");
        _teams.Add(new Participant(teamId));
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
}

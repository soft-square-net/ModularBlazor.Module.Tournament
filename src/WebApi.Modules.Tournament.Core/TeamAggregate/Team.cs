namespace soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;

/// <summary>
/// A team (a club, a national side, a school team), kept per tenant and reused by any number of tournaments. Names in
/// Arabic and English; the Arabic name is required, because the public site is Arabic first. The descriptive part
/// (crest, colours, coach, text) is Dynamic Fields content, linked by <see cref="ContentId"/> in a later phase.
/// </summary>
public sealed class Team : AggregateRoot<int>, ITenantOwned
{
    public const int NameMaxLength = 120;
    public const int ShortNameMaxLength = 12;

    private Team() { } // EF Core

    public string TenantId { get; set; } = "";
    public string NameAr { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    /// <summary>The short name for tables and brackets (ARS, ALA); optional.</summary>
    public string ShortName { get; private set; } = "";
    public string CreatedBy { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    /// <summary>Bumped by every change; a concurrency token, so a stale edit fails instead of overwriting.</summary>
    public int Version { get; private set; }

    public static Team Create(string createdBy, string nameAr, string? nameEn, string? shortName, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(createdBy)) throw new DomainException("A team needs its creator.");
        var team = new Team { CreatedBy = createdBy, CreatedAt = now, UpdatedAt = now };
        team.SetNames(nameAr, nameEn, shortName);
        return team;
    }

    public void Edit(string nameAr, string? nameEn, string? shortName, DateTimeOffset now)
    {
        SetNames(nameAr, nameEn, shortName);
        UpdatedAt = now;
        Version++;
    }

    private void SetNames(string nameAr, string? nameEn, string? shortName)
    {
        if (string.IsNullOrWhiteSpace(nameAr) || nameAr.Trim().Length > NameMaxLength)
            throw new DomainException($"A team needs an Arabic name (at most {NameMaxLength} characters).");
        if (nameEn is { Length: > NameMaxLength } || shortName is { Length: > ShortNameMaxLength })
            throw new DomainException($"The English name is at most {NameMaxLength} characters and the short name {ShortNameMaxLength}.");
        NameAr = nameAr.Trim();
        NameEn = nameEn?.Trim() ?? "";
        ShortName = shortName?.Trim() ?? "";
    }
}

namespace soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;

/// <summary>The positions a player can be listed in; empty means not given.</summary>
public static class PlayerPositions
{
    public const string Goalkeeper = "goalkeeper";
    public const string Defender = "defender";
    public const string Midfielder = "midfielder";
    public const string Forward = "forward";

    public static IReadOnlyList<string> All { get; } = [Goalkeeper, Defender, Midfielder, Forward];

    /// <summary>The position named by a key or a common short form in English or Arabic ("gk", "حارس"); null when not recognised.</summary>
    public static string? Parse(string? text) => (text ?? "").Trim().ToLowerInvariant() switch
    {
        "goalkeeper" or "gk" or "keeper" or "حارس" or "حارس مرمى" => Goalkeeper,
        "defender" or "df" or "def" or "مدافع" or "دفاع" => Defender,
        "midfielder" or "mf" or "mid" or "لاعب وسط" or "وسط" => Midfielder,
        "forward" or "fw" or "striker" or "مهاجم" or "هجوم" => Forward,
        _ => null
    };
}

/// <summary>
/// A player on a team's roster, kept per tenant. Only what a match page needs: names (Arabic required, like teams), a shirt
/// number and a position. Deliberately no birth date, photo or contact data: players are real people, some of them children.
/// Goals and cards keep the name as written (see <c>MatchEvent</c>); linking them to a player comes later.
/// </summary>
public sealed class Player : AggregateRoot<int>, ITenantOwned
{
    public const int NameMaxLength = 120;
    public const int MaxShirtNumber = 99;
    /// <summary>The most players one roster holds.</summary>
    public const int MaxPerTeam = 60;

    private Player() { } // EF Core

    public string TenantId { get; set; } = "";
    public int TeamId { get; private set; }
    public string NameAr { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    /// <summary>0 to 99, or null when not given. Unique within the roster.</summary>
    public int? ShirtNumber { get; private set; }
    /// <summary>One of <see cref="PlayerPositions.All"/>, or empty.</summary>
    public string Position { get; private set; } = "";
    public string CreatedBy { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    /// <summary>Bumped by every change; a concurrency token.</summary>
    public int Version { get; private set; }

    public static Player Create(string createdBy, int teamId, string nameAr, string? nameEn, int? shirtNumber, string? position, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(createdBy)) throw new DomainException("A player needs its creator.");
        var player = new Player { CreatedBy = createdBy, TeamId = teamId, CreatedAt = now, UpdatedAt = now };
        player.Set(nameAr, nameEn, shirtNumber, position);
        return player;
    }

    public void Edit(string nameAr, string? nameEn, int? shirtNumber, string? position, DateTimeOffset now)
    {
        Set(nameAr, nameEn, shirtNumber, position);
        UpdatedAt = now;
        Version++;
    }

    private void Set(string nameAr, string? nameEn, int? shirtNumber, string? position)
    {
        if (string.IsNullOrWhiteSpace(nameAr) || nameAr.Trim().Length > NameMaxLength)
            throw new DomainException($"A player needs an Arabic name (at most {NameMaxLength} characters).");
        if (nameEn is { Length: > NameMaxLength })
            throw new DomainException($"The English name is at most {NameMaxLength} characters.");
        if (shirtNumber is < 0 or > MaxShirtNumber)
            throw new DomainException($"The shirt number is 0 to {MaxShirtNumber}.");
        var pos = string.IsNullOrWhiteSpace(position) ? "" : position.Trim().ToLowerInvariant();
        if (pos.Length > 0 && !PlayerPositions.All.Contains(pos))
            throw new DomainException($"The position is one of: {string.Join(", ", PlayerPositions.All)}.");
        NameAr = nameAr.Trim();
        NameEn = nameEn?.Trim() ?? "";
        ShirtNumber = shirtNumber;
        Position = pos;
    }
}

/// <summary>One player read from a pasted list.</summary>
public sealed record RosterLine(int Line, string NameAr, string? NameEn, int? ShirtNumber, string? Position);

/// <summary>
/// Reads a pasted roster: one player per line, fields separated by a comma, a semicolon or a tab, in the order
/// Arabic name, English name, shirt number, position. Only the Arabic name is needed; blank lines are skipped. Nothing is
/// guessed: a bad line is reported with its number and the caller saves nothing.
/// </summary>
public static class RosterImport
{
    public static (IReadOnlyList<RosterLine> Lines, IReadOnlyList<string> Errors) Parse(string? text)
    {
        var lines = new List<RosterLine>();
        var errors = new List<string>();
        var number = 0;
        foreach (var raw in (text ?? "").Split('\n'))
        {
            number++;
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var f = line.Split([',', ';', '\t'], StringSplitOptions.TrimEntries);
            if (f[0].Length == 0 || f[0].Length > Player.NameMaxLength) { errors.Add($"Line {number}: the Arabic name is required (at most {Player.NameMaxLength} characters)."); continue; }
            var en = f.Length > 1 && f[1].Length > 0 ? f[1] : null;
            if (en is { Length: > Player.NameMaxLength }) { errors.Add($"Line {number}: the English name is too long."); continue; }
            int? shirt = null;
            if (f.Length > 2 && f[2].Length > 0)
            {
                if (!int.TryParse(f[2], out var n) || n is < 0 or > Player.MaxShirtNumber) { errors.Add($"Line {number}: the shirt number is 0 to {Player.MaxShirtNumber}."); continue; }
                shirt = n;
            }
            string? position = null;
            if (f.Length > 3 && f[3].Length > 0)
            {
                position = PlayerPositions.Parse(f[3]);
                if (position is null) { errors.Add($"Line {number}: unknown position \"{f[3]}\"."); continue; }
            }
            lines.Add(new RosterLine(number, f[0], en, shirt, position));
        }
        return (lines, errors);
    }
}

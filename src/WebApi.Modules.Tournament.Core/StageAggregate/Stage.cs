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

    public IReadOnlyList<Match> Matches => _matches;

    public static Stage From(int tournamentId, PlannedStage plan)
    {
        var stage = new Stage { TournamentId = tournamentId, Order = plan.Order, Kind = plan.Kind, Legs = plan.Legs, Rounds = plan.Rounds };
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
}

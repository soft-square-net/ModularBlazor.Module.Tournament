using Ardalis.Specification;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Teams;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Tournaments;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.UseCases;

/// <summary>The team and tournament use cases over substituted repositories and platform contracts: no database, no host.</summary>
public class Handlers
{
    private readonly IRepository<Team> _teams = Substitute.For<IRepository<Team>>();
    private readonly IReadRepository<Team> _teamReader = Substitute.For<IReadRepository<Team>>();
    private readonly IRepository<Competition> _tournaments = Substitute.For<IRepository<Competition>>();
    private readonly IReadRepository<Competition> _tournamentReader = Substitute.For<IReadRepository<Competition>>();
    private readonly IRepository<Player> _players = Substitute.For<IRepository<Player>>();
    private readonly IReadRepository<Stage> _stages = Substitute.For<IReadRepository<Stage>>();
    private readonly IAccessScopes _access = Substitute.For<IAccessScopes>();
    private readonly IIntegrationEvents _events = Substitute.For<IIntegrationEvents>();
    private readonly TestClock _clock = new();
    private readonly IOptions<TournamentOptions> _options = Options.Create(new TournamentOptions { MaxPageSize = 50 });

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Team StoredTeam(int version = 0)
    {
        var team = Team.Create("user-1", "الأهلي", "Al Ahly", "ALA", _clock.Now);
        for (var i = 0; i < version; i++) team.Edit("الأهلي", "Al Ahly", "ALA", _clock.Now);
        _players.ListAsync(Arg.Any<ISpecification<Player>>(), Arg.Any<CancellationToken>()).Returns([]);
        _teams.FirstOrDefaultAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>()).Returns(team);
        _teamReader.FirstOrDefaultAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>()).Returns(team);
        return team;
    }

    private Competition StoredTournament(int teams = 0)
    {
        var tournament = Competition.Create("user-1", "الدوري", "League", "football", null, null, _clock.Now);
        for (var i = 1; i <= teams; i++) tournament.AddTeam(i, _clock.Now);
        _tournaments.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);
        _tournamentReader.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);
        _teamReader.ListAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>()).Returns([]);
        return tournament;
    }

    [Fact]
    public async Task Creating_a_team_needs_a_signed_in_caller()
    {
        var result = await new CreateTeamHandler(_teams, _access, _clock).Handle(new CreateTeamCommand("الأهلي", null, null), Ct);

        result.Status.ShouldBe(ResultStatus.Unauthorized);
        await _teams.DidNotReceiveWithAnyArgs().AddAsync(default!, Ct);
    }

    [Fact]
    public async Task Creating_a_team_records_the_caller()
    {
        _access.UserId.Returns("user-1");
        _teams.AddAsync(Arg.Any<Team>(), Arg.Any<CancellationToken>()).Returns(call => call.Arg<Team>());

        var result = await new CreateTeamHandler(_teams, _access, _clock).Handle(new CreateTeamCommand("الأهلي", "Al Ahly", "ALA"), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value.CreatedBy.ShouldBe("user-1");
        result.Value.NameAr.ShouldBe("الأهلي");
    }

    [Fact]
    public async Task Editing_a_team_from_a_stale_version_conflicts()
    {
        StoredTeam(version: 2);

        var result = await new EditTeamHandler(_teams, _clock).Handle(new EditTeamCommand(1, 1, "الزمالك", null, null), Ct);

        result.Status.ShouldBe(ResultStatus.Conflict);
        await _teams.DidNotReceiveWithAnyArgs().UpdateAsync(default!, Ct);
    }

    [Fact]
    public async Task Editing_a_missing_team_is_not_found()
    {
        _teams.FirstOrDefaultAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>()).Returns((Team?)null);

        (await new EditTeamHandler(_teams, _clock).Handle(new EditTeamCommand(9, 0, "x", null, null), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task A_team_in_a_tournament_cannot_be_deleted()
    {
        StoredTeam();
        _tournamentReader.AnyAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await new DeleteTeamHandler(_teams, _tournamentReader, _players).Handle(new DeleteTeamCommand(1, 0), Ct);

        result.Status.ShouldBe(ResultStatus.Conflict);
        await _teams.DidNotReceiveWithAnyArgs().DeleteAsync(default!, Ct);
    }

    [Fact]
    public async Task A_free_team_is_deleted()
    {
        var team = StoredTeam();
        _tournamentReader.AnyAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await new DeleteTeamHandler(_teams, _tournamentReader, _players).Handle(new DeleteTeamCommand(1, 0), Ct);

        result.Status.ShouldBe(ResultStatus.NoContent);
        await _teams.Received(1).DeleteAsync(team, Ct);
    }

    [Fact]
    public async Task Listing_refuses_a_page_beyond_the_limit()
    {
        var result = await new ListTeamsHandler(_teamReader, _options).Handle(new ListTeamsQuery(null, 1, 500), Ct);

        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task Publishing_without_two_teams_is_refused_by_the_rules()
    {
        StoredTournament(teams: 1);
        var handler = new SetPublishedHandler(_tournaments, _teamReader, _events, _clock);

        await Should.ThrowAsync<DomainException>(async () => await handler.Handle(new SetPublishedCommand(1, 1, true), Ct));
        await _tournaments.DidNotReceiveWithAnyArgs().UpdateAsync(default!, Ct);
    }

    [Fact]
    public async Task Publishing_saves_the_change_and_sends_the_event_with_it()
    {
        var tournament = StoredTournament(teams: 2);
        var version = tournament.Version;

        var result = await new SetPublishedHandler(_tournaments, _teamReader, _events, _clock).Handle(new SetPublishedCommand(1, version, true), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Published.ShouldBeTrue();
        _events.Received(1).Publish(TournamentEvents.TournamentPublished, Arg.Any<TournamentPublication>(), TournamentEvents.TournamentSubject(tournament.Id));
        await _tournaments.Received(1).UpdateAsync(tournament, Ct);
    }

    [Fact]
    public async Task Publishing_a_published_tournament_changes_nothing()
    {
        var tournament = StoredTournament(teams: 2);
        tournament.Publish(_clock.Now);

        var result = await new SetPublishedHandler(_tournaments, _teamReader, _events, _clock).Handle(new SetPublishedCommand(1, tournament.Version, true), Ct);

        result.IsSuccess.ShouldBeTrue();
        _events.DidNotReceiveWithAnyArgs().Publish(default!, default(TournamentPublication)!, default!);
    }

    [Fact]
    public async Task A_published_tournament_cannot_be_deleted()
    {
        var tournament = StoredTournament(teams: 2);
        tournament.Publish(_clock.Now);

        var result = await new DeleteTournamentHandler(_tournaments).Handle(new DeleteTournamentCommand(1, tournament.Version), Ct);

        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task Adding_an_unknown_team_is_not_found()
    {
        StoredTournament();
        _teamReader.FirstOrDefaultAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>()).Returns((Team?)null);

        var result = await new AddParticipantHandler(_tournaments, _teamReader, _stages, _clock).Handle(new AddParticipantCommand(1, 0, 5), Ct);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task The_sport_list_has_football_first()
    {
        var result = await new ListSportsHandler().Handle(new ListSportsQuery(), Ct);

        result.Value[0].Key.ShouldBe("football");
        result.Value.Count.ShouldBe(6);
    }
}

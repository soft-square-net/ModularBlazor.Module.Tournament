using Ardalis.Specification;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Fixtures;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.UseCases;

/// <summary>The fixture use cases over substituted repositories.</summary>
public class FixtureHandlers
{
    private readonly IRepository<Competition> _tournaments = Substitute.For<IRepository<Competition>>();
    private readonly IReadRepository<Competition> _tournamentReader = Substitute.For<IReadRepository<Competition>>();
    private readonly IRepository<Stage> _stages = Substitute.For<IRepository<Stage>>();
    private readonly IReadRepository<Stage> _stageReader = Substitute.For<IReadRepository<Stage>>();
    private readonly IReadRepository<Team> _teams = Substitute.For<IReadRepository<Team>>();
    private readonly TestClock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Competition Stored(int teams)
    {
        var tournament = Competition.Create("user-1", "الدوري", "League", "football", null, null, _clock.Now);
        for (var i = 1; i <= teams; i++) tournament.AddTeam(i, _clock.Now);
        _tournaments.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);
        _tournamentReader.FirstOrDefaultAsync(Arg.Any<ISpecification<Competition>>(), Arg.Any<CancellationToken>()).Returns(tournament);
        _teams.ListAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>()).Returns([]);
        _stages.ListAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns([]);
        return tournament;
    }

    private static FixtureRequest League => new(FixtureFormats.League);

    [Fact]
    public async Task A_preview_plans_without_saving()
    {
        Stored(4);

        var result = await new PreviewFixturesHandler(_tournamentReader, _teams).Handle(new PreviewFixturesQuery(1, League), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Saved.ShouldBeFalse();
        result.Value.Stages.Single().Matches.Count.ShouldBe(6);
        await _stages.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, Ct);
    }

    [Fact]
    public async Task A_bad_request_is_invalid_not_an_exception()
    {
        Stored(4);

        var result = await new PreviewFixturesHandler(_tournamentReader, _teams).Handle(new PreviewFixturesQuery(1, new FixtureRequest("swiss")), Ct);

        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task One_team_cannot_be_planned()
    {
        Stored(1);

        (await new PreviewFixturesHandler(_tournamentReader, _teams).Handle(new PreviewFixturesQuery(1, League), Ct)).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task Saving_replaces_the_old_plan_and_bumps_the_version()
    {
        var tournament = Stored(4);
        var old = Stage.From(1, FixtureGenerator.Generate([1, 2], new FixtureOptions(FixtureFormats.League)).Single());
        _stages.ListAsync(Arg.Any<ISpecification<Stage>>(), Arg.Any<CancellationToken>()).Returns([old]);
        var version = tournament.Version;

        var result = await new SaveFixturesHandler(_tournaments, _stages, _teams, _clock).Handle(new SaveFixturesCommand(1, version, League), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Saved.ShouldBeTrue();
        await _stages.Received(1).DeleteRangeAsync(Arg.Is<IEnumerable<Stage>>(s => s.Single() == old), Ct);
        await _stages.Received(1).AddRangeAsync(Arg.Is<IEnumerable<Stage>>(s => s.Single().Matches.Count == 6), Ct);
        tournament.Version.ShouldBe(version + 1);
    }

    [Fact]
    public async Task Saving_from_a_stale_version_conflicts()
    {
        Stored(4);

        (await new SaveFixturesHandler(_tournaments, _stages, _teams, _clock).Handle(new SaveFixturesCommand(1, 99, League), Ct)).Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task A_published_tournament_keeps_its_fixtures()
    {
        var tournament = Stored(4);
        tournament.Publish(_clock.Now);

        var result = await new SaveFixturesHandler(_tournaments, _stages, _teams, _clock).Handle(new SaveFixturesCommand(1, tournament.Version, League), Ct);

        result.Status.ShouldBe(ResultStatus.Conflict);
        await _stages.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, Ct);
    }

    [Fact]
    public async Task Clearing_a_tournament_without_fixtures_does_nothing()
    {
        var tournament = Stored(4);

        var result = await new ClearFixturesHandler(_tournaments, _stages, _clock).Handle(new ClearFixturesCommand(1, tournament.Version), Ct);

        result.Status.ShouldBe(ResultStatus.NoContent);
        await _tournaments.DidNotReceiveWithAnyArgs().UpdateAsync(default!, Ct);
    }
}

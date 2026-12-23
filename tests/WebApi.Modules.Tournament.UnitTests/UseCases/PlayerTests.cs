using Ardalis.Result;
using Ardalis.Specification;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Players;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.UseCases;

/// <summary>The roster: the rules of a player, the pasted list, and the handlers over substituted repositories.</summary>
public class PlayerTests
{
    private readonly IReadRepository<Team> _teams = Substitute.For<IReadRepository<Team>>();
    private readonly IRepository<Player> _players = Substitute.For<IRepository<Player>>();
    private readonly IAccessScopes _access = Substitute.For<IAccessScopes>();
    private readonly TestClock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public PlayerTests()
    {
        _access.UserId.Returns("user-1");
        _teams.FirstOrDefaultAsync(Arg.Any<ISpecification<Team>>(), Arg.Any<CancellationToken>())
            .Returns(Team.Create("user-1", "الأهلي", "Al Ahly", "ALA", _clock.Now));
    }

    private Player Make(int number, string name = "لاعب") => Player.Create("user-1", 1, name, null, number, null, _clock.Now);

    private void Roster(params Player[] players) =>
        _players.ListAsync(Arg.Any<ISpecification<Player>>(), Arg.Any<CancellationToken>()).Returns([.. players]);

    [Fact]
    public void A_player_needs_an_arabic_name_a_sane_number_and_a_known_position()
    {
        Should.Throw<DomainException>(() => Player.Create("u", 1, " ", null, null, null, _clock.Now));
        Should.Throw<DomainException>(() => Player.Create("u", 1, "محمد", null, 100, null, _clock.Now));
        Should.Throw<DomainException>(() => Player.Create("u", 1, "محمد", null, -1, null, _clock.Now));
        Should.Throw<DomainException>(() => Player.Create("u", 1, "محمد", null, 9, "winger", _clock.Now));
        var ok = Player.Create("u", 1, " محمد صلاح ", " Mohamed Salah ", 10, "Forward", _clock.Now);
        ok.NameAr.ShouldBe("محمد صلاح");
        ok.NameEn.ShouldBe("Mohamed Salah");
        ok.Position.ShouldBe("forward");
    }

    [Fact]
    public void Editing_a_player_bumps_the_version()
    {
        var p = Make(7);
        p.Edit("لاعب آخر", null, 8, "defender", _clock.Now);
        p.Version.ShouldBe(1);
        p.ShirtNumber.ShouldBe(8);
    }

    [Fact]
    public void A_pasted_list_is_read_line_by_line_in_arabic_or_english_forms()
    {
        var (lines, errors) = RosterImport.Parse("محمد الشناوي, Mohamed El Shenawy, 1, حارس\r\n\r\nحسين الشحات;;22;مهاجم\nعلي معلول\t\t\t");
        errors.ShouldBeEmpty();
        lines.Count.ShouldBe(3);
        lines[0].ShouldBe(new RosterLine(1, "محمد الشناوي", "Mohamed El Shenawy", 1, PlayerPositions.Goalkeeper));
        lines[1].ShouldBe(new RosterLine(3, "حسين الشحات", null, 22, PlayerPositions.Forward));
        lines[2].NameAr.ShouldBe("علي معلول");
    }

    [Fact]
    public void A_bad_line_is_reported_with_its_number()
    {
        var (lines, errors) = RosterImport.Parse("أحمد,,5,مهاجم\nمحمود,,500\n,,3\nعمر,,4,winger");
        lines.Count.ShouldBe(1);
        errors.Count.ShouldBe(3);
        errors[0].ShouldStartWith("Line 2");
        errors[1].ShouldStartWith("Line 3");
        errors[2].ShouldStartWith("Line 4");
    }

    [Fact]
    public async Task A_player_is_added_to_a_roster_with_a_free_number()
    {
        Roster(Make(1));
        _players.AddAsync(Arg.Any<Player>(), Arg.Any<CancellationToken>()).Returns(c => c.Arg<Player>());

        var result = await new AddPlayerHandler(_teams, _players, _access, _clock).Handle(new AddPlayerCommand(1, "محمد", null, 10, null), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShirtNumber.ShouldBe(10);
    }

    [Fact]
    public async Task A_shirt_number_in_use_is_a_conflict()
    {
        Roster(Make(10));
        var result = await new AddPlayerHandler(_teams, _players, _access, _clock).Handle(new AddPlayerCommand(1, "محمد", null, 10, null), Ct);
        result.Status.ShouldBe(ResultStatus.Conflict);
        await _players.DidNotReceiveWithAnyArgs().AddAsync(default!, Ct);
    }

    [Fact]
    public async Task A_full_roster_takes_no_more()
    {
        Roster([.. Enumerable.Range(0, Player.MaxPerTeam).Select(i => Make(i % 100, $"لاعب {i}"))]);
        var result = await new AddPlayerHandler(_teams, _players, _access, _clock).Handle(new AddPlayerCommand(1, "جديد", null, null, null), Ct);
        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task A_stale_edit_is_a_conflict_and_the_player_of_another_team_is_not_found()
    {
        var p = Make(3);
        _players.FirstOrDefaultAsync(Arg.Any<ISpecification<Player>>(), Arg.Any<CancellationToken>()).Returns(p);
        var handler = new EditPlayerHandler(_players, _clock);

        (await handler.Handle(new EditPlayerCommand(1, 5, 4, "س", null, 3, null), Ct)).Status.ShouldBe(ResultStatus.Conflict);
        (await handler.Handle(new EditPlayerCommand(2, 5, 0, "س", null, 3, null), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task An_import_is_all_or_nothing()
    {
        Roster(Make(1));
        var handler = new ImportPlayersHandler(_teams, _players, _access, _clock);

        (await handler.Handle(new ImportPlayersCommand(1, "أحمد,,2\nمحمد,,x"), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await handler.Handle(new ImportPlayersCommand(1, "أحمد,,2\nمحمد,,2"), Ct)).Status.ShouldBe(ResultStatus.Conflict);
        (await handler.Handle(new ImportPlayersCommand(1, "أحمد,,1"), Ct)).Status.ShouldBe(ResultStatus.Conflict);
        await _players.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, Ct);

        _players.AddRangeAsync(Arg.Any<IEnumerable<Player>>(), Arg.Any<CancellationToken>()).Returns(c => c.Arg<IEnumerable<Player>>().ToList());
        var ok = await handler.Handle(new ImportPlayersCommand(1, "أحمد,,2\nمحمد,,3"), Ct);
        ok.IsSuccess.ShouldBeTrue();
        ok.Value.Select(p => p.ShirtNumber).ShouldBe([2, 3]);
    }
}

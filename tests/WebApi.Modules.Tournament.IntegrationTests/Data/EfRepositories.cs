using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.IntegrationTests.Data;

/// <summary>The module's mapping and specifications through the platform's repository, on a real database.</summary>
public sealed class EfRepositories : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private readonly TournamentDatabase _database = new();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _database.Dispose();

    private async Task<Team> AddTeamAsync(string nameAr, string nameEn = "", string tenant = "acme")
    {
        await using var context = _database.For(tenant);
        return await new EfRepository<Team>(context).AddAsync(Team.Create("user-1", nameAr, nameEn, null, Now), Ct);
    }

    [Fact]
    public async Task Stores_a_team_for_its_tenant_only()
    {
        var saved = await AddTeamAsync("الأهلي");

        await using (var acme = _database.For("acme"))
            (await new EfRepository<Team>(acme).GetByIdAsync(saved.Id, Ct))!.TenantId.ShouldBe("acme");
        await using (var globex = _database.For("globex"))
            (await new EfRepository<Team>(globex).GetByIdAsync(saved.Id, Ct)).ShouldBeNull();
    }

    [Fact]
    public async Task Pages_teams_by_arabic_name_and_counts_all()
    {
        foreach (var name in new[] { "ج", "أ", "ب", "د", "ه" }) await AddTeamAsync(name);
        await AddTeamAsync("خارج", tenant: "globex");

        await using var context = _database.For("acme");
        var teams = new EfRepository<Team>(context);
        var spec = new TeamsPageSpec(null, page: 1, pageSize: 2);

        (await teams.ListAsync(spec, Ct)).Count.ShouldBe(2);
        (await teams.CountAsync(spec, Ct)).ShouldBe(5);
    }

    [Fact]
    public async Task Finds_teams_by_any_of_their_names_ignoring_case()
    {
        await AddTeamAsync("الأهلي", "Al Ahly");
        await AddTeamAsync("الزمالك", "Zamalek");

        await using var context = _database.For("acme");
        var found = await new EfRepository<Team>(context).ListAsync(new TeamsPageSpec("ZAMA", 1, 10), Ct);

        found.Select(t => t.NameAr).ShouldBe(["الزمالك"]);
    }

    [Fact]
    public async Task A_tournament_keeps_its_teams_and_a_team_in_use_is_found()
    {
        var a = await AddTeamAsync("الأهلي");
        var b = await AddTeamAsync("الزمالك");
        int id;
        await using (var context = _database.For("acme"))
        {
            var tournament = Competition.Create("user-1", "الدوري", "League", "football", new DateOnly(2027, 1, 1), null, Now);
            tournament.AddTeam(a.Id, Now);
            tournament.AddTeam(b.Id, Now);
            id = (await new EfRepository<Competition>(context).AddAsync(tournament, Ct)).Id;
        }

        await using var read = _database.For("acme");
        var repo = new EfRepository<Competition>(read);
        var loaded = await repo.FirstOrDefaultAsync(new CompetitionReadSpec(id), Ct);

        loaded!.Teams.Select(t => t.TeamId).ShouldBe([a.Id, b.Id], ignoreOrder: true);
        loaded.StartsOn.ShouldBe(new DateOnly(2027, 1, 1));
        (await repo.AnyAsync(new CompetitionsWithTeamSpec(a.Id), Ct)).ShouldBeTrue();
        (await repo.AnyAsync(new CompetitionsWithTeamSpec(999), Ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task Removing_a_team_from_a_tournament_deletes_only_the_entry()
    {
        var a = await AddTeamAsync("الأهلي");
        var b = await AddTeamAsync("الزمالك");
        int id;
        await using (var context = _database.For("acme"))
        {
            var tournament = Competition.Create("user-1", "الدوري", null, null, null, null, Now);
            tournament.AddTeam(a.Id, Now);
            tournament.AddTeam(b.Id, Now);
            id = (await new EfRepository<Competition>(context).AddAsync(tournament, Ct)).Id;
        }

        await using (var context = _database.For("acme"))
        {
            var repo = new EfRepository<Competition>(context);
            var tournament = (await repo.FirstOrDefaultAsync(new CompetitionByIdSpec(id), Ct))!;
            tournament.RemoveTeam(a.Id, Now);
            await repo.UpdateAsync(tournament, Ct);
        }

        await using var read = _database.For("acme");
        (await new EfRepository<Competition>(read).FirstOrDefaultAsync(new CompetitionReadSpec(id), Ct))!.Teams.Single().TeamId.ShouldBe(b.Id);
        (await new EfRepository<Team>(read).GetByIdAsync(a.Id, Ct)).ShouldNotBeNull();
    }
}

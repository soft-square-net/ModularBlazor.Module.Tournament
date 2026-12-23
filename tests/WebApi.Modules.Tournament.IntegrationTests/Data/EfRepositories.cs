using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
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
    public async Task A_roster_is_kept_per_tenant_in_shirt_number_order_with_unnumbered_players_last()
    {
        var team = await AddTeamAsync("الأهلي");
        await using (var acme = _database.For("acme"))
        {
            var players = new EfRepository<Player>(acme);
            await players.AddAsync(Player.Create("user-1", team.Id, "ب", null, null, null, Now), Ct);
            await players.AddAsync(Player.Create("user-1", team.Id, "أ", null, 10, "forward", Now), Ct);
            await players.AddAsync(Player.Create("user-1", team.Id, "ج", null, 1, "goalkeeper", Now), Ct);
        }

        await using (var acme = _database.For("acme"))
            (await new EfRepository<Player>(acme).ListAsync(new PlayersOfTeamSpec(team.Id), Ct)).Select(p => p.NameAr).ShouldBe(["ج", "أ", "ب"]);
        await using (var globex = _database.For("globex"))
            (await new EfRepository<Player>(globex).ListAsync(new PlayersOfTeamSpec(team.Id), Ct)).ShouldBeEmpty();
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

    private async Task<int> AddTournamentAsync(string tenant = "acme")
    {
        await using var context = _database.For(tenant);
        return (await new EfRepository<Competition>(context).AddAsync(Competition.Create("user-1", "الدوري", null, null, null, null, Now), Ct)).Id;
    }

    [Fact]
    public async Task The_stage_of_a_linked_report_is_found_for_its_tenant_only()
    {
        var id = await AddTournamentAsync();
        await using (var context = _database.For("acme"))
        {
            var stages = FixtureGenerator.Generate([1, 2, 3, 4], new FixtureOptions(FixtureFormats.League)).Select(p => Stage.From(id, p)).ToList();
            stages[0].Matches.Last().SetReport("rep_1-A");
            await new EfRepository<Stage>(context).AddRangeAsync(stages, Ct);
        }

        await using (var read = _database.For("acme"))
        {
            var stage = await new EfRepository<Stage>(read).FirstOrDefaultAsync(new StageOfReportSpec("rep_1-A"), Ct);
            stage!.Matches.Single(m => m.ReportPublicId == "rep_1-A").Number.ShouldBeGreaterThan(0);
            (await new EfRepository<Stage>(read).FirstOrDefaultAsync(new StageOfReportSpec("other"), Ct)).ShouldBeNull();
        }
        await using var globex = _database.For("globex");
        (await new EfRepository<Stage>(globex).FirstOrDefaultAsync(new StageOfReportSpec("rep_1-A"), Ct)).ShouldBeNull();
    }

    [Fact]
    public async Task Fixtures_are_saved_with_their_matches_and_read_back_in_order()
    {
        var id = await AddTournamentAsync();
        var plan = FixtureGenerator.Generate([1, 2, 3, 4, 5, 6, 7, 8], new FixtureOptions(FixtureFormats.GroupsKnockout, GroupCount: 2, Advancing: 2));
        await using (var context = _database.For("acme"))
            await new EfRepository<Stage>(context).AddRangeAsync(plan.Select(p => Stage.From(id, p)), Ct);

        await using var read = _database.For("acme");
        var stages = await new EfRepository<Stage>(read).ListAsync(new StagesReadSpec(id), Ct);

        stages.Select(s => s.Kind).ShouldBe([FixtureFormats.GroupsKnockout, FixtureFormats.Knockout]);
        stages[0].Matches.Count.ShouldBe(12);
        stages[1].Matches.Single(m => m.Round == 1 && m.Number == 1).HomeSource.ShouldBe("group:A:1");
        (await new EfRepository<Stage>(read).AnyAsync(new AnyStageSpec(id), Ct)).ShouldBeTrue();
    }

    [Fact]
    public async Task Replacing_a_plan_removes_the_old_matches_and_deleting_the_tournament_removes_the_stages()
    {
        var id = await AddTournamentAsync();
        await using (var context = _database.For("acme"))
            await new EfRepository<Stage>(context).AddRangeAsync(FixtureGenerator.Generate([1, 2, 3, 4], new FixtureOptions(FixtureFormats.League)).Select(p => Stage.From(id, p)), Ct);
        await using (var context = _database.For("acme"))
        {
            var repo = new EfRepository<Stage>(context);
            await repo.DeleteRangeAsync(await repo.ListAsync(new StagesOfSpec(id), Ct), Ct);
            await repo.AddRangeAsync(FixtureGenerator.Generate([1, 2], new FixtureOptions(FixtureFormats.Knockout)).Select(p => Stage.From(id, p)), Ct);
        }

        await using (var read = _database.For("acme"))
        {
            var stages = await new EfRepository<Stage>(read).ListAsync(new StagesReadSpec(id), Ct);
            stages.Single().Kind.ShouldBe(FixtureFormats.Knockout);
            stages.Single().Matches.Count.ShouldBe(1);
        }

        await using (var context = _database.For("acme"))
        {
            var tournaments = new EfRepository<Competition>(context);
            await tournaments.DeleteAsync((await tournaments.GetByIdAsync(id, Ct))!, Ct);
        }
        await using var after = _database.For("acme");
        (await new EfRepository<Stage>(after).AnyAsync(new AnyStageSpec(id), Ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task Fixtures_belong_to_their_tenant()
    {
        var id = await AddTournamentAsync();
        await using (var context = _database.For("acme"))
            await new EfRepository<Stage>(context).AddRangeAsync(FixtureGenerator.Generate([1, 2], new FixtureOptions(FixtureFormats.League)).Select(p => Stage.From(id, p)), Ct);

        await using var other = _database.For("globex");
        (await new EfRepository<Stage>(other).AnyAsync(new AnyStageSpec(id), Ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task Results_and_resolved_teams_are_stored_and_a_stale_match_version_is_refused()
    {
        var id = await AddTournamentAsync();
        await using (var context = _database.For("acme"))
            await new EfRepository<Stage>(context).AddRangeAsync(FixtureGenerator.Generate([1, 2, 3, 4], new FixtureOptions(FixtureFormats.Knockout)).Select(p => Stage.From(id, p)), Ct);

        await using (var context = _database.For("acme"))
        {
            var repo = new EfRepository<Stage>(context);
            var stage = (await repo.ListAsync(new StagesOfSpec(id), Ct)).Single();
            var one = stage.Matches.Single(m => m.Number == 1);
            one.RecordResult(1, 1, 2, 4, Now);
            stage.Matches.Single(m => m.Number == 3).SetTeams(4, null);
            await repo.UpdateAsync(stage, Ct);
        }

        await using (var read = _database.For("acme"))
        {
            var stage = (await new EfRepository<Stage>(read).ListAsync(new StagesReadSpec(id), Ct)).Single();
            var one = stage.Matches.Single(m => m.Number == 1);
            (one.HomeScore, one.AwayScore, one.HomePenalties, one.AwayPenalties, one.Version).ShouldBe((1, 1, 2, 4, 1));
            stage.Matches.Single(m => m.Number == 3).HomeTeamId.ShouldBe(4);
        }

        // Two writers read version 1; the second to save loses.
        await using var a = _database.For("acme");
        await using var b = _database.For("acme");
        var stageA = (await new EfRepository<Stage>(a).ListAsync(new StagesOfSpec(id), Ct)).Single();
        var stageB = (await new EfRepository<Stage>(b).ListAsync(new StagesOfSpec(id), Ct)).Single();
        stageA.Matches.Single(m => m.Number == 2).RecordResult(1, 0, null, null, Now);
        stageB.Matches.Single(m => m.Number == 2).RecordResult(0, 1, null, null, Now);
        await new EfRepository<Stage>(a).UpdateAsync(stageA, Ct);
        await Should.ThrowAsync<DbUpdateConcurrencyException>(async () => await new EfRepository<Stage>(b).UpdateAsync(stageB, Ct));
    }

    [Fact]
    public async Task Goals_and_cards_are_stored_with_their_match_and_leave_with_it()
    {
        var id = await AddTournamentAsync();
        await using (var context = _database.For("acme"))
            await new EfRepository<Stage>(context).AddRangeAsync(FixtureGenerator.Generate([1, 2, 3, 4], new FixtureOptions(FixtureFormats.League)).Select(p => Stage.From(id, p)), Ct);

        await using (var context = _database.For("acme"))
        {
            var repo = new EfRepository<Stage>(context);
            var stage = (await repo.ListAsync(new StagesOfSpec(id), Ct)).Single();
            var match = stage.Matches.First();
            match.RecordResult(2, 0, null, null, Now);
            match.SetEvents([new MatchEvent("goal", match.HomeTeamId!.Value, 70, "لاعب", "Sami"), new MatchEvent("yellow", match.AwayTeamId!.Value, 12, "Omar", null)]);
            await repo.UpdateAsync(stage, Ct);
        }

        await using (var read = _database.For("acme"))
        {
            var stage = (await new EfRepository<Stage>(read).ListAsync(new StagesReadSpec(id), Ct)).Single();
            var events = stage.Matches.First().Events;
            events.Select(e => (e.Kind, e.Minute, e.Player)).ShouldBe([("yellow", 12, "Omar"), ("goal", 70, "لاعب")]);
            events.ShouldAllBe(e => e.TenantId == "acme" && e.TournamentId == id);
        }

        await using (var context = _database.For("acme"))
        {
            var repo = new EfRepository<Stage>(context);
            var stage = (await repo.ListAsync(new StagesOfSpec(id), Ct)).Single();
            stage.Matches.First().ClearResult();
            await repo.UpdateAsync(stage, Ct);
        }

        await using (var read = _database.For("acme"))
            (await new EfRepository<Stage>(read).ListAsync(new StagesReadSpec(id), Ct)).Single().Matches.First().Events.ShouldBeEmpty();
    }
}

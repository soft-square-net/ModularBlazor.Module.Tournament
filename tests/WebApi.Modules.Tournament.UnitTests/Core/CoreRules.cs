using soft.square.net.WebApi.Modules.Tournament.Core;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.Core;

/// <summary>The rules of the aggregates and the sport profiles: pure code, no database.</summary>
public class CoreRules
{
    private static readonly DateTimeOffset Now = TestClock.Start;

    [Fact]
    public void Report_settings_start_off_and_an_on_switch_needs_a_category()
    {
        var t = Draft();
        t.AutoReport.ShouldBeFalse();
        t.ReportCategoryId.ShouldBeNull();
        Should.Throw<DomainException>(() => t.SetReportSettings(true, null, Now));
        Should.Throw<DomainException>(() => t.SetReportSettings(true, "  ", Now));
        t.AutoReport.ShouldBeFalse();
        var version = t.Version;
        t.SetReportSettings(true, " 7b0f3f6e-0c1a-4a52-9d8e-1f0000000003 ", Now);
        t.AutoReport.ShouldBeTrue();
        t.ReportCategoryId.ShouldBe("7b0f3f6e-0c1a-4a52-9d8e-1f0000000003");
        t.Version.ShouldBe(version + 1);
    }

    [Fact]
    public void Switching_reports_off_forgets_the_category_and_a_long_id_is_refused()
    {
        var t = Draft();
        t.SetReportSettings(true, "cat-1", Now);
        t.SetReportSettings(false, "cat-1", Now);
        t.AutoReport.ShouldBeFalse();
        t.ReportCategoryId.ShouldBeNull();
        Should.Throw<DomainException>(() => t.SetReportSettings(true, new string('x', Competition.CategoryIdMaxLength + 1), Now));
    }

    private static Competition Draft() => Competition.Create("user-1", "الدوري", "League", "football", null, null, Now);

    [Fact]
    public void Football_is_the_default_profile_with_three_one_zero_points()
    {
        var football = SportProfile.Get(null);

        football.Key.ShouldBe("football");
        (football.WinPoints, football.DrawPoints, football.LossPoints).ShouldBe((3, 1, 0));
        football.AllowsDraw.ShouldBeTrue();
        football.HasPenalties.ShouldBeTrue();
        SportProfile.Get("no-such-sport").ShouldBe(SportProfile.Football);
    }

    [Fact]
    public void Sports_without_draws_say_so()
    {
        SportProfile.Basketball.AllowsDraw.ShouldBeFalse();
        SportProfile.Volleyball.ScoreUnit.ShouldBe("sets");
        SportProfile.IsKnown("tennis").ShouldBeTrue();
        SportProfile.IsKnown("curling").ShouldBeFalse();
    }

    [Fact]
    public void A_team_needs_an_arabic_name_and_trims_it()
    {
        var team = Team.Create("user-1", "  الأهلي ", " Al Ahly ", "ALA", Now);

        (team.NameAr, team.NameEn, team.ShortName).ShouldBe(("الأهلي", "Al Ahly", "ALA"));
        Should.Throw<DomainException>(() => Team.Create("user-1", " ", null, null, Now));
        Should.Throw<DomainException>(() => Team.Create("user-1", "فريق", null, new string('x', Team.ShortNameMaxLength + 1), Now));
    }

    [Fact]
    public void Editing_a_team_bumps_its_version()
    {
        var team = Team.Create("user-1", "الأهلي", null, null, Now);

        team.Edit("الزمالك", "Zamalek", "ZSC", Now.AddHours(1));

        team.Version.ShouldBe(1);
        team.NameAr.ShouldBe("الزمالك");
        team.UpdatedAt.ShouldBe(Now.AddHours(1));
    }

    [Fact]
    public void A_tournament_starts_as_a_draft_in_football()
    {
        var tournament = Draft();

        tournament.Published.ShouldBeFalse();
        tournament.Sport.ShouldBe("football");
        tournament.Teams.ShouldBeEmpty();
    }

    [Fact]
    public void A_tournament_rejects_an_unknown_sport_and_backwards_dates()
    {
        Should.Throw<DomainException>(() => Competition.Create("u", "بطولة", null, "curling", null, null, Now));
        Should.Throw<DomainException>(() => Competition.Create("u", "بطولة", null, "football", new DateOnly(2027, 5, 1), new DateOnly(2027, 4, 1), Now));
    }

    [Fact]
    public void A_team_takes_part_once()
    {
        var tournament = Draft();

        tournament.AddTeam(1, Now);

        Should.Throw<DomainException>(() => tournament.AddTeam(1, Now));
        tournament.Teams.Count.ShouldBe(1);
    }

    [Fact]
    public void Publishing_needs_two_teams()
    {
        var tournament = Draft();
        tournament.AddTeam(1, Now);

        Should.Throw<DomainException>(() => tournament.Publish(Now));

        tournament.AddTeam(2, Now);
        tournament.Publish(Now);
        tournament.Published.ShouldBeTrue();
    }

    [Fact]
    public void A_published_tournament_keeps_its_teams_and_its_sport()
    {
        var tournament = Draft();
        tournament.AddTeam(1, Now);
        tournament.AddTeam(2, Now);
        tournament.Publish(Now);

        Should.Throw<DomainException>(() => tournament.RemoveTeam(1, Now));
        Should.Throw<DomainException>(() => tournament.Edit("الدوري", null, "basketball", null, null, Now));

        tournament.Unpublish(Now);
        tournament.RemoveTeam(1, Now);
        tournament.Teams.Count.ShouldBe(1);
    }

    [Fact]
    public void Every_change_bumps_the_version()
    {
        var tournament = Draft();

        tournament.AddTeam(1, Now);
        tournament.AddTeam(2, Now);
        tournament.Publish(Now);
        tournament.Publish(Now); // already published: nothing changes

        tournament.Version.ShouldBe(3);
    }
}

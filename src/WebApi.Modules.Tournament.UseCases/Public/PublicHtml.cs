using System.Globalization;
using System.Net;
using System.Text;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Results;

namespace soft.square.net.WebApi.Modules.Tournament.UseCases.Public;

/// <summary>
/// The finished HTML of the public pages: every value HTML-encoded, no script, no <c>style</c> attribute, no event
/// handlers, no links the module did not build. Names are wrapped in <c>&lt;bdi&gt;</c> so an Arabic name in an English page (or
/// the other way round) keeps its own direction. Module.Site owns the CSS and the page <c>dir</c>.
/// </summary>
public sealed class PublicHtml(string language, bool arabicDigits, FixturePlanDto plan, IReadOnlyDictionary<string, ReportLink>? reports = null)
{
    private readonly bool _arabic = language.StartsWith("ar", StringComparison.OrdinalIgnoreCase);
    private readonly Dictionary<int, ParticipantNameDto> _teams = plan.Teams.ToDictionary(t => t.TeamId);

    public bool Arabic => _arabic;

    // ---- texts ---------------------------------------------------------------------------------------------------

    private static readonly Dictionary<string, string> Ar = new()
    {
        ["teams"] = "الفرق", ["standings"] = "الترتيب", ["fixtures"] = "المباريات", ["bracket"] = "خروج المغلوب", ["table"] = "الجدول",
        ["team"] = "الفريق", ["P"] = "لعب", ["W"] = "فاز", ["D"] = "تعادل", ["L"] = "خسر", ["GF"] = "له", ["GA"] = "عليه", ["GD"] = "الفارق", ["Pts"] = "نقاط",
        ["group"] = "المجموعة {0}", ["round"] = "الجولة {0}", ["final"] = "النهائي", ["semi"] = "نصف النهائي", ["quarter"] = "ربع النهائي", ["roundof"] = "دور الـ{0}",
        ["vs"] = "ضد", ["bye"] = "يتأهل مباشرة", ["winner"] = "الفائز من المواجهة {0}", ["loser"] = "الخاسر من المواجهة {0}", ["third"] = "المركز الثالث", ["groupplace"] = "المجموعة {0}، المركز {1}", ["pens"] = "ركلات الترجيح", ["aet"] = "بعد الوقت الإضافي", ["live"] = "مباشر",
        ["leg"] = "المباراة {0}", ["report"] = "تقرير المباراة", ["matches"] = "مباريات الفريق", ["squad"] = "قائمة اللاعبين", ["pos-goalkeeper"] = "حارس مرمى", ["pos-defender"] = "مدافع", ["pos-midfielder"] = "لاعب وسط", ["pos-forward"] = "مهاجم", ["place"] = "المركز", ["stage-league"] = "الدوري", ["stage-groups"] = "دور المجموعات", ["stage-knockout"] = "خروج المغلوب",
        ["scorers"] = "الهدافون", ["player"] = "اللاعب", ["goals"] = "الأهداف", ["assists"] = "الحاسمة",
        ["events"] = "أحداث المباراة", ["ev-goal"] = "هدف", ["ev-penalty"] = "ركلة جزاء", ["ev-own-goal"] = "هدف في مرماه", ["ev-yellow"] = "بطاقة صفراء", ["ev-red"] = "بطاقة حمراء", ["assist"] = "صناعة",
        ["lineups"] = "التشكيلات", ["starters"] = "التشكيلة الأساسية", ["bench"] = "الاحتياط", ["subs"] = "التبديلات", ["captain"] = "قائد الفريق", ["suboff"] = "خرج", ["subon"] = "دخل", ["played"] = "لعب {0} دقيقة", ["minutes"] = "{0} دقيقة", ["apps"] = "{0} مباراة",
    };

    private static readonly Dictionary<string, string> En = new()
    {
        ["teams"] = "Teams", ["standings"] = "Standings", ["fixtures"] = "Fixtures", ["bracket"] = "Knockout", ["table"] = "Table",
        ["team"] = "Team", ["P"] = "P", ["W"] = "W", ["D"] = "D", ["L"] = "L", ["GF"] = "GF", ["GA"] = "GA", ["GD"] = "GD", ["Pts"] = "Pts",
        ["group"] = "Group {0}", ["round"] = "Round {0}", ["final"] = "Final", ["semi"] = "Semi-finals", ["quarter"] = "Quarter-finals", ["roundof"] = "Round of {0}",
        ["vs"] = "vs", ["bye"] = "Bye: goes through", ["winner"] = "Winner of tie {0}", ["loser"] = "Loser of tie {0}", ["third"] = "Third place", ["groupplace"] = "Group {0}, place {1}", ["pens"] = "pens", ["aet"] = "a.e.t.", ["live"] = "Live",
        ["leg"] = "Leg {0}", ["report"] = "Match report", ["matches"] = "Team matches", ["squad"] = "Squad", ["pos-goalkeeper"] = "Goalkeeper", ["pos-defender"] = "Defender", ["pos-midfielder"] = "Midfielder", ["pos-forward"] = "Forward", ["place"] = "Place", ["stage-league"] = "League", ["stage-groups"] = "Group stage", ["stage-knockout"] = "Knockout",
        ["scorers"] = "Top scorers", ["player"] = "Player", ["goals"] = "Goals", ["assists"] = "Assists",
        ["events"] = "Match events", ["ev-goal"] = "Goal", ["ev-penalty"] = "Penalty", ["ev-own-goal"] = "Own goal", ["ev-yellow"] = "Yellow card", ["ev-red"] = "Red card", ["assist"] = "assist",
        ["lineups"] = "Line-ups", ["starters"] = "Starting line-up", ["bench"] = "Bench", ["subs"] = "Substitutions", ["captain"] = "Captain", ["suboff"] = "off", ["subon"] = "on", ["played"] = "{0} min played", ["minutes"] = "{0} min", ["apps"] = "{0} apps",
    };

    public string T(string key, params object[] args) => string.Format(CultureInfo.InvariantCulture, (_arabic ? Ar : En)[key], args.Select(a => (object)Num(a)).ToArray());

    public string Num(object value)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        if (!arabicDigits) return text;
        var sb = new StringBuilder(text.Length);
        foreach (var c in text) sb.Append(c is >= '0' and <= '9' ? (char)('\u0660' + (c - '0')) : c);
        return sb.ToString();
    }

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? "");

    /// <summary>The team's name in the page language (Arabic, or English when there is one).</summary>
    public string TeamName(int teamId)
    {
        if (!_teams.TryGetValue(teamId, out var t)) return "?";
        return _arabic || string.IsNullOrEmpty(t.NameEn) ? t.NameAr : t.NameEn;
    }

    private string Side(int? teamId, string? source)
    {
        if (teamId is int id) return $"<bdi>{E(TeamName(id))}</bdi>";
        var parts = (source ?? "").Split(':');
        return parts switch
        {
            ["winner", var tie] => E(T("winner", tie)),
            ["loser", var tie] => E(T("loser", tie)),
            ["group", var group, var place] => E(T("groupplace", group, place)),
            _ => "?",
        };
    }

    // ---- fragments -----------------------------------------------------------------------------------------------

    public string TeamsList(IEnumerable<ParticipantNameDto> teams)
    {
        var sb = new StringBuilder($"<section class=\"tournament-teams\" data-section=\"teams\"><h2>{E(T("teams"))}</h2><ul>");
        foreach (var t in teams) sb.Append($"<li data-team=\"{t.TeamId}\"><bdi>{E(_arabic || string.IsNullOrEmpty(t.NameEn) ? t.NameAr : t.NameEn)}</bdi></li>");
        return sb.Append("</ul></section>").ToString();
    }

    public string Standings(IReadOnlyList<StandingsTableDto> tables, int? limit = null, bool heading = true)
    {
        var sb = new StringBuilder($"<section class=\"tournament-standings\" data-section=\"standings\">{(heading ? $"<h2>{E(T("standings"))}</h2>" : "")}");
        foreach (var table in tables)
        {
            var title = table.Group is null ? T("table") : T("group", table.Group);
            sb.Append($"<table class=\"tournament-table\" data-group=\"{E(table.Group ?? "")}\"><caption>{E(title)}</caption><thead><tr><th scope=\"col\">#</th><th scope=\"col\">{E(T("team"))}</th>");
            foreach (var h in new[] { "P", "W", "D", "L", "GF", "GA", "GD", "Pts" }) sb.Append($"<th scope=\"col\">{E(T(h))}</th>");
            sb.Append("</tr></thead><tbody>");
            foreach (var r in limit is { } n ? table.Rows.Take(n) : table.Rows)
                sb.Append($"<tr data-team=\"{r.TeamId}\"><td>{Num(r.Rank)}</td><th scope=\"row\"><bdi>{E(TeamName(r.TeamId))}</bdi></th>" +
                    $"<td>{Num(r.Played)}</td><td>{Num(r.Won)}</td><td>{Num(r.Drawn)}</td><td>{Num(r.Lost)}</td><td>{Num(r.GoalsFor)}</td><td>{Num(r.GoalsAgainst)}</td><td>{Num(r.GoalDifference)}</td><td><strong>{Num(r.Points)}</strong></td></tr>");
            sb.Append("</tbody></table>");
        }
        return sb.Append("</section>").ToString();
    }

    /// <summary>The top scorers table (the first <paramref name="limit"/> rows when given).</summary>
    public string Scorers(IReadOnlyList<ScorerRowDto> scorers, int? limit = null, bool heading = true)
    {
        var sb = new StringBuilder($"<section class=\"tournament-scorers\" data-section=\"scorers\">{(heading ? $"<h2>{E(T("scorers"))}</h2>" : "")}");
        sb.Append($"<table class=\"tournament-table\"><thead><tr><th scope=\"col\">#</th><th scope=\"col\">{E(T("player"))}</th><th scope=\"col\">{E(T("team"))}</th><th scope=\"col\">{E(T("goals"))}</th><th scope=\"col\">{E(T("assists"))}</th></tr></thead><tbody>");
        foreach (var r in limit is { } n ? scorers.Take(n) : scorers)
            sb.Append($"<tr data-team=\"{r.TeamId}\"><td>{Num(r.Rank)}</td><th scope=\"row\"><bdi>{E(r.Player)}</bdi></th><td><bdi>{E(TeamName(r.TeamId))}</bdi></td><td><strong>{Num(r.Goals)}</strong></td><td>{Num(r.Assists)}</td></tr>");
        return sb.Append("</tbody></table></section>").ToString();
    }

    public string Fixtures(IEnumerable<StageDto> stages)
    {
        var sb = new StringBuilder($"<section class=\"tournament-fixtures\" data-section=\"fixtures\"><h2>{E(T("fixtures"))}</h2>");
        foreach (var stage in stages)
        {
            sb.Append($"<h3>{E(T(stage.Kind == "league" ? "stage-league" : "stage-groups"))}</h3>");
            foreach (var group in stage.Matches.GroupBy(m => m.Group).OrderBy(g => g.Key))
            {
                if (group.Key is not null) sb.Append($"<h4>{E(T("group", group.Key))}</h4>");
                foreach (var round in group.GroupBy(m => m.Round).OrderBy(r => r.Key))
                {
                    sb.Append($"<h5>{E(T("round", round.Key))}</h5><ol class=\"tournament-round\">");
                    foreach (var m in round.OrderBy(m => m.Number)) sb.Append(MatchItem(stage, m, anchor: true));
                    sb.Append("</ol>");
                }
            }
        }
        return sb.Append("</section>").ToString();
    }

    public string Bracket(StageDto stage)
    {
        var sb = new StringBuilder($"<section class=\"tournament-bracket\" data-section=\"bracket\"><h2>{E(T("bracket"))}</h2><div class=\"tournament-rounds\">");
        foreach (var round in stage.Matches.GroupBy(m => m.Round).OrderBy(r => r.Key))
        {
            sb.Append($"<div class=\"tournament-round-column\" data-round=\"{round.Key}\"><h3>{E(RoundName(stage, round.Key))}</h3><ol class=\"tournament-round\">");
            foreach (var m in round.OrderBy(m => m.Number)) sb.Append(MatchItem(stage, m, anchor: true));
            sb.Append("</ol></div>");
        }
        return sb.Append("</div></section>").ToString();
    }

    /// <summary>The next matches as a short list (no heading): the home and away sides and the stage's round.</summary>
    public string NextMatches(IEnumerable<(StageDto Stage, MatchDto Match)> matches)
    {
        var sb = new StringBuilder("<section class=\"tournament-next\" data-section=\"next\"><ol class=\"tournament-round\">");
        foreach (var (stage, m) in matches) sb.Append(MatchItem(stage, m));
        return sb.Append("</ol></section>").ToString();
    }

    public string Team(int teamId, StandingsTableDto? table, IEnumerable<StageDto> stages, IReadOnlyList<PublicSquadMember>? squad = null)
    {
        var sb = new StringBuilder($"<section class=\"tournament-team\" data-team=\"{teamId}\"><h2><bdi>{E(TeamName(teamId))}</bdi></h2>");
        var row = table?.Rows.FirstOrDefault(r => r.TeamId == teamId);
        if (row is not null)
            sb.Append($"<p class=\"tournament-team-place\">{E(T("place"))}: {Num(row.Rank)} · {E(T("Pts"))}: {Num(row.Points)} · {E(T("P"))}: {Num(row.Played)} · {E(T("GD"))}: {Num(row.GoalDifference)}</p>");
        if (squad is { Count: > 0 })
        {
            sb.Append($"<h3>{E(T("squad"))}</h3><ul class=\"tournament-squad\">");
            foreach (var p in squad)
                sb.Append($"<li>{(p.ShirtNumber is int n ? $"<span class=\"squad-number\">{Num(n)}</span> " : "")}<bdi>{E(p.Name)}</bdi>{(p.Position.Length > 0 ? $" <span class=\"squad-position\">{E(T("pos-" + p.Position))}</span>" : "")}{(p.Minutes is int mins ? $" <span class=\"squad-minutes\">{E(T("minutes", mins))}</span>" : "")}{(p.Appearances is int apps ? $" <span class=\"squad-apps\">{E(T("apps", apps))}</span>" : "")}</li>");
            sb.Append("</ul>");
        }
        sb.Append($"<h3>{E(T("matches"))}</h3><ol class=\"tournament-round\">");
        foreach (var stage in stages)
            foreach (var m in stage.Matches.Where(m => m.HomeTeamId == teamId || m.AwayTeamId == teamId).OrderBy(m => m.Number))
                sb.Append(MatchItem(stage, m));
        return sb.Append("</ol></section>").ToString();
    }

    /// <summary>
    /// One match's own page: where it sits (group, round or knockout round), the match line (score, extra time, penalties, report link),
    /// then its goals and cards by minute. The match is the only one, so it carries no id.
    /// </summary>
    public string MatchPage(StageDto stage, MatchDto m, PublicMatchLineups? lineups = null)
    {
        var place = m.Group is { Length: > 0 } group ? T("group", group)
            : stage.Kind == "knockout" ? (m.HomeSource?.StartsWith("loser:", StringComparison.Ordinal) == true ? T("third") : RoundName(stage, m.Round))
            : T("round", m.Round);
        var sb = new StringBuilder($"<section class=\"tournament-match-page\" data-match=\"{m.Number}\"><p class=\"tournament-match-place\">{E(place)}</p><ol class=\"tournament-round\">");
        sb.Append(MatchItem(stage, m)).Append("</ol>");
        if (m.Events is { Count: > 0 } events)
        {
            sb.Append($"<h3>{E(T("events"))}</h3><ol class=\"tournament-events\">");
            foreach (var e in events.OrderBy(e => e.Minute))
            {
                sb.Append($"<li class=\"match-event match-event-{E(e.Kind)}\"><bdi>{Num(e.Minute)}'</bdi> <span class=\"event-kind\">{E(T("ev-" + e.Kind))}</span> <bdi>{E(e.Player)}</bdi>");
                if (e.Assist is { Length: > 0 } assist) sb.Append($" <span class=\"event-assist\">({E(T("assist"))}: <bdi>{E(assist)}</bdi>)</span>");
                sb.Append($" <span class=\"event-team\"><bdi>{E(TeamName(e.TeamId))}</bdi></span></li>");
            }
            sb.Append("</ol>");
        }
        if (lineups is not null)
        {
            sb.Append($"<h3>{E(T("lineups"))}</h3>");
            foreach (var team in new[] { lineups.Home, lineups.Away }.OfType<PublicTeamLineup>()) LineupSection(sb, team);
        }
        return sb.Append("</section>").ToString();
    }

    private void LineupSection(StringBuilder sb, PublicTeamLineup team)
    {
        sb.Append($"<section class=\"tournament-lineup\" data-team=\"{team.TeamId}\"><h4><bdi>{E(team.Team)}</bdi></h4>");
        void Players(string cssClass, string heading, IReadOnlyList<PublicLineupPlayer> list)
        {
            if (list.Count == 0) return;
            sb.Append($"<h5>{E(heading)}</h5><ul class=\"{cssClass}\">");
            foreach (var p in list)
            {
                sb.Append($"<li>{(p.ShirtNumber is int n ? $"<span class=\"lineup-number\">{Num(n)}</span> " : "")}<bdi>{E(p.Name)}</bdi>");
                if (p.Captain) sb.Append($" <span class=\"lineup-captain\" title=\"{E(T("captain"))}\">(C)</span>");
                if (p.Minutes is int minutes) sb.Append($" <span class=\"lineup-minutes\">{E(T("played", minutes))}</span>");
                sb.Append("</li>");
            }
            sb.Append("</ul>");
        }
        Players("lineup-starters", T("starters"), team.Starters);
        Players("lineup-bench", T("bench"), team.Bench);
        if (team.Substitutions.Count > 0)
        {
            sb.Append($"<h5>{E(T("subs"))}</h5><ol class=\"lineup-substitutions\">");
            foreach (var s in team.Substitutions)
                sb.Append($"<li><bdi>{Num(s.Minute)}'</bdi> <span class=\"sub-off\">{E(T("suboff"))} <bdi>{E(s.Off)}</bdi></span> <span class=\"sub-on\">{E(T("subon"))} <bdi>{E(s.On)}</bdi></span></li>");
            sb.Append("</ol>");
        }
        sb.Append("</section>");
    }

    /// <param name="anchor">Gives the item the id <c>match-{Number}</c>, so a link can point at the match (<c>/tournaments/{id}#match-7</c>). Only the tournament page asks: a widget or a team list can sit on a page that already has the match.</param>
    private string MatchItem(StageDto stage, MatchDto m, bool anchor = false)
    {
        var sb = new StringBuilder($"<li class=\"tournament-match\"{(anchor ? $" id=\"match-{m.Number}\"" : "")} data-match=\"{m.Number}\">");
        if (m.HomeSource?.StartsWith("loser:", StringComparison.Ordinal) == true) sb.Append($"<span class=\"match-third\">{E(T("third"))}</span> ");
        sb.Append($"<span class=\"match-home\">{Side(m.HomeTeamId, m.HomeSource)}</span> ");
        if (m.IsBye) return sb.Append($"<span class=\"match-bye\">{E(T("bye"))}</span></li>").ToString();
        if (m.HomeScore is int h && m.AwayScore is int a)
        {
            sb.Append($"<span class=\"match-score\"><bdi>{Num(h)} - {Num(a)}</bdi></span>");
            if (m.ExtraTime) sb.Append($" <span class=\"match-aet\">{E(T("aet"))}</span>");
            if (m.HomePenalties is int hp && m.AwayPenalties is int ap) sb.Append($" <span class=\"match-pens\">(<bdi>{Num(hp)} - {Num(ap)}</bdi> {E(T("pens"))})</span>");
        }
        else if (m.LiveHomeScore is int lh && m.LiveAwayScore is int la)
        {
            sb.Append($"<span class=\"match-score match-live-score\"><bdi>{Num(lh)} - {Num(la)}</bdi></span> <span class=\"match-live\">{E(T("live"))}");
            if (m.LiveMinute is int minute) sb.Append($" <bdi>{Num(minute)}'</bdi>");
            sb.Append("</span>");
        }
        else sb.Append($"<span class=\"match-vs\">{E(T("vs"))}</span>");
        sb.Append($" <span class=\"match-away\">{Side(m.AwayTeamId, m.AwaySource)}</span>");
        if (stage.Legs == 2 && !(stage.Kind == "knockout" && m.Round == stage.Rounds)) sb.Append($" <span class=\"match-leg\">({E(T("leg", m.Leg))})</span>");
        if (m.ReportPublicId is { } report && reports is not null && reports.TryGetValue(report, out var link))
            sb.Append($" <a class=\"match-report\" href=\"{E(link.Href)}\" title=\"{E(link.Title)}\">{E(T("report"))}</a>");
        return sb.Append("</li>").ToString();
    }

    public string RoundName(StageDto stage, int round) => (stage.Rounds - round) switch
    {
        0 => T("final"),
        1 => T("semi"),
        2 => T("quarter"),
        var back => T("roundof", 1 << (back + 1)),
    };
}

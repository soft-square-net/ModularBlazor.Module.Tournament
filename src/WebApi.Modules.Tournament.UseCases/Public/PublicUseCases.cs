using soft.square.net.WebApi.Modules.Tournament.Core;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Fixtures;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Results;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Squads;

namespace soft.square.net.WebApi.Modules.Tournament.UseCases.Public;

/// <summary>A published tournament in the public list.</summary>
public sealed record PublicTournamentDto(int Id, string Name, string Sport, DateOnly? StartsOn, DateOnly? EndsOn, int TeamCount, int Version);

/// <summary>
/// A public tournament page: <see cref="Sections"/> holds the finished HTML fragments by name
/// (<c>teams</c>, <c>standings</c>, <c>fixtures</c>, <c>bracket</c>, <c>scorers</c>; only those with something to show).
/// <see cref="Teams"/> are the ids of the teams taking part, in id order: each has a public page at <c>teams/{id}</c>.
/// <see cref="Stamp"/> grows with every change to the tournament, its fixtures or any result, so a cache can key on it.
/// </summary>
public sealed record PublicTournamentPage(int Id, string Name, string Sport, DateOnly? StartsOn, DateOnly? EndsOn, int Stamp, IReadOnlyDictionary<string, string> Sections,
    IReadOnlyList<PublicMatchDto>? Matches = null, IReadOnlyList<int>? Teams = null);

/// <summary>A scheduled match as data, for structured data on the page: both teams named in the page's language, when it kicks off (UTC), the score once it is finished.</summary>
public sealed record PublicMatchDto(int Id, int Round, string Home, string Away, DateTimeOffset KickoffAt, int? HomeScore, int? AwayScore, int Number = 0);

/// <summary>The match a report is about: its tournament, both teams named in the page's language, the score once it is finished, the kickoff when scheduled.</summary>
public sealed record PublicReportMatch(int TournamentId, string TournamentName, int MatchId, string Home, string Away, int? HomeScore, int? AwayScore, DateTimeOffset? KickoffAt);

/// <summary>
/// One match's public page: the data the site needs for structured data (both teams, the score once played, the kickoff) and the
/// finished HTML of the match (<see cref="Html"/>). <c>Number</c> is the match's number in its tournament.
/// </summary>
public sealed record PublicMatchPage(int TournamentId, string TournamentName, int Number, string Home, string Away, int? HomeScore, int? AwayScore,
    DateTimeOffset? KickoffAt, int Stamp, string Html, PublicMatchLineups? Lineups = null);

/// <summary>A player of a line-up, named in the page's language. <c>Minutes</c> is how long the player was on the field, once the match has a result and only for a player who took the field. Names only.</summary>
public sealed record PublicLineupPlayer(string Name, int? ShirtNumber, bool Captain, int? Minutes);

/// <summary>A substitution: the player who went off and the one who came on, at a minute.</summary>
public sealed record PublicSubstitution(int Minute, string Off, string On);

/// <summary>One team's announced line-up: starters, bench and substitutions. A team with no line-up is null in <see cref="PublicMatchLineups"/>.</summary>
public sealed record PublicTeamLineup(int TeamId, string Team, IReadOnlyList<PublicLineupPlayer> Starters, IReadOnlyList<PublicLineupPlayer> Bench, IReadOnlyList<PublicSubstitution> Substitutions);

/// <summary>The line-ups of a match, null for a team whose line-up was not announced.</summary>
public sealed record PublicMatchLineups(PublicTeamLineup? Home, PublicTeamLineup? Away);

/// <summary>A public team page within a tournament.</summary>
public sealed record PublicTeamPage(int TournamentId, int TeamId, string Name, int Stamp, string Html, IReadOnlyList<PublicSquadMember>? Squad = null);

/// <summary>A player of a team's squad, named in the page's language. <c>Position</c> is goalkeeper, defender, midfielder, forward or empty. Names only: nothing else about a player is public.</summary>
public sealed record PublicSquadMember(string Name, int? ShirtNumber, string Position, int? Minutes = null, int? Appearances = null);

internal static class PublicSupport
{
    public static bool IsArabic(string? language) => language is null || language.StartsWith("ar", StringComparison.OrdinalIgnoreCase);

    public static string Name(Competition t, string? language) => IsArabic(language) || string.IsNullOrEmpty(t.NameEn) ? t.NameAr : t.NameEn;

    public static Result<string> CheckLanguage(string? language) =>
        language is { Length: >= 2 and <= 12 } && language.All(c => char.IsLetter(c) || c == '-')
            ? Result<string>.Success(language)
            : Result<string>.Invalid(new ValidationError("lang", "lang is a language code such as ar or en-GB."));

    /// <summary>The published reports linked from the plan's matches, by public id; none when there are none or the lookup fails.</summary>
    public static async Task<IReadOnlyDictionary<string, ReportLink>> ReportsAsync(IReportSource source, FixturePlanDto plan, string? language, CancellationToken ct)
    {
        var ids = plan.Stages.SelectMany(s => s.Matches).Select(m => m.ReportPublicId).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        return ids.Count == 0 ? new Dictionary<string, ReportLink>() : await source.ResolveAsync(ids, language ?? "ar", ct);
    }

    /// <summary>A number that grows with every change visible to the public.</summary>
    public static int Stamp(Competition t, IEnumerable<Stage> stages) => t.Version + stages.Sum(s => 1 + s.Matches.Sum(m => m.Version));
}

/// <summary>The published tournaments, newest first. Drafts are never listed.</summary>
public sealed record ListPublicTournamentsQuery(string? Language, int Page = 1, int PageSize = 20) : IQuery<Result<ResultPage<PublicTournamentDto>>>;

public sealed class ListPublicTournamentsHandler(IReadRepository<Competition> tournaments, IOptions<TournamentOptions> options)
    : IQueryHandler<ListPublicTournamentsQuery, Result<ResultPage<PublicTournamentDto>>>
{
    public async ValueTask<Result<ResultPage<PublicTournamentDto>>> Handle(ListPublicTournamentsQuery q, CancellationToken ct)
    {
        var language = PublicSupport.CheckLanguage(q.Language);
        if (!language.IsSuccess) return Result<ResultPage<PublicTournamentDto>>.Invalid(language.ValidationErrors);
        var paging = Checks.Page(q.Page, q.PageSize, options.Value.MaxPageSize);
        if (!paging.IsSuccess) return paging.As<ResultPage<PublicTournamentDto>>();
        var spec = new PublishedCompetitionsPageSpec(q.Page, q.PageSize);
        var items = await tournaments.ListAsync(spec, ct);
        var total = await tournaments.CountAsync(spec, ct);
        return new ResultPage<PublicTournamentDto>([.. items.Select(t => new PublicTournamentDto(t.Id, PublicSupport.Name(t, q.Language), t.Sport, t.StartsOn, t.EndsOn, t.Teams.Count, t.Version))], q.Page, q.PageSize, total);
    }
}

/// <summary>A published tournament's id, the numbers of its matches that have a page of their own (two teams known, not a bye), in order, and the ids of its teams (each has a team page), in order.</summary>
public sealed record PublicTournamentMatches(int Id, IReadOnlyList<int> Numbers, IReadOnlyList<int>? Teams = null);

/// <summary>The published tournaments (newest first, as the list) with their matches' numbers: what the site's sitemap needs, a page of tournaments at a time.</summary>
public sealed record ListPublicMatchesQuery(int Page = 1, int PageSize = 20) : IQuery<Result<ResultPage<PublicTournamentMatches>>>;

public sealed class ListPublicMatchesHandler(IReadRepository<Competition> tournaments, IReadRepository<Stage> stages, IOptions<TournamentOptions> options)
    : IQueryHandler<ListPublicMatchesQuery, Result<ResultPage<PublicTournamentMatches>>>
{
    public async ValueTask<Result<ResultPage<PublicTournamentMatches>>> Handle(ListPublicMatchesQuery q, CancellationToken ct)
    {
        var paging = Checks.Page(q.Page, q.PageSize, options.Value.MaxPageSize);
        if (!paging.IsSuccess) return paging.As<ResultPage<PublicTournamentMatches>>();
        var spec = new PublishedCompetitionsPageSpec(q.Page, q.PageSize);
        var items = await tournaments.ListAsync(spec, ct);
        var total = await tournaments.CountAsync(spec, ct);
        var result = new List<PublicTournamentMatches>();
        foreach (var t in items)
        {
            var saved = await stages.ListAsync(new StagesReadSpec(t.Id), ct);
            var numbers = saved.SelectMany(s => s.Matches).Where(m => !m.IsBye && m.HomeTeamId is not null && m.AwayTeamId is not null)
                .Select(m => m.Number).Distinct().Order().ToList();
            result.Add(new PublicTournamentMatches(t.Id, numbers, [.. t.Teams.Select(p => p.TeamId).Distinct().Order()]));
        }
        return new ResultPage<PublicTournamentMatches>(result, q.Page, q.PageSize, total);
    }
}

/// <summary>One published tournament as finished HTML fragments. A draft answers exactly like a tournament that does not exist.</summary>
public sealed record GetPublicTournamentQuery(int Id, string? Language, bool ArabicDigits = false) : IQuery<Result<PublicTournamentPage>>;

public sealed class GetPublicTournamentHandler(IReadRepository<Competition> tournaments, IReadRepository<Stage> stages, IReadRepository<Team> teams, IReportSource reportSource)
    : IQueryHandler<GetPublicTournamentQuery, Result<PublicTournamentPage>>
{
    public async ValueTask<Result<PublicTournamentPage>> Handle(GetPublicTournamentQuery q, CancellationToken ct)
    {
        var language = PublicSupport.CheckLanguage(q.Language);
        if (!language.IsSuccess) return Result<PublicTournamentPage>.Invalid(language.ValidationErrors);
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(q.Id), ct);
        if (tournament is null || !tournament.Published) return Result<PublicTournamentPage>.NotFound(Checks.NotFound("Tournament", q.Id));

        var saved = await stages.ListAsync(new StagesReadSpec(q.Id), ct);
        var names = await FixturePlans.Names(teams, tournament, ct);
        var plan = new FixturePlanDto(q.Id, saved.Count > 0, [.. saved.Select(FixturePlans.ToDto)], names);
        var html = new PublicHtml(q.Language!, q.ArabicDigits, plan, await PublicSupport.ReportsAsync(reportSource, plan, q.Language, ct));

        var sections = new Dictionary<string, string> { ["teams"] = html.TeamsList(names) };
        var tables = StandingsBuilder.Build(tournament, saved);
        if (tables.Count > 0) sections["standings"] = html.Standings(tables);
        var rounds = plan.Stages.Where(s => s.Kind != "knockout").ToList();
        if (rounds.Count > 0) sections["fixtures"] = html.Fixtures(rounds);
        if (plan.Stages.FirstOrDefault(s => s.Kind == "knockout") is { } knockout) sections["bracket"] = html.Bracket(knockout);
        if (MatchStats.Build(saved).Scorers is { Count: > 0 } scorers) sections["scorers"] = html.Scorers(scorers);

        var scheduled = plan.Stages.SelectMany(st => st.Matches)
            .Where(m => !m.IsBye && m.KickoffAt is not null && m.HomeTeamId is not null && m.AwayTeamId is not null)
            .OrderBy(m => m.KickoffAt).ThenBy(m => m.Number)
            .Select(m => new PublicMatchDto(m.Id, m.Round, html.TeamName(m.HomeTeamId!.Value), html.TeamName(m.AwayTeamId!.Value), m.KickoffAt!.Value, m.HomeScore, m.AwayScore, m.Number)).ToList();

        return new PublicTournamentPage(tournament.Id, PublicSupport.Name(tournament, q.Language), tournament.Sport, tournament.StartsOn, tournament.EndsOn, PublicSupport.Stamp(tournament, saved), sections, scheduled,
            [.. tournament.Teams.Select(p => p.TeamId).Distinct().Order()]);
    }
}

/// <summary>
/// The match a Content post is the report of (the public id the match links). Not found when no match links it, when its
/// tournament is not published, or when the match has no two known teams. The public id is looked up as given, never searched.
/// </summary>
public sealed record GetPublicReportMatchQuery(string ReportPublicId, string? Language) : IQuery<Result<PublicReportMatch>>;

public sealed class GetPublicReportMatchHandler(IReadRepository<Competition> tournaments, IReadRepository<Stage> stages, IReadRepository<Team> teams)
    : IQueryHandler<GetPublicReportMatchQuery, Result<PublicReportMatch>>
{
    public const int MaxIdLength = 64;

    public async ValueTask<Result<PublicReportMatch>> Handle(GetPublicReportMatchQuery q, CancellationToken ct)
    {
        var language = PublicSupport.CheckLanguage(q.Language);
        if (!language.IsSuccess) return Result<PublicReportMatch>.Invalid(language.ValidationErrors);
        var id = q.ReportPublicId?.Trim() ?? "";
        if (id.Length is 0 or > MaxIdLength) return Result<PublicReportMatch>.NotFound("No match has this report.");

        var stage = await stages.FirstOrDefaultAsync(new StageOfReportSpec(id), ct);
        var match = stage?.Matches.FirstOrDefault(m => m.ReportPublicId == id);
        if (stage is null || match is null || match.IsBye || match.HomeTeamId is not int home || match.AwayTeamId is not int away)
            return Result<PublicReportMatch>.NotFound("No match has this report.");
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(stage.TournamentId), ct);
        if (tournament is null || !tournament.Published) return Result<PublicReportMatch>.NotFound("No match has this report.");

        var names = await FixturePlans.Names(teams, tournament, ct);
        var plan = new FixturePlanDto(tournament.Id, true, [], names);
        var html = new PublicHtml(q.Language!, false, plan, new Dictionary<string, ReportLink>());
        return new PublicReportMatch(tournament.Id, PublicSupport.Name(tournament, q.Language), match.Id, html.TeamName(home), html.TeamName(away),
            match.HomeScore, match.AwayScore, match.KickoffAt);
    }
}

/// <summary>One team's page in a published tournament: its place and its matches.</summary>
public sealed record GetPublicTeamQuery(int TournamentId, int TeamId, string? Language, bool ArabicDigits = false) : IQuery<Result<PublicTeamPage>>;

public sealed class GetPublicTeamHandler(IReadRepository<Competition> tournaments, IReadRepository<Stage> stages, IReadRepository<Team> teams, IReadRepository<Player> players, IReportSource reportSource)
    : IQueryHandler<GetPublicTeamQuery, Result<PublicTeamPage>>
{
    public async ValueTask<Result<PublicTeamPage>> Handle(GetPublicTeamQuery q, CancellationToken ct)
    {
        var language = PublicSupport.CheckLanguage(q.Language);
        if (!language.IsSuccess) return Result<PublicTeamPage>.Invalid(language.ValidationErrors);
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(q.TournamentId), ct);
        if (tournament is null || !tournament.Published || tournament.Teams.All(t => t.TeamId != q.TeamId))
            return Result<PublicTeamPage>.NotFound(Checks.NotFound("Team", q.TeamId));

        var saved = await stages.ListAsync(new StagesReadSpec(q.TournamentId), ct);
        var names = await FixturePlans.Names(teams, tournament, ct);
        var plan = new FixturePlanDto(q.TournamentId, saved.Count > 0, [.. saved.Select(FixturePlans.ToDto)], names);
        var html = new PublicHtml(q.Language!, q.ArabicDigits, plan, await PublicSupport.ReportsAsync(reportSource, plan, q.Language, ct));
        var table = StandingsBuilder.Build(tournament, saved).FirstOrDefault(t => t.Rows.Any(r => r.TeamId == q.TeamId));
        var participant = tournament.Teams.First(t => t.TeamId == q.TeamId);
        var played = participant.Squad.Count == 0 ? [] : await PublicLineups.MinutesOfTeamAsync(stages, tournament, q.TeamId, ct);
        var squad = participant.Squad.Count == 0 ? [] : SquadViews.Members(participant, await players.ListAsync(new PlayersOfTeamSpec(q.TeamId), ct))
            .Select(m => new PublicSquadMember(PublicSupport.IsArabic(q.Language) || string.IsNullOrEmpty(m.NameEn) ? m.NameAr : m.NameEn, m.ShirtNumber, m.Position,
                played.TryGetValue(m.PlayerId, out var p) ? p.Minutes : null, played.TryGetValue(m.PlayerId, out p) ? p.Appearances : null)).ToList();
        return new PublicTeamPage(q.TournamentId, q.TeamId, html.TeamName(q.TeamId), PublicSupport.Stamp(tournament, saved), html.Team(q.TeamId, table, plan.Stages, squad), squad);
    }
}

/// <summary>A finished HTML fragment for a widget of the public site (Module.Widgets): no page around it.</summary>
public sealed record PublicFragment(int TournamentId, int Stamp, string Html);

/// <summary>
/// The top <paramref name="Limit"/> rows of each table (<c>standings</c>), the next <paramref name="Limit"/> matches not yet
/// played (<c>next</c>), or the top scorers (<c>scorers</c>), of one team when <paramref name="TeamId"/> is given. Not found for a draft, unknown tournament or
/// team, and for "next" when nothing is left to play.
/// </summary>
public sealed record GetPublicWidgetQuery(int TournamentId, string Kind, string? Language, int Limit = 5, int? TeamId = null, bool ArabicDigits = false) : IQuery<Result<PublicFragment>>;

public sealed class GetPublicWidgetHandler(IReadRepository<Competition> tournaments, IReadRepository<Stage> stages, IReadRepository<Team> teams)
    : IQueryHandler<GetPublicWidgetQuery, Result<PublicFragment>>
{
    public const int MaxLimit = 20;

    public async ValueTask<Result<PublicFragment>> Handle(GetPublicWidgetQuery q, CancellationToken ct)
    {
        var language = PublicSupport.CheckLanguage(q.Language);
        if (!language.IsSuccess) return Result<PublicFragment>.Invalid(language.ValidationErrors);
        if (q.Kind is not ("standings" or "next" or "scorers")) return Result<PublicFragment>.Invalid(new ValidationError("kind", "kind is standings, next or scorers."));
        if (q.Limit is < 1 or > MaxLimit) return Result<PublicFragment>.Invalid(new ValidationError("limit", $"limit is 1 to {MaxLimit}."));
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(q.TournamentId), ct);
        if (tournament is null || !tournament.Published || (q.TeamId is int t && tournament.Teams.All(x => x.TeamId != t)))
            return Result<PublicFragment>.NotFound(Checks.NotFound("Tournament", q.TournamentId));

        var saved = await stages.ListAsync(new StagesReadSpec(q.TournamentId), ct);
        var names = await FixturePlans.Names(teams, tournament, ct);
        var plan = new FixturePlanDto(q.TournamentId, saved.Count > 0, [.. saved.Select(FixturePlans.ToDto)], names);
        var html = new PublicHtml(q.Language!, q.ArabicDigits, plan);
        var stamp = PublicSupport.Stamp(tournament, saved);

        if (q.Kind == "scorers")
        {
            var scorers = MatchStats.Build(saved).Scorers;
            if (q.TeamId is int only) scorers = [.. scorers.Where(r => r.TeamId == only)];
            return scorers.Count == 0
                ? Result<PublicFragment>.NotFound("No goals yet.")
                : new PublicFragment(q.TournamentId, stamp, html.Scorers(scorers, q.Limit, heading: false));
        }

        if (q.Kind == "standings")
        {
            var tables = StandingsBuilder.Build(tournament, saved);
            if (q.TeamId is int team) tables = [.. tables.Where(x => x.Rows.Any(r => r.TeamId == team))];
            return tables.Count == 0
                ? Result<PublicFragment>.NotFound("No standings yet.")
                : new PublicFragment(q.TournamentId, stamp, html.Standings(tables, q.Limit, heading: false));
        }

        var next = plan.Stages.SelectMany(s => s.Matches.Select(m => (Stage: s, Match: m)))
            .Where(x => !x.Match.IsBye && x.Match.HomeScore is null && x.Match.HomeTeamId is not null && x.Match.AwayTeamId is not null
                        && (q.TeamId is null || x.Match.HomeTeamId == q.TeamId || x.Match.AwayTeamId == q.TeamId))
            .Take(q.Limit).ToList();
        return next.Count == 0 ? Result<PublicFragment>.NotFound("Nothing left to play.") : new PublicFragment(q.TournamentId, stamp, html.NextMatches(next));
    }
}

/// <summary>
/// One match's page in a published tournament, by its number: 404 for a draft, an unknown number, a bye, or a match whose teams are
/// not known yet (there is nothing to say about it).
/// </summary>
public sealed record GetPublicMatchQuery(int TournamentId, int Number, string? Language, bool ArabicDigits = false) : IQuery<Result<PublicMatchPage>>;

public sealed class GetPublicMatchHandler(IReadRepository<Competition> tournaments, IReadRepository<Stage> stages, IReadRepository<Team> teams, IReadRepository<Player> players, IReportSource reportSource)
    : IQueryHandler<GetPublicMatchQuery, Result<PublicMatchPage>>
{
    public async ValueTask<Result<PublicMatchPage>> Handle(GetPublicMatchQuery q, CancellationToken ct)
    {
        var language = PublicSupport.CheckLanguage(q.Language);
        if (!language.IsSuccess) return Result<PublicMatchPage>.Invalid(language.ValidationErrors);
        var tournament = await tournaments.FirstOrDefaultAsync(new CompetitionReadSpec(q.TournamentId), ct);
        if (tournament is null || !tournament.Published) return Result<PublicMatchPage>.NotFound(Checks.NotFound("Match", q.Number));

        var saved = await stages.ListAsync(new StagesReadSpec(q.TournamentId), ct);
        var names = await FixturePlans.Names(teams, tournament, ct);
        var plan = new FixturePlanDto(q.TournamentId, saved.Count > 0, [.. saved.Select(FixturePlans.ToDto)], names);
        var found = plan.Stages.SelectMany(s => s.Matches.Select(m => (Stage: s, Match: m))).FirstOrDefault(x => x.Match.Number == q.Number);
        var match = found.Match;
        if (match is null || match.IsBye || match.HomeTeamId is not int home || match.AwayTeamId is not int away)
            return Result<PublicMatchPage>.NotFound(Checks.NotFound("Match", q.Number));

        var html = new PublicHtml(q.Language!, q.ArabicDigits, plan, await PublicSupport.ReportsAsync(reportSource, plan, q.Language, ct));
        var lineups = await PublicLineups.BuildAsync(stages, players, tournament, match.Id, home, away, html, PublicSupport.IsArabic(q.Language), ct);
        return new PublicMatchPage(tournament.Id, PublicSupport.Name(tournament, q.Language), match.Number, html.TeamName(home), html.TeamName(away),
            match.HomeScore, match.AwayScore, match.KickoffAt, PublicSupport.Stamp(tournament, saved), html.MatchPage(found.Stage, match, lineups), lineups);
    }
}

/// <summary>Builds the public form of a match's line-ups: names in the page's language, shirt numbers as saved, minutes once there is a result.</summary>
internal static class PublicLineups
{
    /// <summary>
    /// The minutes and appearances of each player of a team over the finished matches of the tournament that have a line-up for it
    /// (derived on read, like everything about minutes). Empty when the sport works out no minutes or no match has a line-up.
    /// </summary>
    public static async Task<Dictionary<int, (int Minutes, int Appearances)>> MinutesOfTeamAsync(IReadRepository<Stage> stages, Competition tournament, int teamId, CancellationToken ct)
    {
        var sport = SportProfile.Get(tournament.Sport);
        var totals = new Dictionary<int, (int Minutes, int Appearances)>();
        if (sport.RegularMinutes is null) return totals;
        foreach (var match in (await stages.ListAsync(new StagesWithLineupsReadSpec(tournament.Id), ct)).SelectMany(s => s.Matches))
        {
            if (!match.HasResult || (match.HomeTeamId != teamId && match.AwayTeamId != teamId)) continue;
            foreach (var m in MinutesPlayed.Compute(sport, match, teamId))
            {
                var (minutes, appearances) = totals.GetValueOrDefault(m.PlayerId);
                totals[m.PlayerId] = (minutes + m.Minutes, appearances + 1);
            }
        }
        return totals;
    }

    public static async Task<PublicMatchLineups?> BuildAsync(IReadRepository<Stage> stages, IReadRepository<Player> players, Competition tournament, int matchId,
        int homeTeamId, int awayTeamId, PublicHtml html, bool arabic, CancellationToken ct)
    {
        var found = await stages.ListAsync(new StageOfMatchReadSpec(tournament.Id, matchId), ct);
        if (ResultSupport.Find(found, matchId) is not var (_, match) || match.Lineup.Count == 0) return null;
        var ids = match.Lineup.Select(e => e.PlayerId).Distinct().ToList();
        var roster = (await players.ListAsync(new PlayersByIdsSpec(ids), ct)).ToDictionary(p => p.Id);
        var sport = SportProfile.Get(tournament.Sport);

        string Name(int id) => roster.TryGetValue(id, out var p) ? arabic || string.IsNullOrEmpty(p.NameEn) ? p.NameAr : p.NameEn : "";
        PublicTeamLineup? Team(int teamId)
        {
            var entries = match.Lineup.Where(e => e.TeamId == teamId && roster.ContainsKey(e.PlayerId)).OrderBy(e => e.Order).ToList();
            if (entries.Count == 0) return null;
            var minutes = match.HasResult ? MinutesPlayed.Compute(sport, match, teamId).ToDictionary(m => m.PlayerId, m => m.Minutes) : [];
            PublicLineupPlayer[] Of(string role) => [.. entries.Where(e => e.Role == role).Select(e => new PublicLineupPlayer(Name(e.PlayerId), e.ShirtNumber, e.Captain, minutes.TryGetValue(e.PlayerId, out var m) ? m : null))];
            return new PublicTeamLineup(teamId, html.TeamName(teamId), Of(LineupRoles.Starter), Of(LineupRoles.Bench),
                [.. match.Substitutions.Where(s => s.TeamId == teamId && roster.ContainsKey(s.PlayerOffId) && roster.ContainsKey(s.PlayerOnId))
                    .OrderBy(s => s.Minute).ThenBy(s => s.Order).Select(s => new PublicSubstitution(s.Minute, Name(s.PlayerOffId), Name(s.PlayerOnId)))]);
        }
        var (home, away) = (Team(homeTeamId), Team(awayTeamId));
        return home is null && away is null ? null : new PublicMatchLineups(home, away);
    }
}

using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using soft.square.net.ModularBlazor.Abstractions.MudTail;
using soft.square.net.ModularBlazor.Abstractions.Shell;
using soft.square.net.Share.All.Localization;

namespace soft.square.net.Module.Tournament.Tests;

/// <summary>What every component test registers: the module's texts through the platform's own localizer, a fake API.</summary>
public abstract class TournamentTestContext : BunitContext
{
    protected FakeApi Api { get; } = new();

    protected TournamentTestContext()
    {
        // The host's localizer: each assembly's embedded i18n/{culture}.json, keys are the English texts.
        Services.AddSingleton<IStringLocalizerFactory>(new EmbeddedJsonStringLocalizerFactory());
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(factory);
        Services.AddScoped<MudTailRuntime>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<PageHeader>();
    }

    /// <summary>Runs <paramref name="test"/> with the UI in <paramref name="culture"/>, as a user who chose that language.</summary>
    protected static void InCulture(string culture, Action test)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            test();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}

/// <summary>The module's API: two teams and one tournament, answered from memory; every call is recorded.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public List<(string Method, string Path)> Calls { get; } = [];

    /// <summary>Team 4 has a roster (the same two players as team 1); off by default, so the other pages see no roster for it.</summary>
    public bool Team4HasRoster { get; set; }

    private const string Teams = """
        { "items": [
            { "id": 2, "nameAr": "الزمالك", "nameEn": "Zamalek", "shortName": "ZSC", "createdBy": "u1", "createdAt": "2026-12-01T09:00:00Z", "updatedAt": "2026-12-01T09:00:00Z", "version": 0 },
            { "id": 1, "nameAr": "الأهلي", "nameEn": "Al Ahly", "shortName": "ALA", "createdBy": "u1", "createdAt": "2026-11-30T09:00:00Z", "updatedAt": "2026-11-30T09:00:00Z", "version": 3 }
          ], "page": 1, "pageSize": 20, "total": 2 }
        """;

    private const string Team1 = """
        { "id": 1, "nameAr": "الأهلي", "nameEn": "Al Ahly", "shortName": "ALA", "createdBy": "u1", "createdAt": "2026-11-30T09:00:00Z", "updatedAt": "2026-11-30T09:00:00Z", "version": 3 }
        """;

    private const string Squad = """
        { "tournamentId": 8, "teamId": 1, "members": [ { "playerId": 5, "nameAr": "محمد الشناوي", "nameEn": "Mohamed El Shenawy", "shirtNumber": 1, "position": "goalkeeper" } ] }
        """;

    private const string Players = """
        [ { "id": 5, "teamId": 1, "nameAr": "محمد الشناوي", "nameEn": "Mohamed El Shenawy", "shirtNumber": 1, "position": "goalkeeper", "updatedAt": "2026-12-01T09:00:00Z", "version": 0 },
          { "id": 6, "teamId": 1, "nameAr": "حسين الشحات", "nameEn": "", "shirtNumber": null, "position": "", "updatedAt": "2026-12-01T09:00:00Z", "version": 2 } ]
        """;

    private const string Tournaments = """
        { "items": [
            { "id": 7, "nameAr": "الدوري", "nameEn": "League", "sport": "football", "startsOn": "2027-01-01", "endsOn": null, "published": false,
              "teamCount": 2, "teams": [], "createdBy": "u1", "createdAt": "2026-12-01T09:00:00Z", "updatedAt": "2026-12-01T09:00:00Z", "version": 2 }
          ], "page": 1, "pageSize": 20, "total": 1 }
        """;

    private const string Sports = """
        [ { "key": "football", "scoreUnit": "goals", "allowsDraw": true, "winPoints": 3, "drawPoints": 1, "lossPoints": 0, "hasExtraTime": true, "hasPenalties": true, "sideSize": 11, "maxBench": 12, "maxSubstitutions": 5 },
          { "key": "basketball", "scoreUnit": "points", "allowsDraw": false, "winPoints": 2, "drawPoints": 0, "lossPoints": 1, "hasExtraTime": true, "hasPenalties": false } ]
        """;

    // Match 11 of tournament 8: team 1 announced one starter (player 5, the captain, 90 minutes), team 4 nothing. The match is at version 4 for the line-up.
    private const string Lineup = """
        { "tournamentId": 8, "matchId": 11, "version": 4, "hasResult": true,
          "home": { "teamId": 1, "starters": [ { "playerId": 5, "nameAr": "محمد الشناوي", "nameEn": "Mohamed El Shenawy", "shirtNumber": 1, "position": "goalkeeper", "captain": true } ],
                    "bench": [], "substitutions": [], "minutes": [ { "playerId": 5, "from": 0, "to": 90, "minutes": 90 } ] },
          "away": { "teamId": 4, "starters": [], "bench": [], "substitutions": [], "minutes": [] } }
        """;

    private const string ContentCategories = """
        [ { "id": "c-sport", "pressId": "p1", "name": "Sport", "nameEn": "Sport", "nameAr": "رياضة" },
          { "id": "c-news", "pressId": "p1", "name": "News", "nameEn": "News", "nameAr": "" } ]
        """;

    private const string Tournament = """
        { "id": 7, "nameAr": "الدوري", "nameEn": "League", "sport": "football", "startsOn": null, "endsOn": null, "published": false,
          "teamCount": 4, "teams": [], "createdBy": "u1", "createdAt": "2026-12-01T09:00:00Z", "updatedAt": "2026-12-01T09:00:00Z", "version": 5 }
        """;

    private const string NoFixtures = """{ "tournamentId": 7, "saved": false, "stages": [], "teams": [] }""";

    private const string Plan = """
        { "tournamentId": 7, "saved": false,
          "teams": [ { "teamId": 1, "nameAr": "الأهلي", "nameEn": "Al Ahly", "shortName": "ALA" }, { "teamId": 2, "nameAr": "الزمالك", "nameEn": "Zamalek", "shortName": "ZSC" },
                     { "teamId": 3, "nameAr": "بيراميدز", "nameEn": "Pyramids", "shortName": "PYR" }, { "teamId": 4, "nameAr": "المصري", "nameEn": "Masry", "shortName": "MSR" } ],
          "stages": [ { "kind": "knockout", "order": 1, "legs": 1, "rounds": 2, "matches": [
            { "round": 1, "number": 1, "tie": 1, "leg": 1, "group": null, "homeTeamId": 1, "awayTeamId": 4, "homeSource": null, "awaySource": null, "isBye": false },
            { "round": 1, "number": 2, "tie": 2, "leg": 1, "group": null, "homeTeamId": 2, "awayTeamId": 3, "homeSource": null, "awaySource": null, "isBye": false },
            { "round": 2, "number": 3, "tie": 3, "leg": 1, "group": null, "homeTeamId": null, "awayTeamId": null, "homeSource": "winner:1", "awaySource": "winner:2", "isBye": false } ] } ] }
        """;

    // Tournament 8: a four-team league with one match played, and a two-team knockout final waiting for its teams.
    private const string Teams4 = """
        "teams": [ { "teamId": 1, "nameAr": "الأهلي", "nameEn": "Al Ahly", "shortName": "ALA" }, { "teamId": 2, "nameAr": "الزمالك", "nameEn": "Zamalek", "shortName": "ZSC" },
                   { "teamId": 3, "nameAr": "بيراميدز", "nameEn": "Pyramids", "shortName": "PYR" }, { "teamId": 4, "nameAr": "المصري", "nameEn": "Masry", "shortName": "MSR" } ]
        """;

    private static readonly string SavedPlan = "{ \"tournamentId\": 8, \"saved\": true, " + Teams4 + """
        , "stages": [
          { "kind": "league", "order": 1, "legs": 1, "rounds": 3, "matches": [
            { "round": 1, "number": 1, "tie": 1, "leg": 1, "group": null, "homeTeamId": 1, "awayTeamId": 4, "homeSource": null, "awaySource": null, "isBye": false, "id": 11, "version": 1, "homeScore": 2, "awayScore": 1, "homePenalties": null, "awayPenalties": null },
            { "round": 1, "number": 2, "tie": 2, "leg": 1, "group": null, "homeTeamId": 2, "awayTeamId": 3, "homeSource": null, "awaySource": null, "isBye": false, "id": 12, "version": 0, "homeScore": null, "awayScore": null, "homePenalties": null, "awayPenalties": null } ] },
          { "kind": "knockout", "order": 2, "legs": 1, "rounds": 1, "matches": [
            { "round": 1, "number": 1, "tie": 1, "leg": 1, "group": null, "homeTeamId": null, "awayTeamId": null, "homeSource": "group:A:1", "awaySource": "group:B:1", "isBye": false, "id": 13, "version": 0, "homeScore": null, "awayScore": null, "homePenalties": null, "awayPenalties": null } ] } ] }
        """;

    // Tournament 9: a four-team knockout over two legs: a semi-final tie (matches 1 and 2) and a one-match final that already has its teams.
    private static readonly string TwoLegPlan = "{ \"tournamentId\": 9, \"saved\": true, " + Teams4 + """
        , "stages": [
          { "kind": "knockout", "order": 1, "legs": 2, "rounds": 2, "awayGoals": true, "matches": [
            { "round": 1, "number": 1, "tie": 1, "leg": 1, "group": null, "homeTeamId": 1, "awayTeamId": 4, "homeSource": null, "awaySource": null, "isBye": false, "id": 21, "version": 0, "homeScore": null, "awayScore": null, "homePenalties": null, "awayPenalties": null },
            { "round": 1, "number": 2, "tie": 1, "leg": 2, "group": null, "homeTeamId": 4, "awayTeamId": 1, "homeSource": null, "awaySource": null, "isBye": false, "id": 22, "version": 0, "homeScore": null, "awayScore": null, "homePenalties": null, "awayPenalties": null },
            { "round": 2, "number": 3, "tie": 2, "leg": 1, "group": null, "homeTeamId": 1, "awayTeamId": 2, "homeSource": null, "awaySource": null, "isBye": false, "id": 23, "version": 0, "homeScore": null, "awayScore": null, "homePenalties": null, "awayPenalties": null } ] } ] }
        """;

    private static readonly string Standings = "{ \"tournamentId\": 8, \"sport\": \"football\", " + Teams4 + """
        , "tables": [ { "stageOrder": 1, "kind": "league", "group": null, "rows": [
            { "rank": 1, "teamId": 1, "played": 1, "won": 1, "drawn": 0, "lost": 0, "goalsFor": 2, "goalsAgainst": 1, "goalDifference": 1, "points": 3 },
            { "rank": 2, "teamId": 2, "played": 0, "won": 0, "drawn": 0, "lost": 0, "goalsFor": 0, "goalsAgainst": 0, "goalDifference": 0, "points": 0 },
            { "rank": 3, "teamId": 3, "played": 0, "won": 0, "drawn": 0, "lost": 0, "goalsFor": 0, "goalsAgainst": 0, "goalDifference": 0, "points": 0 },
            { "rank": 4, "teamId": 4, "played": 1, "won": 0, "drawn": 0, "lost": 1, "goalsFor": 1, "goalsAgainst": 2, "goalDifference": -1, "points": 0 } ] } ] }
        """;

    private static readonly string Scorers = "{ \"tournamentId\": 8, " + Teams4 + """
        , "scorers": [ { "rank": 1, "player": "Ali", "teamId": 1, "goals": 2, "penalties": 1, "assists": 0 }, { "rank": 2, "player": "Omar", "teamId": 4, "goals": 1, "penalties": 0, "assists": 1 } ],
          "discipline": [ { "player": "Omar", "teamId": 4, "yellow": 1, "red": 0 } ] }
        """;

    private const string EventsOfMatch11 = "\"events\": [ { \"kind\": \"goal\", \"teamId\": 1, \"minute\": 12, \"player\": \"Ali\", \"assist\": \"Sami\" }, { \"kind\": \"yellow\", \"teamId\": 4, \"minute\": 33, \"player\": \"Omar\" } ],";

    public string? LastBody { get; private set; }

    /// <summary>When set, tournament 8 is served with the "make a draft report" switch on, in this Content category.</summary>
    public string? AutoReportCategory { get; set; }

    /// <summary>When set, Content refuses to make the draft report (403), as for someone without the author right.</summary>
    public bool ContentRefuses { get; set; }

    /// <summary>When set, Content does not answer at all (404), as when the module is not installed.</summary>
    public bool ContentMissing { get; set; }

    /// <summary>The body of the last request to make a post in Content.</summary>
    public string? PostedReport { get; private set; }

    /// <summary>When set, match 11 is served with a goal and a card listed.</summary>
    public bool EventsListed { get; set; }

    /// <summary>When set, match 11 is served with this report linked.</summary>
    public string? ReportOfMatch11 { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content is not null) LastBody = await request.Content.ReadAsStringAsync(cancellationToken);
        if (request.RequestUri!.AbsolutePath == "/api/content/posts" && request.Method == HttpMethod.Post) PostedReport = LastBody;
        return Answer(request);
    }

    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        var path = request.RequestUri!.PathAndQuery;
        Calls.Add((request.Method.Method, path));
        if (path == "/api/tournament/tournaments/8/fixtures")
        {
            var plan = ReportOfMatch11 is null ? SavedPlan : SavedPlan.Replace("\"id\": 11, \"version\": 1,", $"\"id\": 11, \"version\": 1, \"reportPublicId\": \"{ReportOfMatch11}\",");
            return Json(EventsListed ? plan.Replace("\"id\": 11, \"version\": 1,", "\"id\": 11, \"version\": 1, " + EventsOfMatch11) : plan);
        }
        if (path == "/api/tournament/tournaments/9/fixtures") return Json(TwoLegPlan);
        if (path == "/api/tournament/tournaments/9/standings") return Json(Standings);
        if (path == "/api/tournament/tournaments/9/scorers") return Json(Scorers);
        if (path == "/api/tournament/tournaments/8/scorers") return Json(Scorers);
        if (path == "/api/tournament/tournaments/8/matches/11/events" && request.Method == HttpMethod.Put) return Json(SavedPlan);
        if (path == "/api/tournament/tournaments/8/standings") return Json(Standings);
        if (path == "/api/tournament/tournaments/8/matches/12/result" && request.Method == HttpMethod.Put)
            return Json(AutoReportCategory is null ? SavedPlan
                : SavedPlan.Replace("\"id\": 12, \"version\": 0, \"homeScore\": null, \"awayScore\": null", "\"id\": 12, \"version\": 1, \"homeScore\": 3, \"awayScore\": 1"));
        if (path == "/api/tournament/tournaments/8/matches/12/report" && request.Method == HttpMethod.Put) return Json(SavedPlan);
        if (path == "/api/tournament/tournaments/8" && AutoReportCategory is not null)
            return Json(Tournament.Replace("\"id\": 7,", "\"id\": 8,").Replace("\"version\": 5 }", $"\"version\": 5, \"autoReport\": true, \"reportCategoryId\": \"{AutoReportCategory}\" }}"));
        if (path == "/api/content/posts" && request.Method == HttpMethod.Post)
            return ContentRefuses ? new HttpResponseMessage(HttpStatusCode.Forbidden)
                : new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent("{ \"id\": 5, \"publicId\": \"rep-abc\" }", Encoding.UTF8, "application/json") };
        if (path == "/api/content/categories") return ContentMissing ? new HttpResponseMessage(HttpStatusCode.NotFound) : Json(ContentCategories);
        if (path == "/api/tournament/tournaments/7/report-settings" && request.Method == HttpMethod.Put)
            return Json(Tournament.Replace("\"version\": 5 }", "\"version\": 6, \"autoReport\": true, \"reportCategoryId\": \"c-sport\" }"));
        if (path == "/api/tournament/tournaments/8/matches/12/live" && request.Method == HttpMethod.Put) return Json(SavedPlan);
        if (path == "/api/tournament/tournaments/8/matches/11/report" && request.Method == HttpMethod.Put) return Json(SavedPlan);
        return AnswerOthers(request, path);
    }

    private HttpResponseMessage AnswerOthers(HttpRequestMessage request, string path)
    {
        var answer = path.StartsWith("/api/tournament/teams?", StringComparison.Ordinal) ? Json(Teams)
            : path == "/api/tournament/teams/1" && request.Method == HttpMethod.Get ? Json(Team1)
            : path == "/api/tournament/teams/1/players" && request.Method == HttpMethod.Get ? Json(Players)
            : path == "/api/tournament/teams/1/players" && request.Method == HttpMethod.Post ? new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent("{ \"id\": 7, \"teamId\": 1, \"nameAr\": \"x\", \"nameEn\": \"\", \"shirtNumber\": null, \"position\": \"\", \"updatedAt\": \"2026-12-01T09:00:00Z\", \"version\": 0 }", Encoding.UTF8, "application/json") }
            : path == "/api/tournament/teams/1/players/import" && request.Method == HttpMethod.Post ? Json(Players)
            : path == "/api/tournament/tournaments/8/teams/1/squad" && request.Method == HttpMethod.Get ? Json(Squad)
            : path == "/api/tournament/tournaments/8/teams/4/squad" && request.Method == HttpMethod.Get ? Json("""{ "tournamentId": 8, "teamId": 4, "members": [] }""")
            : path == "/api/tournament/teams/4/players" && request.Method == HttpMethod.Get && Team4HasRoster ? Json(Players)
            : path == "/api/tournament/tournaments/8/matches/11/lineup" && request.Method == HttpMethod.Get ? Json(Lineup)
            : path.StartsWith("/api/tournament/tournaments/8/matches/11/lineup/", StringComparison.Ordinal) && request.Method == HttpMethod.Put ? Json(Lineup.Replace("\"version\": 4", "\"version\": 5"))
            : path == "/api/tournament/tournaments/8" ? Json(Tournament.Replace("\"id\": 7,", "\"id\": 8,"))
            : path == "/api/tournament/tournaments/8/teams/1/squad" && request.Method == HttpMethod.Put ? Json(Squad)
            : path.StartsWith("/api/tournament/tournaments?", StringComparison.Ordinal) ? Json(Tournaments)
            : path == "/api/tournament/tournaments/sports" ? Json(Sports)
            : path == "/api/tournament/tournaments/7" ? Json(Tournament)
            : path == "/api/tournament/tournaments/7/fixtures" && request.Method == HttpMethod.Get ? Json(NoFixtures)
            : path == "/api/tournament/tournaments/7/fixtures/preview" ? Json(Plan)
            : new HttpResponseMessage(HttpStatusCode.NotFound);
        return answer;
    }

    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };
}

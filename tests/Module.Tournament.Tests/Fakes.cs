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

    private const string Teams = """
        { "items": [
            { "id": 2, "nameAr": "الزمالك", "nameEn": "Zamalek", "shortName": "ZSC", "createdBy": "u1", "createdAt": "2026-12-01T09:00:00Z", "updatedAt": "2026-12-01T09:00:00Z", "version": 0 },
            { "id": 1, "nameAr": "الأهلي", "nameEn": "Al Ahly", "shortName": "ALA", "createdBy": "u1", "createdAt": "2026-11-30T09:00:00Z", "updatedAt": "2026-11-30T09:00:00Z", "version": 3 }
          ], "page": 1, "pageSize": 20, "total": 2 }
        """;

    private const string Tournaments = """
        { "items": [
            { "id": 7, "nameAr": "الدوري", "nameEn": "League", "sport": "football", "startsOn": "2027-01-01", "endsOn": null, "published": false,
              "teamCount": 2, "teams": [], "createdBy": "u1", "createdAt": "2026-12-01T09:00:00Z", "updatedAt": "2026-12-01T09:00:00Z", "version": 2 }
          ], "page": 1, "pageSize": 20, "total": 1 }
        """;

    private const string Sports = """
        [ { "key": "football", "scoreUnit": "goals", "allowsDraw": true, "winPoints": 3, "drawPoints": 1, "lossPoints": 0, "hasExtraTime": true, "hasPenalties": true },
          { "key": "basketball", "scoreUnit": "points", "allowsDraw": false, "winPoints": 2, "drawPoints": 0, "lossPoints": 1, "hasExtraTime": true, "hasPenalties": false } ]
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

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.PathAndQuery;
        Calls.Add((request.Method.Method, path));
        var answer = path.StartsWith("/api/tournament/teams?", StringComparison.Ordinal) ? Json(Teams)
            : path.StartsWith("/api/tournament/tournaments?", StringComparison.Ordinal) ? Json(Tournaments)
            : path == "/api/tournament/tournaments/sports" ? Json(Sports)
            : path == "/api/tournament/tournaments/7" ? Json(Tournament)
            : path == "/api/tournament/tournaments/7/fixtures" && request.Method == HttpMethod.Get ? Json(NoFixtures)
            : path == "/api/tournament/tournaments/7/fixtures/preview" ? Json(Plan)
            : new HttpResponseMessage(HttpStatusCode.NotFound);
        return Task.FromResult(answer);
    }

    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };
}

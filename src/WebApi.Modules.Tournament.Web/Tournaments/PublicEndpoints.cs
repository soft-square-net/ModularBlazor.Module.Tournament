using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Public;

namespace soft.square.net.WebApi.Modules.Tournament.Web.Tournaments;

/// <summary>
/// The anonymous public API, under /public (tenant from the host or <c>X-Tenant</c>): only published tournaments, as finished
/// HTML fragments in the asked language. A draft or unknown tournament is a 404 problem. Answers are <c>no-store</c>: Module.Site
/// caches by the <c>stamp</c> in each answer, which grows with every change and every result. Arabic-Indic digits: <c>digits=arabic</c>.
/// </summary>
public static class PublicEndpoints
{
    public static void Map(IEndpointRouteBuilder pub)
    {
        pub.MapGet("/tournaments", async (HttpContext http, ISender sender, CancellationToken ct, string? lang = null, int page = 1, int pageSize = 20) =>
            {
                http.Response.Headers.CacheControl = "no-store";
                return (await sender.Send(new ListPublicTournamentsQuery(lang, page, pageSize), ct)).ToOkResult();
            })
            .AllowAnonymous().WithName("Tournament_PublicList").WithSummary("The published tournaments, newest first.");

        pub.MapGet("/matches", async (HttpContext http, ISender sender, CancellationToken ct, int page = 1, int pageSize = 20) =>
            {
                http.Response.Headers.CacheControl = "no-store";
                return (await sender.Send(new ListPublicMatchesQuery(page, pageSize), ct)).ToOkResult();
            })
            .AllowAnonymous().WithName("Tournament_PublicMatches").WithSummary("The published tournaments, newest first, each with the numbers of its matches that have a page of their own.");

        pub.MapGet("/tournaments/{id:int}", async (HttpContext http, int id, ISender sender, CancellationToken ct, string? lang = null, string? digits = null) =>
            {
                http.Response.Headers.CacheControl = "no-store";
                return (await sender.Send(new GetPublicTournamentQuery(id, lang, string.Equals(digits, "arabic", StringComparison.OrdinalIgnoreCase)), ct)).ToOkResult();
            })
            .AllowAnonymous().WithName("Tournament_PublicGet").WithSummary("A published tournament: teams, standings, fixtures and bracket as HTML fragments.");

        pub.MapGet("/tournaments/{id:int}/widgets/{kind}", async (HttpContext http, int id, string kind, ISender sender, CancellationToken ct, string? lang = null, int limit = 5, int? team = null, string? digits = null) =>
            {
                http.Response.Headers.CacheControl = "no-store";
                return (await sender.Send(new GetPublicWidgetQuery(id, kind, lang, limit, team, string.Equals(digits, "arabic", StringComparison.OrdinalIgnoreCase)), ct)).ToOkResult();
            })
            .AllowAnonymous().WithName("Tournament_PublicWidget").WithSummary("A fragment for a widget of the public site: the top rows of the standings, the next matches, or the top scorers.");

        pub.MapGet("/reports/{reportId}/match", async (HttpContext http, string reportId, ISender sender, CancellationToken ct, string? lang = null) =>
            {
                http.Response.Headers.CacheControl = "no-store";
                return (await sender.Send(new GetPublicReportMatchQuery(reportId, lang ?? "ar"), ct)).ToOkResult();
            })
            .AllowAnonymous().WithName("Tournament_PublicReportMatch").WithSummary("The match a report (a Content post's public id) is linked to, with its tournament.");

        pub.MapGet("/tournaments/{id:int}/matches/{number:int}", async (HttpContext http, int id, int number, ISender sender, CancellationToken ct, string? lang = null, string? digits = null) =>
            {
                http.Response.Headers.CacheControl = "no-store";
                return (await sender.Send(new GetPublicMatchQuery(id, number, lang, string.Equals(digits, "arabic", StringComparison.OrdinalIgnoreCase)), ct)).ToOkResult();
            })
            .AllowAnonymous().WithName("Tournament_PublicMatch").WithSummary("One match's page in a published tournament: teams, score, kickoff and its goals and cards as HTML.");

        pub.MapGet("/tournaments/{id:int}/teams/{teamId:int}", async (HttpContext http, int id, int teamId, ISender sender, CancellationToken ct, string? lang = null, string? digits = null) =>
            {
                http.Response.Headers.CacheControl = "no-store";
                return (await sender.Send(new GetPublicTeamQuery(id, teamId, lang, string.Equals(digits, "arabic", StringComparison.OrdinalIgnoreCase)), ct)).ToOkResult();
            })
            .AllowAnonymous().WithName("Tournament_PublicTeam").WithSummary("One team's page in a published tournament.");
    }
}

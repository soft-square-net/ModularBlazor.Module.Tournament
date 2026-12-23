using System.Net.Http.Json;

namespace soft.square.net.Module.Tournament;

/// <summary>A Content category, as much of it as the tournament pages read (Content is optional, so its types are copied, never referenced).</summary>
public sealed record ContentCategory(string Id, string Name, string NameEn, string NameAr)
{
    /// <summary>The name to show: Arabic when there is one.</summary>
    public string Label => !string.IsNullOrWhiteSpace(NameAr) ? NameAr : !string.IsNullOrWhiteSpace(NameEn) ? NameEn : Name;
}

/// <summary>The body of Content's <c>POST /api/content/posts</c> that the automatic match report needs.</summary>
internal sealed record NewReportPost(string CategoryId, string Title, string Body, string PostKind, string IdempotencyKey);

/// <summary>What the automatic match report reads back of the new post: its public id.</summary>
internal sealed record CreatedReportPost(string PublicId);

/// <summary>
/// The two calls the tournament pages make on Module.Content through the gateway (the host's "WebApi" client): the category list for
/// the report settings and the new draft post of a match report. The post is made as the signed-in person, so Content's own rights apply.
/// </summary>
internal static class ContentLink
{
    public const string ReportKind = "post.match-report";

    public static async Task<IReadOnlyList<ContentCategory>> CategoriesAsync(HttpClient http, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<List<ContentCategory>>("api/content/categories", ct) ?? [];

    /// <summary>
    /// Makes the draft report of one match and returns its public id. The idempotency key (tournament and match) makes a repeat,
    /// such as a result saved twice, return the post made first instead of a second one.
    /// </summary>
    public static async Task<string> CreateReportAsync(HttpClient http, string categoryId, string title, int tournamentId, int matchId, CancellationToken ct = default)
    {
        var request = new NewReportPost(categoryId, title, "", ReportKind, $"tournament-{tournamentId}-match-{matchId}");
        using var response = await http.PostAsJsonAsync("api/content/posts", request, ct);
        response.EnsureSuccessStatusCode();
        var post = await response.Content.ReadFromJsonAsync<CreatedReportPost>(ct);
        return post?.PublicId is { Length: > 0 } id ? id : throw new InvalidOperationException("Content made the post but sent no public id.");
    }
}

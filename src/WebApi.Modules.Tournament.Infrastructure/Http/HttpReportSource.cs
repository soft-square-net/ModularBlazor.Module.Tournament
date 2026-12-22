using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Public;

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Http;

/// <summary>
/// <see cref="IReportSource"/> over Content's anonymous <c>/api/content/public/{publicId}?culture=</c>, through the gateway
/// (<c>Tournament:ApiBaseUrl</c>) with the tenant in <c>X-Tenant</c>. Never throws; unanswered ids are left out.
/// </summary>
public sealed class HttpReportSource(HttpClient http, ITenantContext tenant, IOptions<TournamentOptions> options) : IReportSource
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The most reports one page looks up.</summary>
    public const int MaxIds = 60;

    private sealed record PostWire(string? PublicId, string? Title, string? CanonicalPath, string? Permalink);

    public async Task<IReadOnlyDictionary<string, ReportLink>> ResolveAsync(IReadOnlyCollection<string> publicIds, string language, CancellationToken ct)
    {
        var found = new Dictionary<string, ReportLink>(StringComparer.Ordinal);
        var settings = options.Value;
        if (publicIds.Count == 0 || !Uri.TryCreate(settings.ApiBaseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var baseUrl) || baseUrl.Scheme is not ("http" or "https"))
            return found;
        var answers = await Task.WhenAll(publicIds.Distinct(StringComparer.Ordinal).Take(MaxIds).Select(id => OneAsync(baseUrl, id, language, settings, ct)));
        foreach (var (id, link) in answers) if (link is not null) found[id] = link;
        return found;
    }

    private async Task<(string Id, ReportLink? Link)> OneAsync(Uri baseUrl, string id, string language, TournamentOptions settings, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUrl, $"api/content/public/{Uri.EscapeDataString(id)}?culture={Uri.EscapeDataString(language)}"));
            request.Headers.Add(TenancyNames.Header, tenant.Required.Id);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(settings.RequestTimeoutSeconds, 1, 60)));
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token);
            if (response.StatusCode != HttpStatusCode.OK) return (id, null);
            var post = await response.Content.ReadFromJsonAsync<PostWire>(Json, timeout.Token);
            var href = post?.CanonicalPath ?? post?.Permalink;
            return post?.Title is { Length: > 0 } title && IsSafeHref(href) ? (id, new ReportLink(title, href!)) : (id, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException or InvalidOperationException)
        {
            return (id, null);
        }
    }

    /// <summary>A site path (<c>/ar/news/x</c>) or an https address; nothing else (no <c>//host</c>, no script, no control characters).</summary>
    public static bool IsSafeHref(string? href) =>
        href is { Length: > 0 and <= 500 } && !href.Any(c => char.IsControl(c) || c is '"' or '<' or '>' or '\\' or ' ')
        && ((href[0] == '/' && !href.StartsWith("//", StringComparison.Ordinal)) || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
}

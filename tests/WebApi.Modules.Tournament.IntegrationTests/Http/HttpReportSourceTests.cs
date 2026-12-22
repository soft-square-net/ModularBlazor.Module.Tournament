using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Modules.Tournament.Infrastructure.Http;
using soft.square.net.WebApi.Modules.Tournament.UseCases;

namespace soft.square.net.WebApi.Modules.Tournament.IntegrationTests.Http;

/// <summary>The report lookup against a stubbed gateway: the URL, the tenant header, the address kept, and every way it can fail.</summary>
public sealed class HttpReportSourceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Gateway(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(string Url, string? Tenant)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            lock (Requests) Requests.Add((request.RequestUri!.PathAndQuery, request.Headers.TryGetValues("X-Tenant", out var v) ? v.Single() : null));
            return Task.FromResult(answer(request));
        }
    }

    private sealed class StubTenant(string id) : ITenantContext
    {
        public TenantInfo? Tenant { get; } = new(id, id, TenantStatus.Active, [], "", "");
        public string? ResolvedBy => "test";
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static HttpReportSource Source(Gateway gateway, string baseUrl = "http://gateway.test") =>
        new(new HttpClient(gateway), new StubTenant("acme"), Options.Create(new TournamentOptions { ApiBaseUrl = baseUrl, RequestTimeoutSeconds = 5 }));

    [Fact]
    public async Task It_asks_content_for_each_id_in_the_language_with_the_tenant_and_keeps_the_canonical_path()
    {
        var gateway = new Gateway(_ => Json("""{"publicId":"p1","title":"تقرير المباراة","canonicalPath":"/ar/reports/final","permalink":"/ar/p/p1"}"""));

        var found = await Source(gateway).ResolveAsync(["p1"], "ar", Ct);

        gateway.Requests.ShouldBe([("/api/content/public/p1?culture=ar", "acme")]);
        found["p1"].ShouldBe(new("تقرير المباراة", "/ar/reports/final"));
    }

    [Fact]
    public async Task Without_a_canonical_path_the_permalink_is_used()
    {
        var gateway = new Gateway(_ => Json("""{"title":"x","permalink":"https://site.example/p/p1"}"""));

        (await Source(gateway).ResolveAsync(["p1"], "en", Ct))["p1"].Href.ShouldBe("https://site.example/p/p1");
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("//evil.example/x")]
    [InlineData("http://plain.example/x")]
    [InlineData("/ar/has space")]
    [InlineData("/a\"b")]
    public async Task An_unsafe_address_leaves_the_report_out(string href)
    {
        var gateway = new Gateway(_ => Json($$"""{"title":"x","canonicalPath":"{{href.Replace("\"", "\\\"")}}"}"""));

        (await Source(gateway).ResolveAsync(["p1"], "ar", Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_post_that_is_not_published_a_failure_or_nonsense_leave_the_report_out_and_never_throw()
    {
        (await Source(new Gateway(_ => Json("{}", HttpStatusCode.NotFound))).ResolveAsync(["p1"], "ar", Ct)).ShouldBeEmpty();
        (await Source(new Gateway(_ => Json("{}", HttpStatusCode.ServiceUnavailable))).ResolveAsync(["p1"], "ar", Ct)).ShouldBeEmpty();
        (await Source(new Gateway(_ => Json("not json"))).ResolveAsync(["p1"], "ar", Ct)).ShouldBeEmpty();
        (await Source(new Gateway(_ => throw new HttpRequestException("down"))).ResolveAsync(["p1"], "ar", Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Without_a_gateway_address_nothing_is_asked()
    {
        var gateway = new Gateway(_ => Json("{}"));

        (await Source(gateway, baseUrl: "").ResolveAsync(["p1"], "ar", Ct)).ShouldBeEmpty();
        (await Source(gateway, baseUrl: "ftp://x").ResolveAsync(["p1"], "ar", Ct)).ShouldBeEmpty();
        gateway.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task One_page_asks_each_id_once_and_at_most_the_limit()
    {
        var gateway = new Gateway(_ => Json("""{"title":"x","canonicalPath":"/ar/x"}"""));
        var ids = Enumerable.Range(0, 100).Select(i => $"id{i}").Concat(["id1"]).ToList();

        var found = await Source(gateway).ResolveAsync(ids, "ar", Ct);

        gateway.Requests.Count.ShouldBe(HttpReportSource.MaxIds);
        found.Count.ShouldBe(HttpReportSource.MaxIds);
    }
}

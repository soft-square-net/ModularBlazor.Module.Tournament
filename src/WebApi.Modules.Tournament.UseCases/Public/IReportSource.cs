namespace soft.square.net.WebApi.Modules.Tournament.UseCases.Public;

/// <summary>A published post a match links to: its title and where its page is (a site path or an https address).</summary>
public sealed record ReportLink(string Title, string Href);

/// <summary>
/// Where the public pages find out whether a match report is published and where it is: Content's anonymous
/// <c>/api/content/public/{publicId}</c> through the gateway (Infrastructure). It never throws: a missing base address, a
/// post that is not published, a failure or a slow answer simply leaves the id out, and the match shows no link.
/// </summary>
public interface IReportSource
{
    /// <summary>The published ones among <paramref name="publicIds"/>, by public id, with the address in <paramref name="language"/>.</summary>
    Task<IReadOnlyDictionary<string, ReportLink>> ResolveAsync(IReadOnlyCollection<string> publicIds, string language, CancellationToken ct);
}

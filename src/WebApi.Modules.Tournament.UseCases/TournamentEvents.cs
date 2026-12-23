using System.Globalization;
using soft.square.net.WebApi.Contracts.Live;

namespace soft.square.net.WebApi.Modules.Tournament.UseCases;

/// <summary>
/// The module's integration events and live topics, in one place.
/// <list type="bullet">
/// <item>Event types are <c>&lt;module&gt;.&lt;event&gt;.v&lt;n&gt;</c>. Never change a published version's data: add a
/// <c>v2</c> next to it.</item>
/// <item>Other modules (Site's cache, Search, Widgets, Social) subscribe with their own copy of the data record.</item>
/// <item>The module subscribes to nothing yet, and has no live topics (live scores are not in v1).</item>
/// </list>
/// </summary>
public static class TournamentEvents
{
    /// <summary>Published when a tournament becomes public, in the same save as the change.</summary>
    public const string TournamentPublished = "tournament.tournament-published.v1";

    /// <summary>Published when a public tournament is taken down.</summary>
    public const string TournamentUnpublished = "tournament.tournament-unpublished.v1";

    /// <summary>Published when the details of a published tournament change (names, dates), so caches renew.</summary>
    public const string TournamentChanged = "tournament.tournament-changed.v1";

    /// <summary>Published when a match report is linked or unlinked (<c>PublicId</c> null).</summary>
    public const string ReportChanged = "tournament.report-changed.v1";

    /// <summary>Published when a match result is recorded or corrected, in the same save.</summary>
    public const string ResultRecorded = "tournament.result-recorded.v1";

    /// <summary>Published when a match result is taken back.</summary>
    public const string ResultCleared = "tournament.result-cleared.v1";

    /// <summary>Published when the goals and cards of a match are replaced, in the same save.</summary>
    public const string MatchEventsChanged = "tournament.match-events-changed.v1";

    /// <summary>Published when the live score of a match changes or ends (scores null).</summary>
    public const string LiveScoreChanged = "tournament.live-score-changed.v1";

    /// <summary>Published when a team's line-up or substitutions in a match are replaced or cleared, in the same save.</summary>
    public const string LineupChanged = "tournament.lineup-changed.v1";

    /// <summary>The patterns of the events this module handles (the manifest's <c>Subscriptions</c>): none yet.</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [];

    /// <summary>The live topic kinds this module offers (the manifest's <c>LiveTopics</c>): none yet.</summary>
    public static IReadOnlyList<LiveTopic> LiveTopicKinds { get; } = [];

    /// <summary>What an event is about: <c>tournament:{id}</c>.</summary>
    public static string TournamentSubject(int id) => $"tournament:{id.ToString(CultureInfo.InvariantCulture)}";
}

/// <summary>The data of <see cref="TournamentEvents.TournamentPublished"/> and <see cref="TournamentEvents.TournamentUnpublished"/>.</summary>
public sealed record TournamentPublication(int Id, int Version, string NameAr, string NameEn, string Sport);

namespace soft.square.net.WebApi.Modules.Tournament.Core;

/// <summary>
/// What a sport changes about a tournament, as data: how a result is scored, whether a match can be drawn, and the
/// league points. Football (soccer) is the default and the best supported profile; the other sports are profiles, not
/// forks, so the fixture generators, standings and result entry (later phases) read this instead of a sport name.
/// </summary>
/// <param name="Key">The stable key stored with a tournament.</param>
/// <param name="ScoreUnit">What is counted: <c>goals</c>, <c>points</c> or <c>sets</c>.</param>
/// <param name="AllowsDraw">False in sports that always produce a winner (basketball, volleyball, tennis).</param>
/// <param name="WinPoints">League points for a win.</param>
/// <param name="DrawPoints">League points for a draw (ignored when <paramref name="AllowsDraw"/> is false).</param>
/// <param name="LossPoints">League points for a loss.</param>
/// <param name="HasExtraTime">A knockout match can go to extra time.</param>
/// <param name="HasPenalties">A knockout match can be decided on penalties.</param>
/// <param name="SideSize">Players of one side on the field at the start; null when the sport has no line-ups here.</param>
/// <param name="MaxBench">Most players on a side's bench.</param>
/// <param name="MaxSubstitutions">Most substitutions a side may make in a match; null when the sport sets no cap.</param>
/// <param name="RegularMinutes">The regular length of a match in minutes (football 90); null when minutes played are not worked out.</param>
public sealed record SportProfile(string Key, string ScoreUnit, bool AllowsDraw, int WinPoints, int DrawPoints, int LossPoints,
    bool HasExtraTime, bool HasPenalties, int? SideSize = null, int MaxBench = 0, int? MaxSubstitutions = null, int? RegularMinutes = null)
{
    public const string DefaultKey = "football";

    public static SportProfile Football { get; } = new("football", "goals", true, 3, 1, 0, true, true, 11, 12, 5, 90);
    public static SportProfile Basketball { get; } = new("basketball", "points", false, 2, 0, 1, true, false, 5, 7, null, 40);
    public static SportProfile Handball { get; } = new("handball", "goals", true, 2, 1, 0, true, false, 7, 9, null, 60);
    public static SportProfile Volleyball { get; } = new("volleyball", "sets", false, 3, 0, 0, false, false);
    public static SportProfile Tennis { get; } = new("tennis", "sets", false, 1, 0, 0, false, false);
    /// <summary>Any other sport with a score and the football points; the organiser edits the rules per tournament later.</summary>
    public static SportProfile Other { get; } = new("other", "points", true, 3, 1, 0, false, false);

    public static IReadOnlyList<SportProfile> All { get; } = [Football, Basketball, Handball, Volleyball, Tennis, Other];

    public static bool IsKnown(string? key) => All.Any(p => p.Key == key);

    /// <summary>The profile with this key; football for an unknown or empty key.</summary>
    public static SportProfile Get(string? key) => All.FirstOrDefault(p => p.Key == key) ?? Football;
}

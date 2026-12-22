namespace soft.square.net.WebApi.Modules.Tournament.UseCases;

/// <summary>
/// The module's permissions, named <c>&lt;module&gt;.&lt;action&gt;</c>. Declare every permission the module uses (the
/// manifest lists <see cref="All"/>); activation fails on an undeclared one. Admins grant them per tenant.
/// </summary>
public static class TournamentPermissions
{
    public const string Read = "tournament.read";
    /// <summary>Build tournaments and teams, and publish.</summary>
    public const string Manage = "tournament.manage";
    /// <summary>Enter and correct results, and list the goals and cards of a match.</summary>
    public const string Score = "tournament.score";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "Read tournaments and teams."),
        new(Manage, "Create and edit tournaments and teams, choose the participants, publish and unpublish."),
        new(Score, "Enter and correct match results, goals and cards.")
    ];
}

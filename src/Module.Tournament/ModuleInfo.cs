using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (tournament.* permissions in the user's
// tenant), and the page shows its answer. The API is tenant-bound, so sign in to a tenant to use it.
[assembly: ClientModule(Name = "Tournament", Layout = "default", RoutePrefixes = new[] { "tournament" },
    Dependencies = new[] { "WebApi.Modules.Tournament.Client" }, Styles = new[] { "tournament.css" })]

// Its entry in the main menu, with an icon (a Lucide name the shell's sprite carries). The title is English; i18n/ar.json
// translates it.
[assembly: MenuLink("tournament", "Tournaments", "tournament", Icon = "trophy", Order = 50)]
[assembly: MenuLink("tournament-teams", "Teams", "tournament/teams", Icon = "users", Order = 51)]

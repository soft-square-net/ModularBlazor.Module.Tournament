using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (tournament.* permissions in the user's
// tenant), and the page shows its answer. The API is tenant-bound, so sign in to a tenant to use it.
[assembly: ClientModule(Name = "Tournament", Layout = "default", RoutePrefixes = new[] { "tournament" },
    Dependencies = new[] { "WebApi.Modules.Tournament.Client" }, Styles = new[] { "tournament.css" })]

// Its entry in the main menu, with an icon (a Lucide name the shell's sprite carries). The title is English; i18n/ar.json
// translates it.
[assembly: MenuLink("tournament", "Tournament", "tournament", Icon = "notebook-pen", Order = 50)]

// A pane in the Content Designer's studio, beside the open post's design (as Module.Search's "Related" and Module.Ai's
// assistant): it reads the studio's session through IStudioHandles and acts on the design through it, without
// referencing Module.ContentDesigner. The studio lists it from the catalog (for users with tournament.read) before this
// module is downloaded. Remove it, and Panels/StudioPanel.razor, if the module has nothing to add to the studio.
[assembly: DockPanel("studio", "Tournament", typeof(soft.square.net.Module.Tournament.Panels.StudioPanel), ForStudio = "contentdesigner",
    ForContext = new[] { "content.post" }, Area = "right", Icon = "notebook-pen", Order = 90, Permissions = new[] { "tournament.read" })]

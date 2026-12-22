using soft.square.net.WebApi.Modules.Tournament.UseCases.Notes;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Notes.GetById;

namespace soft.square.net.WebApi.Modules.Tournament.Web.Notes;

/// <summary>GET /notes/{id}: one note.</summary>
public sealed class GetById : IEndpoint
{
    public static RouteHandlerBuilder Map(IEndpointRouteBuilder notes) =>
        notes.MapGet("/{id:int}", HandleAsync)
            .RequirePermission(TournamentPermissions.Read)
            .WithName("Tournament_GetNote");

    private static async Task<Results<Ok<NoteDto>, ProblemHttpResult>> HandleAsync(int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetNoteByIdQuery(id), ct)).ToOkResult();
}

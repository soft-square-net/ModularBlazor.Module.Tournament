using System.Text.Json;
using soft.square.net.WebApi.Contracts.Live;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Modules.Tournament.UseCases;
using soft.square.net.WebApi.Modules.Tournament.UseCases.Notes.Events;

namespace soft.square.net.WebApi.Modules.Tournament.UnitTests.UseCases.Notes;

/// <summary>The module's integration events and live topics: names, patterns and the example handler.</summary>
public class NoteEvents
{
    private readonly ILiveNotifier _live = Substitute.For<ILiveNotifier>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IntegrationEnvelope Envelope(string type, object data) =>
        new(Guid.NewGuid(), type, "acme", "note:7", DateTimeOffset.UtcNow, "corr", "tournament",
            JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions));

    [Fact]
    public void TheNamesAreValidAndTheManifestPatternsMatchTheEvents()
    {
        IntegrationTypes.IsValidType(TournamentEvents.NoteEdited).ShouldBeTrue();
        TournamentEvents.Subscriptions.ShouldAllBe(p => IntegrationTypes.IsValidPattern(p));
        TournamentEvents.Subscriptions.ShouldContain(p => IntegrationTypes.Matches(p, TournamentEvents.NoteEdited));
        TournamentEvents.NoteTopic(7).ShouldBe("tournament:note:7");
        TournamentEvents.LiveTopicKinds.ShouldContain(new LiveTopic("note", TournamentPermissions.Read));
    }

    [Fact]
    public async Task AnEditedNoteIsPushedToItsLiveTopic()
    {
        await new NoteEditedLiveHandler(_live).HandleAsync(Envelope(TournamentEvents.NoteEdited, new NoteEdited(7, 3, "Title")), Ct);

        await _live.Received(1).PublishAsync("tournament:note:7", NoteEditedLiveHandler.MessageType,
            Arg.Is<JsonElement?>(p => p!.Value.GetProperty("version").GetInt32() == 3), 3, Ct);
    }

    [Fact]
    public async Task OtherNoteEventsAreIgnored()
    {
        await new NoteEditedLiveHandler(_live).HandleAsync(Envelope("tournament.note-archived.v1", new { id = 7 }), Ct);

        await _live.DidNotReceiveWithAnyArgs().PublishAsync(default!, default!, default, default, default);
    }
}

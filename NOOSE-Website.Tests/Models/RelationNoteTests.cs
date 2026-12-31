using System.Runtime.CompilerServices;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Models;

/// <summary>The note of a relation names whom it mentions.</summary>
public sealed class RelationNoteTests
{
    private const string Token = "@{Person:11111111-1111-1111-1111-111111111111}";

    private static readonly ViewerScope Viewer = new(false, false, "me", null);

    private static RelationDisplay Relation(string? note) => new("r1", RelationType.Ally, note, "o1", "Kane", "P-1");

    [Fact]
    public async Task A_mention_in_the_note_reads_as_a_name()
    {
        var mentions = Substitute.For<IMentionService>();
        IReadOnlyList<IReadOnlyList<MentionSegment>> resolved =
            [[new MentionSegment(false, "Fährt mit "), new MentionSegment(true, "Milo Varga", "Person", "/personen/p1")]];
        mentions.ResolveManyAsync(Arg.Any<IReadOnlyList<string?>>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>(), Arg.Any<bool>())
            .Returns(Task.FromResult(resolved));

        var readable = await MentionWords.RelationsAsync(mentions, [Relation($"Fährt mit {Token}")], Viewer);

        Assert.Equal("Fährt mit Milo Varga", Assert.Single(PersonEntries.Ties(readable, [])).Sub);
    }

    [Fact]
    public async Task A_note_without_a_mention_asks_nothing()
    {
        var mentions = Substitute.For<IMentionService>();

        var readable = await MentionWords.RelationsAsync(mentions, [Relation("Alte Freunde"), Relation(null)], Viewer);

        Assert.Equal(new[] { "Alte Freunde", null }, readable.Select(r => r.Note));
        Assert.Empty(mentions.ReceivedCalls());
    }

    [Fact]
    public async Task Typed_line_breaks_stay()
    {
        var lines = await MentionWords.LinesAsync(Substitute.For<IMentionService>(), ["Erste Zeile\r\nZweite Zeile", "<p>Eins</p><p>Zwei</p>", null], Viewer);

        Assert.Equal(new[] { "Erste Zeile\nZweite Zeile", "Eins\nZwei", null }, lines);
    }

    [Fact]
    public void The_sheet_still_edits_the_stored_note()
    {
        var section = Source("Components/People/Nr/PersonLinksSection.razor");

        Assert.Contains("var relation = _relations[index];", section, StringComparison.Ordinal);
        Assert.Contains(".. _readable.Select(", section, StringComparison.Ordinal);
        Assert.Contains("MentionWords.RelationsAsync(", Source("Components/Pages/People/PersonDetail.razor"), StringComparison.Ordinal);
    }

    private static string Source(string relative, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", relative)));
}

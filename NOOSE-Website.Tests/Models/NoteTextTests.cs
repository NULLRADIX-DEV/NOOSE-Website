using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

/// <summary>A note's title and rest never say the same words.</summary>
public sealed class NoteTextTests
{
    private const string Token = "@{Person:11111111-1111-1111-1111-111111111111}";

    private static readonly string Long = "Er war am Hafen. " + new string('x', 200);

    private static MentionSegment Words(string text) => new(false, text);

    private static MentionSegment Mention(string name) => new(true, name, "Person", "/personen/p2");

    private static string Text(IReadOnlyList<MentionSegment> segments) => string.Concat(segments.Select(s => s.Text));

    [Fact]
    public void A_short_note_is_its_own_title()
    {
        var parts = NoteText.Split([Words("Treffen am Hafen. Zwei Wagen.")]);

        Assert.Equal("Treffen am Hafen. Zwei Wagen.", Text(parts.Title));
        Assert.Empty(parts.Rest);
    }

    [Fact]
    public void A_short_note_keeps_its_mention_in_the_title()
    {
        var parts = NoteText.Split([Words("Treffen mit "), Mention("Milo Varga")]);

        Assert.Equal("/personen/p2", parts.Title[1].Href);
        Assert.Empty(parts.Rest);
    }

    [Fact]
    public void A_long_note_gives_its_first_sentence_away()
    {
        var parts = NoteText.Split([Words(Long), Mention("Milo Varga")]);

        Assert.Equal("Er war am Hafen.", Text(parts.Title));
        Assert.Equal(new string('x', 200) + "Milo Varga", Text(parts.Rest));
        Assert.True(parts.Rest[^1].IsReference);
    }

    [Fact]
    public void A_mention_in_the_first_sentence_leaves_the_text_whole()
    {
        var parts = NoteText.Split([Words("Er traf "), Mention("Milo Varga"), Words(" am Hafen. " + new string('x', 200))]);

        Assert.Empty(parts.Title);
        Assert.Equal(3, parts.Rest.Count);
    }

    [Fact]
    public void Without_a_sentence_end_the_text_stays_whole()
    {
        var parts = NoteText.Split([Words(new string('x', 200))]);

        Assert.Empty(parts.Title);
        Assert.Equal(200, Text(parts.Rest).Length);
    }

    [Fact]
    public void Nothing_written_is_nothing()
    {
        var parts = NoteText.Split([Words("  ")]);

        Assert.Empty(parts.Title);
        Assert.Empty(parts.Rest);
    }

    [Fact]
    public void The_search_reads_the_same_split_in_plain_text()
    {
        Assert.Equal(("Kurz.", null), NoteText.Plain("Kurz."));
        Assert.Equal(("Treffen mit am Hafen", null), NoteText.Plain($"Treffen mit {Token} am Hafen"));
        Assert.Equal(("Er war am Hafen.", new string('x', 200)), NoteText.Plain(Long));
        Assert.Equal((string.Empty, $"Er traf am Hafen. {new string('x', 200)}"),
            NoteText.Plain($"Er traf {Token} am Hafen. {new string('x', 200)}"));
    }
}

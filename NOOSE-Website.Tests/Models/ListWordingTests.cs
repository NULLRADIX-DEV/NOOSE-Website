using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

/// <summary>Days, places and summaries of list rows.</summary>
public sealed class ListWordingTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(0, "Heute")]
    [InlineData(1, "Gestern")]
    [InlineData(3, "Vor drei Tagen")]
    [InlineData(23, "Am 4.\u00a0Dezember")]
    [InlineData(368, "Am 24.\u00a0Dezember 2025")]
    public void Days_read_like_a_sentence(int ago, string expected)
        => Assert.Equal(expected, ListWording.Day(Now.AddDays(-ago), Now));

    [Theory]
    [InlineData("Elysian Island", "auf Elysian Island")]
    [InlineData("Pillbox Hill", "in Pillbox Hill")]
    [InlineData("Hafen, Lager 7", "am Hafen")]
    [InlineData("Grove Street", "in der Grove Street")]
    [InlineData("Vor dem Clubhaus", "vor dem Clubhaus")]
    [InlineData("unbekannt", null)]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void Places_get_their_preposition(string? place, string? expected)
        => Assert.Equal(expected, ListWording.Where(place));

    [Theory]
    [InlineData("Fährt seit dem 24. Dezember. Mehr folgt.", "Fährt seit dem 24. Dezember.")]
    [InlineData("Ist ca. 40 Jahre alt! Rest", "Ist ca. 40 Jahre alt!")]
    [InlineData("<p>Anführer &amp; Fahrer.</p><p>Zwei</p>", "Anführer & Fahrer.")]
    [InlineData("Ohne Punkt", "Ohne Punkt")]
    [InlineData("Kennt @{Person:11111111-1111-1111-1111-111111111111} gut.", "Kennt gut.")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Summary_is_the_first_sentence(string? description, string? expected)
        => Assert.Equal(expected, ListWording.Summary(description));

    [Fact]
    public void Summary_is_capped_at_160_and_cut_between_words()
    {
        var summary = ListWording.Summary(string.Join(' ', Enumerable.Repeat("Wort", 60)));

        Assert.NotNull(summary);
        Assert.True(summary.Length <= ListWording.SummaryLimit);
        Assert.EndsWith("Wort…", summary);
    }
}

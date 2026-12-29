using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services.Search;

namespace NOOSE_Website.Tests.Models;

public class PageTextTests
{
    [Theory]
    [InlineData("Er war am Hafen", 30, "Er war am Hafen")]
    [InlineData("Er war am Hafen gesehen worden", 20, "Er war am Hafen…")]
    [InlineData("Er war am Hafen, sagte er", 18, "Er war am Hafen…")]
    [InlineData("Er war am Hafen gesehen", 15, "Er war am Hafen…")]
    [InlineData("Sicherheitsprüfung", 6, "Sicher…")]
    public void Cuts_at_a_word(string text, int limit, string expected)
        => Assert.Equal(expected, PageText.Cut(text, limit));

    [Fact]
    public void Never_splits_a_surrogate_pair()
        => Assert.Equal("abc…", PageText.Cut("abc\U0001F600def", 4));

    [Fact]
    public void Commas_replace_the_joining_dot()
        => Assert.Equal("Bestanden, 85 %", PageText.Commas("Bestanden · 85 %"));

    [Fact]
    public void A_search_window_starts_and_ends_on_whole_words()
    {
        var text = "Gestern wurde der Verdächtige erneut am Hafen beobachtet und dann geschlossen abgeführt";

        Assert.Equal("…erneut am Hafen beobachtet…", SearchSnippet.Around(text, "Hafen", 12));
    }
}

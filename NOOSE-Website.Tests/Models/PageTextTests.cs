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

    [Theory]
    [InlineData("Nachfragen.", "Nachfragen, seit 27.12.")]
    [InlineData("Nachfragen", "Nachfragen, seit 27.12.")]
    [InlineData("Nachfragen?", "Nachfragen? Seit 27.12.")]
    [InlineData("Los!", "Los! Seit 27.12.")]
    [InlineData("Treffen am 3.12.", "Treffen am 3.12., seit 27.12.")]
    [InlineData("Waffen u.a.", "Waffen u.a., seit 27.12.")]
    [InlineData("Waffen, Geld usw.", "Waffen, Geld usw., seit 27.12.")]
    [InlineData("Max M.", "Max M., seit 27.12.")]
    [InlineData("", "seit 27.12.")]
    public void Joined_words_lose_their_full_stop(string words, string expected)
        => Assert.Equal(expected, PageText.Then(words, "seit 27.12."));

    [Fact]
    public void A_full_stop_does_not_meet_a_comma_at_a_joining_dot()
        => Assert.Equal("Melden, erledigt", PageText.Commas("Melden. · erledigt"));

    [Fact]
    public void A_search_window_starts_and_ends_on_whole_words()
    {
        var text = "Gestern wurde der Verdächtige erneut am Hafen beobachtet und dann geschlossen abgeführt";

        Assert.Equal("…erneut am Hafen beobachtet…", SearchSnippet.Around(text, "Hafen", 12));
    }
}

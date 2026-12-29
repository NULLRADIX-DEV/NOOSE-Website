using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Laws;

namespace NOOSE_Website.Tests.Models;

/// <summary>Addresses, sentences and search of the shelf; nothing it says is made up.</summary>
public sealed class LawShelfTests
{
    private static LawBookSummary Book(int count = 3, string? description = null, string[]? sections = null, string[]? titles = null)
        => new("b", "StGB", "Strafgesetzbuch", description, 1, count) { Sections = sections ?? [], Titles = titles ?? [] };

    private static Law Law(string id, string paragraph, string title, string? section = null, string? sentence = null)
        => new() { Id = id, LawBook = "StGB", Paragraph = paragraph, Title = title, Section = section, Sentence = sentence };

    [Fact]
    public void Addresses_escape_what_a_path_cannot_hold()
    {
        Assert.Equal("/gesetze/buch/Stra%C3%9FenO%20SA", LawShelf.Address(" StraßenO SA "));
        Assert.Equal("/gesetze/buch/StGB?p=a%26b", LawShelf.Address("StGB", "a&b"));
        Assert.Equal("/gesetze/buch/StGB?p=1&q=Raub%20%26%20Mord", LawShelf.Address("StGB", "1", " Raub & Mord "));
        Assert.Equal("/gesetze/buch/StGB?p=1", LawShelf.Address("StGB", "1", "  "));
    }

    [Theory]
    [InlineData("Eins ist hier. Zwei auch. Drei nicht.", "Eins ist hier. Zwei auch.")]
    [InlineData("Gilt nach Art. 4 Abs. 2 Nr. 7. Und immer. Nie sonst.", "Gilt nach Art. 4 Abs. 2 Nr. 7. Und immer. Nie sonst.")]
    [InlineData("Nur ein Satz", "Nur ein Satz")]
    public void A_description_gives_at_most_two_sentences(string description, string shown)
        => Assert.Equal(shown, LawShelf.Summary(Book(description: description, sections: ["I. Teil"])));

    [Fact]
    public void Without_a_description_the_chapters_and_titles_speak()
    {
        Assert.Equal("Kapitel: Allgemeines, Leben, Eigentum und 2 weitere. Darin stehen zum Beispiel Mord, Raub und Betrug.",
            LawShelf.Summary(Book(9, sections: ["I. – Allgemeines", "II. Leben", "III) Eigentum", "IV. Ehre", "V. Schluss"], titles: ["Mord", "Raub", "Betrug"])));
        Assert.Equal("Kapitel: Allgemeines und Leben.", LawShelf.Summary(Book(sections: ["Teil I: Allgemeines", "Leben"])));
        Assert.Equal("Das Kapitel heißt Allgemeines.", LawShelf.Summary(Book(sections: ["1. Allgemeines"])));
        Assert.Equal("Darin steht: Mord und Raub.", LawShelf.Summary(Book(2, titles: ["Mord", "Raub"])));
        Assert.Equal("Noch steht kein Paragraf darin.", LawShelf.Summary(Book(0)));
    }

    [Fact]
    public void Figures_read_as_german()
    {
        Assert.Equal("1 Paragraf", LawShelf.Count(1));
        Assert.Equal("Ein Gesetzbuch mit einem Paragrafen.", LawShelf.Sentence([Book(1)]));
        Assert.Equal("2 Gesetzbücher mit 7 Paragrafen.", LawShelf.Sentence([Book(3), Book(4)]));
        Assert.Equal("Kein Treffer.", LawShelf.Found(0));
        Assert.Equal("101 Treffer, die ersten 100 stehen hier", LawShelf.Found(101));
        Assert.Equal("3 Paragrafen", LawShelf.Stand(Book()));
        Assert.Equal("3 Paragrafen, zuletzt geändert am 12.12.2026",
            LawShelf.Stand(Book() with { ChangedAt = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc) }));
        Assert.Null(LawShelf.FullName(Book() with { Name = "stgb" }));
    }

    [Theory]
    [InlineData("Verfassung", "Verf")]
    [InlineData("verfassung", "Verf")]
    [InlineData("Verfassung SA", "Verf SA")]
    [InlineData("Verfassungsschutzgesetz", "Verfassungsschutzgesetz")]
    [InlineData("StGB", "StGB")]
    public void Only_the_constitution_is_shortened(string abbreviation, string shown)
    {
        var book = Book() with { Abbreviation = abbreviation, Name = abbreviation };

        Assert.Equal(shown, LawShelf.Short(book));
        Assert.Equal(shown == abbreviation ? null : abbreviation, LawShelf.FullName(book));
    }

    [Theory]
    [InlineData("raub", true)]
    [InlineData("§ 250", true)]
    [InlineData("§ 250 Raub", true)]
    [InlineData("eigentum", true)]
    [InlineData("hafteinheiten", true)]
    [InlineData("gewalt", true)]
    [InlineData("betrug", false)]
    public void The_search_reads_number_title_chapter_consequence_and_text(string words, bool found)
        => Assert.Equal(found, LawShelf.Matches(Law("1", "§ 250", "Raub", "II. Eigentum", "20 Hafteinheiten"), "Wer mit Gewalt …", words));

    [Fact]
    public void Chapters_keep_their_order_and_one_that_returns_counts_again()
        => Assert.Equal([("I", "a"), ("II", "c"), ("I", "e")],
            LawShelf.Chapters([Law("a", "1", "x", "I"), Law("b", "2", "x", "I"), Law("c", "3", "x", "II"), Law("d", "4", "x"), Law("e", "5", "x", "I")]));
}

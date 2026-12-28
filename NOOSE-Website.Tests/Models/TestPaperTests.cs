using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Models.Tests;

namespace NOOSE_Website.Tests.Models;

/// <summary>A running test: what is answered and still missing, and what the clock says.</summary>
public sealed class TestPaperTests
{
    private static TestQuestionView Choice(string id, bool several = false, bool required = true, params string[] saved)
        => new(id, TestQuestionType.MultipleChoice, $"Frage {id}", required, several, saved, null, [new("a", "Ort"), new("b", "Zeit")]);

    private static TestQuestionView YesNo(string id, string? saved = null) => new(id, TestQuestionType.YesNo, $"Frage {id}", true, false, [], saved, []);

    private static TestQuestionView Text(string id, bool required = true, string? saved = null)
        => new(id, TestQuestionType.FreeText, $"Frage {id}", required, false, [], saved, []);

    private static TestPaper Paper() => new([Choice("1"), Choice("2", several: true), YesNo("3"), Text("4"), Text("5", required: false)]);

    [Fact]
    public void The_saved_draft_counts_as_answered()
    {
        Assert.Equal(0, Paper().Answered);
        var paper = new TestPaper([Choice("1", saved: "a"), YesNo("2", "Ja"), Text("3")]);
        Assert.Equal([true, true, false], Enumerable.Range(0, 3).Select(paper.IsAnswered));
        Assert.False(paper.Dirty);
    }

    [Fact]
    public void One_question_takes_one_answer_and_another_several()
    {
        var paper = Paper();
        var (one, several, words) = (paper.Questions[0], paper.Questions[1], paper.Questions[2]);

        paper.Pick(one, "a", true);
        paper.Pick(one, "b", true);
        paper.Pick(several, "a", true);
        paper.Pick(several, "b", true);
        paper.Pick(several, "a", false);
        paper.Pick(words, "Nein", true);
        // no answer of this question
        paper.Pick(one, "fremd", true);

        Assert.Equal(["b"], paper.Choices(one).Where(c => c.Picked).Select(c => c.Key));
        Assert.Equal(["b"], paper.Choices(several).Where(c => c.Picked).Select(c => c.Key));
        Assert.Equal(["Nein"], paper.Choices(words).Where(c => c.Picked).Select(c => c.Key));
        Assert.Empty(paper.Choices(paper.Questions[3]));
        Assert.True(paper.Dirty);

        var collected = paper.Collect();
        Assert.Equal(5, collected.Count);
        Assert.Equal(["b"], collected[0].SelectedOptionIds);
        Assert.Equal("Nein", collected[2].FreeText);
        Assert.Null(collected[3].FreeText);
    }

    [Fact]
    public void A_blank_text_is_no_answer_and_only_required_ones_hold_back()
    {
        var paper = Paper();
        paper.Write(paper.Questions[3], "   ");

        Assert.Equal([0, 1, 2, 3], paper.OpenRequired);
        Assert.Equal("Beantworte zuerst Frage 1, 2, 3 und 4.", TestWords.Missing(paper));

        paper.Pick(paper.Questions[0], "a", true);
        paper.Pick(paper.Questions[1], "a", true);
        paper.Pick(paper.Questions[2], "Ja", true);
        Assert.Equal("Eine Pflichtfrage ist noch offen.", TestWords.Closing(paper));

        paper.Write(paper.Questions[3], "Ich melde mich.");
        Assert.Null(TestWords.Missing(paper));
        Assert.Equal("Alle Pflichtfragen sind beantwortet.", TestWords.Closing(paper));
    }

    [Theory]
    [InlineData(null, "Ohne Zeitlimit", TestClockTone.Calm)]
    [InlineData(2460, "Noch 41 Minuten", TestClockTone.Calm)]
    [InlineData(301, "Noch 6 Minuten", TestClockTone.Calm)]
    [InlineData(300, "Noch 05:00", TestClockTone.Soon)]
    [InlineData(42, "Noch 00:42", TestClockTone.Last)]
    [InlineData(0, "Zeit abgelaufen", TestClockTone.Last)]
    public void The_clock_is_calm_until_the_last_minutes(int? seconds, string shown, TestClockTone tone)
    {
        TimeSpan? left = seconds is { } s ? TimeSpan.FromSeconds(s) : null;

        Assert.Equal(shown, TestWords.Clock(left));
        Assert.Equal(tone, TestWords.Tone(left));
    }
}

using System.Text.Json;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Tests;

namespace NOOSE_Website.Tests.Models;

/// <summary>The way through a running test: what is answered, marked and still missing, and what the clock says.</summary>
public sealed class TestPaperTests
{
    private static TestQuestionView Choice(string id, bool several = false, bool required = true, params string[] saved)
        => new(id, TestQuestionType.MultipleChoice, $"Frage {id}", required, several, saved, null, [new("a", "Ort"), new("b", "Zeit")]);

    private static TestQuestionView YesNo(string id, string? saved = null) => new(id, TestQuestionType.YesNo, $"Frage {id}", true, false, [], saved, []);

    private static TestQuestionView Text(string id, bool required = true, string? saved = null)
        => new(id, TestQuestionType.FreeText, $"Frage {id}", required, false, [], saved, []);

    private static TestPaper Paper() => new([Choice("1"), Choice("2", several: true), YesNo("3"), Text("4"), Text("5", required: false)]);

    [Fact]
    public void It_starts_at_the_first_question_without_an_answer()
    {
        Assert.Equal(0, Paper().At);
        Assert.Equal(2, new TestPaper([Choice("1", saved: "a"), YesNo("2", "Ja"), Text("3")]).At);
        // everything there: the page for handing in
        Assert.True(new TestPaper([Choice("1", saved: "a")]).Closing);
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
        Assert.Equal("Alles Nötige ist beantwortet, eine freiwillige Frage ist offen.", TestWords.Closing(paper));
    }

    [Fact]
    public void A_mark_is_only_a_note_of_the_page()
    {
        var paper = Paper();
        paper.ToggleMark(1);

        Assert.Equal([1], paper.Marked);
        Assert.False(paper.Dirty);
        paper.ToggleMark(1);
        Assert.Empty(paper.Marked);
    }

    [Fact]
    public void The_way_stays_inside_the_test()
    {
        var paper = Paper();
        paper.GoTo(-4);
        Assert.Equal(0, paper.At);
        paper.GoTo(99);
        Assert.True(paper.Closing);
        Assert.Null(paper.Current);
    }

    /// <summary>The picture says what the taker did; a question scored by hand looks like every other one.</summary>
    [Fact]
    public void The_way_on_the_stage_knows_only_answered_marked_and_current()
    {
        var paper = Paper();
        paper.Pick(paper.Questions[0], "a", true);
        paper.ToggleMark(0);
        paper.GoTo(3);

        var scene = ExamScenes.Way(paper);

        Assert.Equal(["bild", "current", "fertig", "ruhe", "stand"], scene.Data!.Keys.Order());
        Assert.Equal("[3,0,0,0,0]", JsonSerializer.Serialize(scene.Data["stand"]));
        Assert.Equal(3, scene.Data["current"]);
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

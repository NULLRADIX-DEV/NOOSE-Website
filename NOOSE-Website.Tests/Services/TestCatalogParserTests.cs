using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Made-up questions only; the real catalog and its key never enter this repo.</summary>
public class TestCatalogParserTests
{
    private static readonly string Sample = """
        Sachkunde

            1.~ Welche Farbe hat der Himmel bei
                 klarem Wetter?
                      a.~ Grün
                      b.~ Blau - Richtig
                      c.~ Rot

        2.~ Welche Aussagen zur Erde stimmen?
             a.~ Sie dreht sich um die Sonne - Richtig
             b.~ Sie hat einen Mond, der sie in rund
                  einem Monat umkreist -
                  Richtig
             c.~ Sie ist flach

        3. Eine Frage ohne Lösung
             a. Eins
             b. Zwei

        Weitere Fragen
        4. Nur eine Antwort
             a. Allein - Richtig
        """.Replace("~", "\u200b");

    [Fact]
    public void Reads_questions_options_and_the_key()
    {
        var result = TestCatalogParser.Parse(Sample);

        Assert.Equal(4, result.Questions.Count);
        var first = result.Questions[0];
        Assert.Equal("Welche Farbe hat der Himmel bei klarem Wetter?", first.Prompt);
        Assert.Equal(new[] { "Grün", "Blau", "Rot" }, first.Options.Select(o => o.Label));
        Assert.Equal(new[] { false, true, false }, first.Options.Select(o => o.IsCorrect));
        Assert.False(first.AllowMultiple);
        Assert.Equal(1, first.Points);
    }

    [Fact]
    public void Wrapped_marker_and_several_answers_make_a_tick_box_question()
    {
        var second = TestCatalogParser.Parse(Sample).Questions[1];

        Assert.Equal("Sie hat einen Mond, der sie in rund einem Monat umkreist", second.Options[1].Label);
        Assert.Equal(2, second.CorrectCount);
        Assert.True(second.AllowMultiple);
        Assert.Equal(2, second.Points);
    }

    [Fact]
    public void Incomplete_questions_are_skipped_with_a_warning()
    {
        var result = TestCatalogParser.Parse(Sample);

        Assert.Equal(2, result.Importable.Count);
        Assert.Contains(result.Warnings, w => w.Contains("keine Antwort als richtig markiert"));
        Assert.Contains(result.Warnings, w => w.Contains("weniger als zwei Antworten"));
        Assert.Contains(result.Warnings, w => w.Contains("vor der ersten Frage"));
    }

    [Fact]
    public void A_heading_after_a_blank_line_is_not_glued_to_an_answer()
    {
        var third = TestCatalogParser.Parse(Sample).Questions[2];

        Assert.Equal("Zwei", third.Options[^1].Label);
    }

    [Fact]
    public void Empty_text_yields_nothing()
    {
        Assert.Empty(TestCatalogParser.Parse("  ").Questions);
        Assert.Empty(TestCatalogParser.Parse(null).Questions);
    }
}

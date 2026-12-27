using System.Text.Json;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

/// <summary>The pure parts behind the shared list: levels, paging, texts and the preview.</summary>
public sealed class NrViewTests
{
    [Theory]
    [InlineData(null, "Noch offen", 0)]
    [InlineData(0, "Keine Gefahr", 0)]
    [InlineData(24, "Niedrig", 1)]
    [InlineData(25, "Mittel", 2)]
    [InlineData(50, "Hoch", 3)]
    [InlineData(75, "Kritisch", 4)]
    public void A_score_becomes_bars_and_a_word(int? score, string word, int filled)
        => Assert.Equal(new LevelView(word, filled, 4), LevelView.FromScore(score));

    [Theory]
    [InlineData(0, 50)]
    [InlineData(50, 50)]
    [InlineData(51, 100)]
    [InlineData(230, 250)]
    [InlineData(900, 300)]
    public void Coming_back_loads_whole_steps_up_to_the_limit(int remembered, int target)
        => Assert.Equal(target, RowPaging.Target(remembered));

    [Theory]
    [InlineData(50)]
    [InlineData(200)]
    [InlineData(250)]
    [InlineData(300)]
    public void Requests_cover_the_target_without_gap_or_overlap(int target)
    {
        var next = 0;
        foreach (var (page, size) in RowPaging.Requests(target))
        {
            Assert.InRange(size, 1, 200);
            Assert.Equal(next, page * size);
            next += size;
        }

        Assert.Equal(target, next);
    }

    [Theory]
    [InlineData(0, "0 Treffer")]
    [InlineData(1, "Ein Treffer")]
    [InlineData(2, "2 Treffer")]
    public void The_total_is_named(int total, string text) => Assert.Equal(text, RowPaging.Hits(total));

    [Fact]
    public void An_empty_preview_writes_nothing()
        => Assert.Null(new PreviewView(" ", null, [("Gruppe", "")]).ToAttribute());

    [Fact]
    public void A_preview_keeps_text_as_it_is_and_stops_at_three_facts()
    {
        const string Summary = "\"<img src=x>\" 🚓";
        var preview = new PreviewView(Summary, null, [("A", "1"), ("B", ""), ("C", "3"), ("D", "4"), ("E", "5")]);

        var json = preview.ToAttribute();

        Assert.NotNull(json);
        Assert.DoesNotContain("<", json, StringComparison.Ordinal);
        using var read = JsonDocument.Parse(json);
        Assert.Equal(Summary, read.RootElement.GetProperty("summary").GetString());
        Assert.False(read.RootElement.TryGetProperty("hint", out _));
        Assert.Equal(new[] { "A", "C", "D" }, read.RootElement.GetProperty("facts").EnumerateArray().Select(f => f[0].GetString()));
    }
}

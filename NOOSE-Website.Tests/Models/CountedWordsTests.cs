using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Personnel;

namespace NOOSE_Website.Tests.Models;

public class CountedWordsTests
{
    [Theory]
    [InlineData(0, "0 Akten")]
    [InlineData(1, "1 Akte")]
    [InlineData(2, "2 Akten")]
    public void One_takes_the_singular(int number, string expected)
    {
        Assert.Equal(expected, NumberWords.Counted(number, "Akte", "Akten"));
        Assert.Equal(expected, RankingWords.Counted("akten", "Akten", number));
    }

    [Fact]
    public void Every_ranking_figure_has_a_singular()
        => Assert.All(RankingWords.Figures, f => Assert.NotEqual($"1 {f.Label}", RankingWords.Counted(f.Key, f.Label, 1)));
}

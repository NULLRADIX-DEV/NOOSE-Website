using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

public class TestPartialCreditTests
{
    private static readonly List<BewerbungTestOption> Options =
    [
        new() { Id = "a", IsCorrect = true },
        new() { Id = "b", IsCorrect = true },
        new() { Id = "c", IsCorrect = true },
        new() { Id = "d", IsCorrect = false },
        new() { Id = "e", IsCorrect = false },
    ];

    [Theory]
    [InlineData(new[] { "a", "b", "c" }, 3)]
    [InlineData(new[] { "a", "b" }, 2)]
    [InlineData(new[] { "a", "b", "d" }, 1)]
    [InlineData(new[] { "a", "d", "e" }, 0)]
    [InlineData(new[] { "d" }, 0)]
    [InlineData(new string[0], 0)]
    public void Each_right_tick_earns_and_each_wrong_tick_costs(string[] ticked, int expected)
        => Assert.Equal(expected, TestGrading.PartialPoints(ticked, Options, 3));

    [Fact]
    public void Points_are_scaled_and_rounded_down()
        => Assert.Equal(1, TestGrading.PartialPoints(["a", "b"], Options, 2));

    [Fact]
    public void Foreign_option_ids_do_not_count()
        => Assert.Equal(3, TestGrading.PartialPoints(["a", "b", "c", "zz"], Options, 3));

    [Fact]
    public void No_key_means_no_points()
        => Assert.Equal(0, TestGrading.PartialPoints(["d"], [new() { Id = "d" }], 3));
}

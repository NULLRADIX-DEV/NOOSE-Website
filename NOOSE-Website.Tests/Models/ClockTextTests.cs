using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

public sealed class ClockTextTests
{
    [Theory]
    [InlineData("18:30", "18:30")]
    [InlineData("18.30", "18:30")]
    [InlineData("1830", "18:30")]
    [InlineData("930", "09:30")]
    [InlineData("7", "07:00")]
    [InlineData("7:5", "07:05")]
    [InlineData(" 18 Uhr ", "18:00")]
    [InlineData("00:00", "00:00")]
    [InlineData("24:00", null)]
    [InlineData("12:60", null)]
    [InlineData("bald", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void A_time_is_read_as_people_type_it(string? typed, string? expected)
    {
        Assert.Equal(expected is not null, ClockText.TryRead(typed, out var time));
        Assert.Equal(expected ?? "00:00", ClockText.Write(time));
    }

    [Fact]
    public void No_time_is_no_text() => Assert.Equal(string.Empty, ClockText.Write(null));
}

using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

public sealed class NoticeGroupsTests
{
    // 13:00 on the server's clock
    private static readonly DateTime Now = At(2026, 12, 28, 13, 0);

    private static DateTime At(int year, int month, int day, int hour, int minute)
        => new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Local).ToUniversalTime();

    private static Notification Row(string title, DateTime at, bool read = true)
        => new() { Title = title, CreatedAt = at, ReadAt = read ? at : null };

    [Fact]
    public void Unread_leads_and_the_rest_stands_under_its_day()
    {
        var groups = NoticeGroups.Of(
        [
            Row("alt", Now.AddDays(-4)), Row("eben", Now.AddMinutes(-5)), Row("gestern", Now.AddDays(-1)),
            Row("ungelesen alt", Now.AddDays(-1), read: false), Row("ungelesen", Now.AddHours(-1), read: false),
        ], Now);

        Assert.Equal(["Neu", "Heute", "Gestern", "Früher"], groups.Select(g => g.Name));
        Assert.Equal(["ungelesen", "ungelesen alt"], groups[0].Lines.Select(l => l.Notice.Title));
        Assert.Equal(["12:00", "Gestern 13:00"], groups[0].Lines.Select(l => l.When));
        Assert.Equal("12:55", groups[1].Lines.Single().When);
        Assert.Equal("13:00", groups[2].Lines.Single().When);
        Assert.Equal("24.12. 13:00", groups[3].Lines.Single().When);
    }

    [Fact]
    public void The_day_is_the_local_one_and_another_year_is_named()
    {
        Assert.Equal("Heute", NoticeGroups.Of([Row("nachts", At(2026, 12, 28, 0, 30))], Now).Single().Name);
        Assert.Equal("Gestern", NoticeGroups.Of([Row("spät", At(2026, 12, 27, 23, 30))], Now).Single().Name);
        Assert.Equal("30.12.2025", NoticeGroups.Of([Row("Vorjahr", At(2025, 12, 30, 12, 0))], Now).Single().Lines[0].When);
        Assert.Empty(NoticeGroups.Of([], Now));
    }
}

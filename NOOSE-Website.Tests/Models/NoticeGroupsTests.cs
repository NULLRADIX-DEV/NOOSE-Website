using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

public sealed class NoticeGroupsTests
{
    // 13:00 in Berlin
    private static readonly DateTime Now = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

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
    public void The_day_is_the_german_one_and_another_year_is_named()
    {
        // 23:30 UTC is half past midnight in Berlin
        Assert.Equal("Heute", NoticeGroups.Of([Row("nachts", new(2026, 12, 27, 23, 30, 0, DateTimeKind.Utc))], Now).Single().Name);
        Assert.Equal("30.12.2025", NoticeGroups.Of([Row("Vorjahr", new(2025, 12, 30, 12, 0, 0, DateTimeKind.Utc))], Now).Single().Lines[0].When);
        Assert.Empty(NoticeGroups.Of([], Now));
    }
}

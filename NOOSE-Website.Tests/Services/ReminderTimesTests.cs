using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>When a reminder is announced and how its time reads, on the Berlin clock.</summary>
public sealed class ReminderTimesTests
{
    // 14:00 in Berlin
    private static readonly DateTime Now = Berlin(2026, 12, 28, 14);

    private static DateTime Berlin(int y, int m, int d, int h, int min = 0) => MeetingTime.ToUtc(new DateTime(y, m, d, h, min, 0));

    [Theory]
    [InlineData(ReminderLead.None, 18, 30)]
    [InlineData(ReminderLead.TenMinutes, 18, 20)]
    [InlineData(ReminderLead.OneHour, 17, 30)]
    public void The_message_comes_ahead_by_the_lead(ReminderLead lead, int hour, int minute)
        => Assert.Equal(Berlin(2026, 12, 29, hour, minute), ReminderTimes.AnnounceAt(Berlin(2026, 12, 29, 18, 30), true, lead));

    [Fact]
    public void A_whole_day_has_no_lead()
    {
        var due = Berlin(2026, 12, 29, 0);

        Assert.All(ReminderLeadDisplay.All, lead => Assert.Equal(due, ReminderTimes.AnnounceAt(due, false, lead)));
    }

    // both clock changes
    [Theory]
    [InlineData(2026, 3, 29, 23)]
    [InlineData(2026, 10, 25, 25)]
    public void A_day_before_keeps_the_clock_when_it_changes(int year, int month, int day, int hours)
    {
        var due = Berlin(year, month, day, 18);

        var at = ReminderTimes.AnnounceAt(due, true, ReminderLead.OneDay);

        Assert.Equal(18, MeetingTime.Local(at).Hour);
        Assert.Equal(TimeSpan.FromHours(hours), due - at);
        Assert.True(due - at <= ReminderTimes.Reach);
    }

    [Fact]
    public void Ten_minutes_stay_ten_minutes_over_the_change()
    {
        var due = Berlin(2026, 3, 29, 3, 5);

        var at = MeetingTime.Local(ReminderTimes.AnnounceAt(due, true, ReminderLead.TenMinutes));

        Assert.Equal(new DateTime(2026, 3, 29, 1, 55, 0), at);
    }

    [Fact]
    public void An_hour_the_clocks_skip_moves_on()
    {
        var due = new ReminderMoment("2026-03-29T02:30").DueUtc!.Value;

        Assert.Equal(new DateTime(2026, 3, 29, 3, 30, 0), MeetingTime.Local(due));
    }

    [Fact]
    public void The_time_reads_from_where_one_stands()
    {
        Assert.Equal("in 10 Minuten", ReminderTimes.At(Now.AddMinutes(10).AddSeconds(-20), Now));
        Assert.Equal("in 1 Minute", ReminderTimes.At(Now.AddMinutes(1), Now));
        Assert.Equal("um 14 Uhr", ReminderTimes.At(Now, Now.AddSeconds(20)));
        Assert.Equal("um 18:30 Uhr", ReminderTimes.At(Berlin(2026, 12, 28, 18, 30), Now));
        Assert.Equal("morgen um 9 Uhr", ReminderTimes.At(Berlin(2026, 12, 29, 9), Now));
        Assert.Equal("gestern um 9 Uhr", ReminderTimes.At(Berlin(2026, 12, 27, 9), Now));
        Assert.Equal("am 04.01. um 9 Uhr", ReminderTimes.At(Berlin(2027, 1, 4, 9), Now));
    }

    [Fact]
    public void The_title_names_time_record_and_note()
    {
        var due = Berlin(2026, 12, 28, 18, 30);

        Assert.Equal("Reminder um 18:30 Uhr: „Anna Akte“, Nachfragen", ReminderTimes.Title("Anna Akte", " Nachfragen ", due, true, Now));
        Assert.Equal("Reminder fällig: „Anna Akte“", ReminderTimes.Title("Anna Akte", null, due, false, Now));
        Assert.Equal(298, ReminderTimes.Title("Anna Akte", new string('x', 500), due, true, Now).Length);
    }

    [Fact]
    public void The_line_for_discord_only_says_when()
    {
        Assert.Equal("⏰ Ein Reminder ist in 10 Minuten fällig.", ReminderTimes.Notice(Now.AddMinutes(10), true, Now));
        Assert.Equal("⏰ Ein Reminder ist morgen um 14 Uhr fällig.", ReminderTimes.Notice(Now.AddDays(1), true, Now));
        Assert.Equal("⏰ Ein Reminder war um 9 Uhr fällig.", ReminderTimes.Notice(Berlin(2026, 12, 28, 9), true, Now));
        Assert.Equal("⏰ Ein Reminder ist fällig.", ReminderTimes.Notice(Now, false, Now));
    }

    [Fact]
    public void The_form_says_when_the_message_comes()
    {
        string Say(DateTime? due, bool hasTime, ReminderLead lead) => ReminderTimes.Announcement(due, hasTime, lead, Now);

        Assert.Equal("Die Meldung kommt morgen um 7:50 Uhr.", Say(Berlin(2026, 12, 29, 8), true, ReminderLead.TenMinutes));
        Assert.Equal("Ohne Uhrzeit gilt er den ganzen Tag, die Meldung kommt morgen um 0 Uhr.", Say(Berlin(2026, 12, 29, 0), false, ReminderLead.None));
        Assert.Equal("Ohne Uhrzeit gilt er den ganzen Tag, die Meldung kommt sofort.", Say(Berlin(2026, 12, 28, 0), false, ReminderLead.None));
        Assert.Equal("Der Vorlauf ist schon vorbei, die Meldung kommt sofort.", Say(Berlin(2026, 12, 28, 14, 30), true, ReminderLead.OneHour));
        Assert.Equal("Dieser Zeitpunkt ist schon vorbei, die Meldung kommt sofort.", Say(Berlin(2026, 12, 28, 9), true, ReminderLead.None));
        Assert.Equal("Dieser Tag ist schon vorbei, die Meldung kommt sofort.", Say(Berlin(2026, 12, 20, 0), false, ReminderLead.None));
        Assert.Equal("Wähl zuerst einen Tag.", Say(null, false, ReminderLead.None));
    }

    [Theory]
    [InlineData(9, "Heute Abend 18, Morgen früh 8, In einer Woche 8")]
    [InlineData(19, "Heute Abend 21, Morgen früh 8, In einer Woche 8")]
    [InlineData(22, "Morgen früh 8, In einer Woche 8")]
    public void The_quick_choices_lie_ahead(int hour, string expected)
    {
        var now = Berlin(2026, 12, 28, hour);
        var quick = ReminderTimes.Quick(now);

        Assert.Equal(expected, string.Join(", ", quick.Select(q => $"{q.Label} {q.Local.Hour}")));
        Assert.All(quick, q => Assert.True(MeetingTime.ToUtc(q.Local) > now));
    }

    [Fact]
    public void The_form_keeps_what_was_stored()
    {
        var timed = ReminderMoment.Of(Berlin(2026, 7, 1, 8, 5), true, ReminderLead.OneHour);
        var whole = ReminderMoment.Of(Berlin(2026, 7, 1, 0), false, ReminderLead.None);

        Assert.Equal(("2026-07-01T08:05", true, ReminderLead.OneHour), (timed.Text, timed.HasTime, timed.Lead));
        Assert.Equal(Berlin(2026, 7, 1, 8, 5), timed.DueUtc);
        Assert.Equal(("2026-07-01", false), (whole.Text, whole.HasTime));
        Assert.Equal(Berlin(2026, 7, 1, 0), whole.DueUtc);
        Assert.Null(new ReminderMoment(string.Empty).DueUtc);
        Assert.Equal("2026-12-29", ReminderMoment.Tomorrow(Now).Text);
    }

    [Fact]
    public void Late_ones_say_since_when()
    {
        Assert.Equal("Reminder seit 9 Uhr fällig", UrgencyRules.FollowupDue(Berlin(2026, 12, 28, 9), Now, true));
        Assert.Equal("Reminder seit gestern um 9 Uhr fällig", UrgencyRules.FollowupDue(Berlin(2026, 12, 27, 9), Now, true));
        Assert.Equal("Reminder seit gestern fällig", UrgencyRules.FollowupDue(Berlin(2026, 12, 27, 9), Now));
        Assert.Equal("29.12.2026, 18:30 Uhr", ReminderTimes.Stamp(Berlin(2026, 12, 29, 18, 30), true));
        Assert.Equal("29.12.2026", ReminderTimes.Stamp(Berlin(2026, 12, 29, 0), false));
    }
}

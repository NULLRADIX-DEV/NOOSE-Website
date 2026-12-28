using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Models.Abductions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Moments in German time, and days whose time nobody knows.</summary>
public sealed class KnownTimeTests
{
    private static DateTime Utc(int year, int month, int day, int hour, int minute = 0)
        => new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    // midnight in Berlin
    private static readonly DateTime Winter = Utc(2025, 1, 14, 23);
    private static readonly DateTime Summer = Utc(2025, 7, 14, 22);

    [Fact]
    public void A_row_from_before_reads_midnight_as_no_time()
    {
        Assert.False(KnownTime.Of(Winter, null));
        Assert.False(KnownTime.Of(Summer, null));
        Assert.True(KnownTime.Of(Summer.AddHours(1), null));
    }

    [Fact]
    public void A_midnight_that_was_entered_stays_one()
    {
        Assert.True(KnownTime.Of(Winter, true));
        Assert.Equal("15.01.2025 00:00", RecordEntries.Moment(Winter));
        Assert.Equal("15.01.2025", RecordEntries.Moment(Winter, KnownTime.Of(Winter, null)));
        Assert.Equal("15.07.2025 00:00", KnownTime.Text(Summer, true));
        Assert.Equal("15.07.2025", KnownTime.Text(Summer, false));
    }

    // 30 March 2025 loses the hour from two, 26 October has it twice
    [Theory]
    [InlineData(2025, 3, 30, 0, "30.03.2025 01:30")]
    [InlineData(2025, 3, 30, 1, "30.03.2025 03:30")]
    [InlineData(2025, 10, 26, 0, "26.10.2025 02:30")]
    [InlineData(2025, 10, 26, 1, "26.10.2025 02:30")]
    [InlineData(2025, 10, 26, 2, "26.10.2025 03:30")]
    public void Both_changes_of_the_clocks_are_told_right(int year, int month, int day, int hour, string text)
        => Assert.Equal(text, RecordEntries.Moment(Utc(year, month, day, hour, 30)));

    [Fact]
    public void An_untouched_field_never_moves_the_stored_instant()
    {
        // the first of the two hours
        var stored = Utc(2025, 10, 26, 0, 30);
        var field = KnownTime.Field(stored, true);

        Assert.Equal((stored, true), KnownTime.Read(field, stored));
        Assert.Equal(Utc(2025, 10, 26, 1, 30), KnownTime.Read(field)!.Value.Utc);
    }

    [Fact]
    public void A_field_without_a_clock_is_a_day_and_an_empty_one_nothing()
    {
        Assert.Equal((Winter, false), KnownTime.Read("2025-01-15"));
        Assert.Equal((Winter, true), KnownTime.Read("2025-01-15T00:00"));
        // the hour that does not exist moves on
        Assert.Equal((Utc(2025, 3, 30, 1, 30), true), KnownTime.Read("2025-03-30T02:30"));
        Assert.Null(KnownTime.Read(string.Empty));
        Assert.Null(KnownTime.Read(null));
    }

    [Fact]
    public void Timelines_say_day_and_time_and_never_invent_one()
    {
        TimelineEntry[] events =
        [
            new(Utc(2025, 7, 14, 12, 5), TimelineCategory.Comment, "Notiz", null, null, null),
            new(Summer, TimelineCategory.Activity, "Aktivität", null, null, null, HasTime: false),
        ];

        Assert.Equal(["14.07.2025 14:05", "15.07.2025"], TimelineRows.Of(events, _ => false).Select(r => r.Meta));
        Assert.Equal(["14.07.2025 14:05", "15.07.2025"], RecordEntries.Timeline(events).Select(r => r.Meta));
        Assert.Equal("""["14.07.2025 14:05","15.07.2025"]""", TimelineRows.Dates(events));
    }

    [Fact]
    public void Only_the_chosen_knot_of_a_path_says_its_time()
        => Assert.Equal(["14.07.", "15.07. 14:05", "16.07.2025"],
            Scenes.Timeline(["14.07. 10:00", "15.07. 14:05", "16.07.2025 08:00"], 1).Labels!.Select(l => l.Text));

    [Fact]
    public void A_release_without_a_time_is_told_in_days()
    {
        var abduction = new AgentAbduction { Timestamp = Utc(2025, 7, 12, 18), ReleasedAt = Summer, Outcome = AbductionOutcome.Rescued };

        Assert.Equal("3 Tage", AbductionRules.Duration(abduction, Utc(2025, 8, 1, 0)));
        abduction.ReleaseHasTime = true;
        Assert.Equal("2 Tage", AbductionRules.Duration(abduction, Utc(2025, 8, 1, 0)));
    }

    [Theory]
    [InlineData("InvestigationInterrogation", "HeldAt", "2025-07-14T22:00:00Z", "15.07.2025")]
    [InlineData("InvestigationInterrogation", "HeldAt", "2025-07-14T12:05:00Z", "14.07.2025 14:05")]
    [InlineData("InvestigationEvidence", "SecuredAt", "2025-01-14T23:00:00Z", "15.01.2025")]
    [InlineData("Observation", "End", "2025-01-14T23:00:00Z", "15.01.2025")]
    [InlineData("InformantMeeting", "MeetingDate", "2025-01-15T00:00:00Z", "15.01.2025")]
    [InlineData("InformantMeeting", "MeetingDate", "2025-01-15T17:20:00Z", "15.01.2025 18:20")]
    [InlineData("OperationEvidenceProtocol", "SecuredAt", "2025-01-14T23:00:00Z", "15.01.2025 00:00")]
    public void The_change_log_says_moments_in_German_time(string type, string field, string stored, string text)
    {
        var change = Assert.Single(AuditDisplay.Parse($$"""{"{{field}}":[null,"{{stored}}"],"EndHasTime":[null,false]}""", entityType: type));

        Assert.Equal(text, change.New);
    }
}

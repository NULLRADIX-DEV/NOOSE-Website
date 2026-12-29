using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Operations;

namespace NOOSE_Website.Tests.Models;

/// <summary>Order, search and figures of the alarm list, and the time left.</summary>
public sealed class AlarmListRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 11, 0, 0, DateTimeKind.Utc);

    private static EmergencyAlarmSummary Alarm(string id, bool open, EmergencyAlarmKind kind = EmergencyAlarmKind.Alarm)
        => new(id, $"Lage {id}", null, "Falk", Now, open, 1, 1, 1, null, false, kind);

    private static readonly Dictionary<string, EmergencyAlarmRowExtras> Extras = new()
    {
        ["b"] = new("Elysian Island", null, Now,
        [
            new EmergencyAlarmRow("1", "Keller", EmergencyAlarmAnswer.Coming, Now),
            new EmergencyAlarmRow("2", "Park", null, null),
        ]),
    };

    [Fact]
    public void Running_alarms_stand_first_and_open_pings_do_not_run()
    {
        EmergencyAlarmSummary[] all = [Alarm("a", false), Alarm("p", true, EmergencyAlarmKind.Ping), Alarm("b", true)];

        Assert.Equal(["b", "a", "p"], AlarmListRules.Select(all, Extras, false, null).Select(a => a.Id));
        Assert.Equal(["b"], AlarmListRules.Select(all, Extras, true, null).Select(a => a.Id));
        Assert.Equal(["Läuft", "Termin", "Beendet"], new[] { all[2], all[1], all[0] }.Select(AlarmListRules.State));
    }

    [Fact]
    public void Every_searched_word_has_to_stand_somewhere()
    {
        EmergencyAlarmSummary[] all = [Alarm("a", false), Alarm("b", false)];

        Assert.Equal(["b"], AlarmListRules.Select(all, Extras, false, "elysian park").Select(a => a.Id));
        Assert.Empty(AlarmListRules.Select(all, Extras, false, "elysian niemand"));
    }

    [Fact]
    public void Rows_count_the_called_and_name_the_open_ones()
    {
        Assert.Equal(3, AlarmListRules.Called(Alarm("a", true)));
        Assert.Equal(2, AlarmListRules.Percent(0, 5));
        Assert.Equal(63, AlarmListRules.Percent(5, 8));
        Assert.Equal("Park", AlarmListRules.OpenNames(Extras["b"].Rows));
        Assert.Equal("Niemand", AlarmListRules.OpenNames([]));
    }

    [Theory]
    [InlineData(-5, "Abgelaufen", "Noch 0:00")]
    [InlineData(30, "Noch weniger als eine Minute", "Noch 0:30")]
    [InlineData(754, "Noch 12 Minuten", "Noch 12:34")]
    [InlineData(11100, "Noch 3 Stunden", "Noch 3:05 Std.")]
    [InlineData(273600, "Noch 3 Tage", "Noch 3 Tage 4 Std.")]
    [InlineData(93600, "Noch 26 Stunden", "Noch 1 Tag 2 Std.")]
    public void The_time_left_is_said_in_words_and_counted(int seconds, string words, string count)
    {
        var left = TimeSpan.FromSeconds(seconds);

        Assert.Equal(words, AlarmWording.TimeLeft(left));
        Assert.Equal(count, AlarmWording.Countdown(left));
    }
}

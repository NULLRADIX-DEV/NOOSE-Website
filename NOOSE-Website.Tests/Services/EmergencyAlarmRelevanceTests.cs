using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Which agents an alarm change makes the banner reload for.</summary>
public sealed class EmergencyAlarmRelevanceTests
{
    private static readonly IReadOnlySet<string> Nothing = new HashSet<string>();

    private static EmergencyAlarmChange Change(EmergencyAlarmChangeKind kind, IReadOnlyCollection<string>? recipients = null,
        string? actor = "boss", string id = "al1")
        => new(id, kind, recipients, actor);

    private static IReadOnlySet<string> Showing(params string[] ids) => new HashSet<string>(ids);

    [Fact]
    public void Alarm_change_reaches_only_affected_viewers()
    {
        var triggered = Change(EmergencyAlarmChangeKind.Triggered, ["A", "B"]);
        Assert.True(EmergencyAlarmRelevance.AffectsBanner(triggered, "A", Nothing));
        Assert.True(EmergencyAlarmRelevance.AffectsBanner(triggered, "B", Nothing));
        Assert.False(EmergencyAlarmRelevance.AffectsBanner(triggered, "C", Nothing));
        Assert.False(EmergencyAlarmRelevance.AffectsBanner(triggered, "C", Showing("other")));

        var reping = Change(EmergencyAlarmChangeKind.Reping, ["A"]);
        Assert.True(EmergencyAlarmRelevance.AffectsBanner(reping, "A", Nothing));
        Assert.False(EmergencyAlarmRelevance.AffectsBanner(reping, "C", Nothing));
        Assert.True(EmergencyAlarmRelevance.AffectsBanner(reping, "C", Showing("al1")));

        foreach (var kind in new[] { EmergencyAlarmChangeKind.Ended, EmergencyAlarmChangeKind.Converted })
        {
            var ended = Change(kind, ["A", "B"]);
            Assert.True(EmergencyAlarmRelevance.AffectsBanner(ended, "C", Showing("al1")));
            Assert.False(EmergencyAlarmRelevance.AffectsBanner(ended, "A", Nothing));
            Assert.False(EmergencyAlarmRelevance.AffectsBanner(ended, "A", Showing("other")));
        }
    }

    [Fact]
    public void Unknown_recipients_reload_everyone()
    {
        foreach (var kind in new[] { EmergencyAlarmChangeKind.Triggered, EmergencyAlarmChangeKind.Reping })
        {
            Assert.True(EmergencyAlarmRelevance.AffectsBanner(Change(kind, null), "C", Nothing));
        }
        Assert.True(EmergencyAlarmRelevance.AffectsBanner(
            Change(EmergencyAlarmChangeKind.Triggered, ["A"]), null, Nothing));
        Assert.True(EmergencyAlarmRelevance.AffectsBanner(
            Change(EmergencyAlarmChangeKind.Ended, null), null, Nothing));
        Assert.True(EmergencyAlarmRelevance.AffectsBanner(
            Change((EmergencyAlarmChangeKind)99, ["A"]), "C", Nothing));
    }

    [Fact]
    public void Answered_by_other_does_not_touch_my_banner()
    {
        var byOther = Change(EmergencyAlarmChangeKind.Answered, null, "other");
        Assert.False(EmergencyAlarmRelevance.AffectsBanner(byOther, "me", Showing("al1")));
        Assert.False(EmergencyAlarmRelevance.AffectsBanner(byOther, "me", Nothing));
        Assert.True(EmergencyAlarmRelevance.AffectsBanner(byOther, "other", Showing("al1")));
        Assert.True(EmergencyAlarmRelevance.AffectsBanner(Change(EmergencyAlarmChangeKind.Answered, null, null), "me", Nothing));
    }
}

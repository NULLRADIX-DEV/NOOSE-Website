namespace NOOSE_Website.Services;

/// <summary>What happened to an alarm.</summary>
public enum EmergencyAlarmChangeKind { Triggered, Reping, Answered, Ended, Converted }

/// <summary>One alarm change; recipients are null when not known.</summary>
public sealed record EmergencyAlarmChange(string AlarmId, EmergencyAlarmChangeKind Kind,
    IReadOnlyCollection<string>? RecipientIds, string? ActorId);

/// <summary>Decides which agents' banners an alarm change touches.</summary>
public static class EmergencyAlarmRelevance
{
    /// <summary>True when the banner must reload; any doubt reloads.</summary>
    public static bool AffectsBanner(EmergencyAlarmChange change, string? meId, IReadOnlySet<string> shownIds)
    {
        if (string.IsNullOrEmpty(meId))
        {
            return true;
        }
        switch (change.Kind)
        {
            case EmergencyAlarmChangeKind.Triggered:
            case EmergencyAlarmChangeKind.Reping:
                return change.RecipientIds is null
                    || change.RecipientIds.Contains(meId)
                    || shownIds.Contains(change.AlarmId);
            case EmergencyAlarmChangeKind.Answered:
                // answers irrelevant
                return change.ActorId is null || change.ActorId == meId;
            // recipients unused here
            case EmergencyAlarmChangeKind.Ended:
            case EmergencyAlarmChangeKind.Converted:
                return shownIds.Contains(change.AlarmId);
            default:
                return true;
        }
    }
}

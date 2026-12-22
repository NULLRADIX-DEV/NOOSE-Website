using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Who may trigger, read and end an emergency alarm, and when it counts as running. Sole source of these rules.</summary>
public static class EmergencyAlarmRules
{
    /// <summary>Minutes an alarm runs when nobody set a default or the stored one is unreadable.</summary>
    public const int DefaultMinutes = 30;

    /// <summary>Shortest runtime in minutes.</summary>
    public const int MinMinutes = 1;

    /// <summary>Longest runtime in minutes.</summary>
    public const int MaxMinutes = 120;

    /// <summary>Whether the runtime lies inside the allowed span.</summary>
    public static bool IsValidMinutes(int minutes) => minutes is >= MinMinutes and <= MaxMinutes;

    /// <summary>Throws a German message when the runtime is outside the allowed span.</summary>
    public static void RequireValidMinutes(int minutes)
    {
        if (!IsValidMinutes(minutes))
        {
            throw new InvalidOperationException(
                $"Die Dauer eines Einsatzalarms muss zwischen {MinMinutes} und {MaxMinutes} Minuten liegen.");
        }
    }

    /// <summary>The stored default in minutes, or <see cref="DefaultMinutes"/> when missing or invalid.</summary>
    public static int ParseDefaultMinutes(string? raw)
        => int.TryParse(raw, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var minutes)
            && IsValidMinutes(minutes) ? minutes : DefaultMinutes;

    /// <summary>Max length of the situation.</summary>
    public const int MaxSituation = 500;

    /// <summary>Max length of the location.</summary>
    public const int MaxLocation = 128;

    /// <summary>Internal writers; never partners or read-only supervision.</summary>
    public static bool MayTrigger(ClaimsPrincipal actor) => actor.IsInternalAgent() && actor.MayWrite();

    /// <summary>Below leadership the triggerer has to say why waiting was not possible.</summary>
    public static bool NeedsReason(ClaimsPrincipal actor) => !actor.IsLeadership();

    /// <summary>Running = not ended by hand and not yet past its expiry.</summary>
    public static bool IsOpen(EmergencyAlarm alarm, DateTime nowUtc) => alarm.EndedAt is null && nowUtc < alarm.Expiry;

    /// <summary>The triggerer or leadership, always with write access.</summary>
    public static bool MayEnd(ClaimsPrincipal actor, EmergencyAlarm alarm)
        => actor.MayWrite() && (IsTriggerer(actor, alarm) || actor.IsLeadership());

    /// <summary>A classified alarm becomes a RAP operation, so its creator needs the right to assign RAP.</summary>
    public static bool MayCreateOperation(ClaimsPrincipal actor, EmergencyAlarm alarm)
        => !alarm.IsClassified || ClearanceScope.From(actor).MayAssign(DocumentClassification.Tru);

    /// <summary>Internal agents including read-only supervision; partners see nothing.</summary>
    public static bool MayRead(ClaimsPrincipal actor) => actor.IsInternalAgent();

    /// <summary>A classified call-out is read by its recipients, leadership and supervision only.</summary>
    public static bool MayReadClassified(ClaimsPrincipal actor) => actor.MayClassifiedRead();

    /// <summary>Pings are sent by leadership with write access.</summary>
    public static bool MayPing(ClaimsPrincipal actor) => MayTrigger(actor) && actor.IsLeadership();

    /// <summary>HRT members and leadership may mark a call-out classified.</summary>
    public static bool MayClassify(ClaimsPrincipal actor) => MayTrigger(actor) && (actor.IsLeadership() || actor.IsTRU());

    /// <summary>Furthest a ping's date may lie ahead.</summary>
    public const int MaxPingDays = 30;

    /// <summary>Throws a German message unless the date lies ahead, within <see cref="MaxPingDays"/>.</summary>
    public static void RequireValidSchedule(DateTime scheduledUtc, DateTime nowUtc)
    {
        if (scheduledUtc <= nowUtc.AddMinutes(MinMinutes))
        {
            throw new InvalidOperationException("Der Termin eines Pings muss in der Zukunft liegen.");
        }
        if (scheduledUtc > nowUtc.AddDays(MaxPingDays))
        {
            throw new InvalidOperationException($"Der Termin eines Pings darf höchstens {MaxPingDays} Tage voraus liegen.");
        }
    }

    /// <summary>Goes to the secret alarm channel: classified or aimed at the HRT.</summary>
    public static bool UsesSecretChannel(EmergencyAlarm alarm) => alarm.IsClassified || alarm.Target == Division.Hrt;

    private static bool IsTriggerer(ClaimsPrincipal actor, EmergencyAlarm alarm)
        => actor.GetAgentId() is { Length: > 0 } id && string.Equals(id, alarm.TriggeredById, StringComparison.Ordinal);
}

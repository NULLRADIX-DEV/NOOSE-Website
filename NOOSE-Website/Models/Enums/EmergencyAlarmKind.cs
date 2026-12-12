namespace NOOSE_Website.Models.Enums;

/// <summary>What a call-out is; persisted as int.</summary>
public enum EmergencyAlarmKind
{
    /// <summary>Emergency alarm: agents are needed now, the answer window is short.</summary>
    Alarm = 0,

    /// <summary>Ping for a set date such as an exercise: agents answer until it starts.</summary>
    Ping = 1,
}

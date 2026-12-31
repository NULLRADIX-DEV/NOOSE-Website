namespace NOOSE_Website.Models.Enums;

/// <summary>How long before its time a reminder is announced; the value is minutes.</summary>
public enum ReminderLead
{
    None = 0,
    TenMinutes = 10,
    OneHour = 60,
    OneDay = 1440,
}

/// <summary>Display labels.</summary>
public static class ReminderLeadDisplay
{
    public static string Name(ReminderLead lead) => lead switch
    {
        ReminderLead.None => "Zur Zeit selbst",
        ReminderLead.TenMinutes => "10 Minuten vorher",
        ReminderLead.OneHour => "1 Stunde vorher",
        ReminderLead.OneDay => "1 Tag vorher",
        _ => "—",
    };

    public static readonly IReadOnlyList<ReminderLead> All =
        [ReminderLead.None, ReminderLead.TenMinutes, ReminderLead.OneHour, ReminderLead.OneDay];
}

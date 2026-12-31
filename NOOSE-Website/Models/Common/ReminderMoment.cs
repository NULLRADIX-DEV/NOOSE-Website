using System.Globalization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Common;

/// <summary>Day, time and lead of a reminder as the form holds them, on the Berlin clock.</summary>
/// <param name="Text">yyyy-MM-dd for the whole day, yyyy-MM-ddTHH:mm with a time, empty for no day.</param>
public sealed record ReminderMoment(string Text, ReminderLead Lead = ReminderLead.None)
{
    private const string DayField = "yyyy-MM-dd";

    private const string ClockField = "yyyy-MM-ddTHH:mm";

    public static ReminderMoment Of(DateTime dueUtc, bool hasTime, ReminderLead lead)
        => new(MeetingTime.Local(dueUtc).ToString(hasTime ? ClockField : DayField, CultureInfo.InvariantCulture), lead);

    /// <summary>A local moment with its time.</summary>
    public static ReminderMoment At(DateTime local, ReminderLead lead)
        => new(local.ToString(ClockField, CultureInfo.InvariantCulture), lead);

    /// <summary>Tomorrow, the whole day.</summary>
    public static ReminderMoment Tomorrow(DateTime nowUtc) => Of(MeetingTime.ToUtc(MeetingTime.Local(nowUtc).Date.AddDays(1)), false, ReminderLead.None);

    public bool HasTime => Text.Contains('T');

    /// <summary>What was typed; null without a day.</summary>
    public DateTime? Local => DateTime.TryParse(Text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var moment) ? moment : null;

    /// <summary>The stored instant; an hour the clocks skip moves on.</summary>
    public DateTime? DueUtc => Local is { } local ? MeetingTime.ToUtc(local) : null;
}

using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Personnel;

namespace NOOSE_Website.Services;

/// <summary>What the grant dialog knows about the end; without an end only when chosen.</summary>
/// <param name="Unlimited">Chosen on purpose; date and time count for nothing then.</param>
/// <param name="Date">Day in Berlin; null when empty or unreadable.</param>
/// <param name="Time">Time of day in Berlin; null when empty or unreadable.</param>
/// <param name="Unreadable">Date or time holds text that is none.</param>
public readonly record struct ClearanceEndInput(bool Unlimited, DateTime? Date, TimeSpan? Time, bool Unreadable = false)
{
    /// <summary>Time offered with a day nobody chose a time for.</summary>
    public static readonly TimeSpan DefaultTime = new(23, 59, 0);

    /// <summary>The dialog's start: the end of a running grant, else an empty date.</summary>
    public static ClearanceEndInput From(ClearanceHoldingView? running)
    {
        if (running is null)
        {
            return new(false, null, DefaultTime);
        }
        return running.ValidUntil is { } until && MeetingTime.Local(until) is var local
            ? new(false, local.Date, local.TimeOfDay)
            : new(true, null, DefaultTime);
    }

    /// <summary>End in UTC; null without one or while something is missing, so ask <see cref="Problem"/> first.</summary>
    public DateTime? EndUtc
        => !Unlimited && !Unreadable && Date is { } day && Time is { } time ? MeetingTime.ToUtc(day.Date + time) : null;

    /// <summary>Why this cannot be saved; null when it can.</summary>
    public string? Problem(DateTime utcNow)
    {
        if (Unlimited)
        {
            return null;
        }
        if (Unreadable)
        {
            return "Datum oder Uhrzeit ist ungültig.";
        }
        if (Date is null)
        {
            return "Bitte ein Datum angeben oder „Unbefristet“ wählen.";
        }
        if (Time is null)
        {
            return "Bitte eine gültige Uhrzeit angeben.";
        }
        return EndUtc > utcNow ? null : ClearanceGrantRules.PastEnd;
    }

    /// <summary>Confirmation that names the end.</summary>
    public string Saved(ClearanceProgram program)
        => EndUtc is { } end
            ? $"{ClearanceGrantRules.Name(program)} vergeben bis {MeetingTime.Text(end)}."
            : $"{ClearanceGrantRules.Name(program)} unbefristet vergeben.";
}

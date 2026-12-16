namespace NOOSE_Website.Infrastructure;

/// <summary>Fixed Berlin night time per daily job; one run per Berlin day, DST-safe.</summary>
public static class DailyJobSchedule
{
    private static readonly Lazy<TimeZoneInfo> Berlin = new(FindBerlin);

    /// <summary>Europe/Berlin, or the Windows id when the IANA one is unknown.</summary>
    public static TimeZoneInfo BerlinZone => Berlin.Value;

    /// <summary>The next due moment: today's target when no run is stamped for the Berlin day, else tomorrow's.</summary>
    public static DateTime NextRunUtc(DateTime nowUtc, DateTime? lastRunUtc, TimeSpan berlinTimeOfDay)
    {
        var today = LocalDay(nowUtc);
        var ranToday = lastRunUtc is { } last && LocalDay(last) == today;
        return TargetUtc(ranToday ? today.AddDays(1) : today, berlinTimeOfDay);
    }

    /// <summary>True once the target has passed and the Berlin day has no stamped run yet (catches up a missed night).</summary>
    public static bool IsDue(DateTime nowUtc, DateTime? lastRunUtc, TimeSpan berlinTimeOfDay)
        => nowUtc >= NextRunUtc(nowUtc, lastRunUtc, berlinTimeOfDay);

    private static DateTime LocalDay(DateTime utc)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), BerlinZone).Date;

    private static DateTime TargetUtc(DateTime localDay, TimeSpan timeOfDay)
    {
        var local = DateTime.SpecifyKind(localDay.Add(timeOfDay), DateTimeKind.Unspecified);
        var zone = BerlinZone;
        if (zone.IsInvalidTime(local))
        {
            // skipped hour
            local = local.AddHours(1);
        }
        var offset = zone.IsAmbiguousTime(local)
            ? zone.GetAmbiguousTimeOffsets(local).Max()
            : zone.GetUtcOffset(local);
        return DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
    }

    private static TimeZoneInfo FindBerlin()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
        }
    }
}

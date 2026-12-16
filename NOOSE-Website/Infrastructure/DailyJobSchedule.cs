using NOOSE_Website.Services.Discord.Bot;

namespace NOOSE_Website.Infrastructure;

/// <summary>Fixed Berlin night time per daily job; one run per Berlin day, DST-safe.</summary>
public static class DailyJobSchedule
{
    /// <summary>The next due moment.</summary>
    public static DateTime NextRunUtc(DateTime nowUtc, DateTime? lastRunUtc, TimeSpan berlinTimeOfDay)
    {
        var today = LocalDay(nowUtc);
        var ranToday = lastRunUtc is { } last && LocalDay(last) == today;
        return TargetUtc(ranToday ? today.AddDays(1) : today, berlinTimeOfDay);
    }

    /// <summary>True once the target passed without a run today.</summary>
    public static bool IsDue(DateTime nowUtc, DateTime? lastRunUtc, TimeSpan berlinTimeOfDay)
        => nowUtc >= NextRunUtc(nowUtc, lastRunUtc, berlinTimeOfDay);

    private static DateTime LocalDay(DateTime utc)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), BerlinTime.Zone).Date;

    private static DateTime TargetUtc(DateTime localDay, TimeSpan timeOfDay)
    {
        var local = DateTime.SpecifyKind(localDay.Add(timeOfDay), DateTimeKind.Unspecified);
        var zone = BerlinTime.Zone;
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
}

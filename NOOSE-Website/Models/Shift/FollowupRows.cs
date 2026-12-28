using System.Globalization;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Shift;

/// <summary>Which follow-ups are shown; null is all of them.</summary>
public sealed record FollowupFilter(FollowupBucket? Bucket = null);

/// <summary>One follow-up with its place on the path.</summary>
/// <param name="Note">The note as this viewer reads it.</param>
public sealed record FollowupLine(FollowupPlanItem Item, ShiftThing Thing, string? Note);

/// <summary>The own follow-ups by day, in the order and on the path of the shift.</summary>
public static class FollowupRows
{
    public static IReadOnlyList<FilterPreset<FollowupFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        new("ueberfaellig", "Überfällig", new(FollowupBucket.Overdue)),
        new("heute", "Heute", new(FollowupBucket.Today)),
        new("woche", "Diese Woche", new(FollowupBucket.ThisWeek)),
        new("spaeter", "Später", new(FollowupBucket.Later)),
    ];

    // by day is the point of the page
    public static IReadOnlyList<ListPreset> Orders { get; } = [new("tag", "Nach Tag")];

    public static string? KeyOf(FollowupFilter filter)
        => filter.Bucket is null ? null : Presets.FirstOrDefault(p => p.Filter == filter)?.Key;

    public static FollowupFilter Read(string? key) => Presets.FirstOrDefault(p => p.Key == key)?.Filter ?? Presets[0].Filter;

    /// <summary>The lines in the order of the shift, with the path they share.</summary>
    /// <param name="notes">The notes as this viewer reads them, in the order of the items.</param>
    public static (ShiftPlan Path, IReadOnlyList<FollowupLine> Lines) Of(FollowupPlan plan, IReadOnlyList<string?> notes, DateTime nowUtc)
    {
        var path = ShiftPlan.Of([], [], plan.Items.Select(i => new FollowupDashboardItem(i.Id, i.Display, i.Href, i.DueAt, i.Note, i.HasTime)).ToList(),
            notes, [], nowUtc);
        var items = plan.Items.ToDictionary(i => i.Id, StringComparer.Ordinal);
        return (path, path.Things.Select(t => new FollowupLine(items[t.Id], t, t.Note)).ToList());
    }

    public static bool Matches(FollowupLine line, FollowupFilter filter, string? search)
        => (filter.Bucket is not { } bucket || line.Item.Bucket == bucket)
            && (string.IsNullOrWhiteSpace(search)
                || new[] { line.Item.Display, line.Item.RecordLabel, line.Note }
                    .Any(t => t?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true));

    /// <summary>What is due, in one sentence.</summary>
    public static string Sentence(FollowupPlan plan)
    {
        int Of(FollowupBucket bucket) => plan.Items.Count(i => i.Bucket == bucket);
        var (late, today) = (Of(FollowupBucket.Overdue), Of(FollowupBucket.Today));
        if (plan.Items.Count == 0)
        {
            return "Gerade musst du an nichts denken.";
        }
        if (late == 0 && today == 0)
        {
            return $"Heute ist nichts fällig, {(plan.Items.Count == 1 ? "ein Reminder kommt" : $"{NumberWords.Of(plan.Items.Count)} Reminder kommen")} noch.";
        }
        var first = late switch
        {
            0 => "Nichts ist überfällig",
            1 => "Ein Reminder ist überfällig",
            _ => $"{NumberWords.Start(NumberWords.Of(late))} Reminder sind überfällig",
        };
        return today switch
        {
            0 => $"{first}, heute kommt keiner dazu.",
            1 => $"{first}, heute ist einer fällig.",
            _ => $"{first}, heute sind {NumberWords.Of(today)} fällig.",
        };
    }

    /// <summary>Follow-ups on records this viewer may not see, only counted.</summary>
    public static string? Hidden(int hidden) => hidden switch
    {
        0 => null,
        1 => "Dazu kommt einer an einer Akte, die du nicht sehen darfst. Die Führung kann ihn umhängen.",
        _ => $"Dazu kommen {NumberWords.Of(hidden)} an Akten, die du nicht sehen darfst. Die Führung kann sie umhängen.",
    };

    public static RowView View(FollowupLine line, ShiftPlan path, DateTime nowUtc)
    {
        var (item, thing) = (line.Item, line.Thing);
        return new RowView(item.Id, item.Href ?? string.Empty, RecordNames.Short(item.Display), item.RecordLabel,
            ListWording.Summary(line.Note) ?? string.Empty, null, thing.When, thing.Pressing, Day(thing, nowUtc), path.Path(thing),
            new PreviewView(line.Note ?? $"{item.RecordLabel} wieder ansehen.", null, [("Fällig", LongDay(item)), ("Meldung", item is { HasTime: true, Lead: not ReminderLead.None } ? ReminderLeadDisplay.Name(item.Lead) : string.Empty)]))
        {
            Short = string.Empty,
        };
    }

    /// <summary>The words of a move.</summary>
    public static string MoveWord(int days) => days switch { 1 => "Einen Tag später", 7 => "Eine Woche später", _ => $"{NumberWords.Of(days)} Tage später" };

    private static string Day(ShiftThing thing, DateTime nowUtc)
        => thing.Pressure switch
        {
            ShiftPressure.Late => "Überfällig",
            ShiftPressure.Today => "Heute",
            _ when thing.Day == MeetingTime.Day(nowUtc).AddDays(1) => "Morgen",
            _ => thing.Day!.Value.ToString("dddd, d. MMMM", NumberWords.German),
        };

    private static string LongDay(FollowupPlanItem item)
        => MeetingTime.Local(item.DueAt).ToString("dddd, dd.MM.yyyy", NumberWords.German) + (item.HasTime ? $", {ReminderTimes.Clock(item.DueAt)}" : null);
}

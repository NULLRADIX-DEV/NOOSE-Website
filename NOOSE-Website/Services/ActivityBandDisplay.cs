using NOOSE_Website.Models.Timeline;

namespace NOOSE_Website.Services;

/// <summary>Groups of the chronicle's categories: five and a remainder, as its filter offers them.</summary>
public static class ActivityBandDisplay
{
    /// <summary>Number of groups including the remainder; slots are 0..Slots-1.</summary>
    public const int Slots = 6;

    /// <summary>Slot of the remainder group; also the fallback for an unmapped category.</summary>
    public const int OtherSlot = 5;

    // base to crown: routine edits at the bottom, escalations on top
    private static readonly TimelineCategory[][] Groups =
    [
        [TimelineCategory.Change, TimelineCategory.Comment],
        [
            TimelineCategory.Asset, TimelineCategory.Doc, TimelineCategory.Photo,
            TimelineCategory.Source, TimelineCategory.Observation,
        ],
        [
            TimelineCategory.Membership, TimelineCategory.Allocation, TimelineCategory.Relation,
            TimelineCategory.Link, TimelineCategory.Attendance, TimelineCategory.Agenda,
            TimelineCategory.Activity, TimelineCategory.Followup, TimelineCategory.SignOff,
        ],
        [TimelineCategory.Classification, TimelineCategory.Restoration],
        [TimelineCategory.Deletion, TimelineCategory.ThreatScore],
    ];

    private static readonly string[] Labels =
    [
        "Bearbeitung", "Inhalte", "Zuordnung", "Einstufung", "Gefährdung", "Übrige",
    ];

    private static readonly Dictionary<TimelineCategory, int> SlotByCategory = Build();

    private static Dictionary<TimelineCategory, int> Build()
    {
        var map = new Dictionary<TimelineCategory, int>();
        for (var slot = 0; slot < Groups.Length; slot++)
        {
            foreach (var category in Groups[slot])
            {
                map[category] = slot;
            }
        }
        return map;
    }

    /// <summary>Slot of a category; the remainder slot for anything unmapped.</summary>
    public static int Slot(TimelineCategory category) => SlotByCategory.GetValueOrDefault(category, OtherSlot);

    /// <summary>Categories a slot stands for; empty for the remainder slot.</summary>
    public static IReadOnlyList<TimelineCategory> Categories(int slot)
        => slot >= 0 && slot < Groups.Length ? Groups[slot] : Array.Empty<TimelineCategory>();

    /// <summary>German label of a slot.</summary>
    public static string Label(int slot) => slot >= 0 && slot < Labels.Length ? Labels[slot] : Labels[OtherSlot];
}

namespace NOOSE_Website.Models.Lists;

/// <summary>The presets of the alarm list; the filter says whether only running alarms show.</summary>
public static class AlarmListPresets
{
    public const string All = "alle";

    public const string Running = "laeuft";

    public static IReadOnlyList<FilterPreset<bool>> Everything { get; } =
    [
        new(All, "Alle Alarme", false),
        new(Running, "Nur laufende", true),
    ];
}

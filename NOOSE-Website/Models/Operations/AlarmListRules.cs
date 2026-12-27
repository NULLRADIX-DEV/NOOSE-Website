using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Operations;

/// <summary>Which alarms the list shows, in which order, and what their rows count.</summary>
public static class AlarmListRules
{
    // names a hint line has room for
    private const int NameLimit = 5;

    /// <summary>An alarm still open; an open ping waits for its date instead.</summary>
    public static bool IsRunning(EmergencyAlarmSummary alarm) => alarm.IsOpen && alarm.Kind == EmergencyAlarmKind.Alarm;

    /// <summary>"Läuft", "Termin" or "Beendet".</summary>
    public static string State(EmergencyAlarmSummary alarm)
        => IsRunning(alarm) ? "Läuft" : alarm.IsOpen ? "Termin" : "Beendet";

    public static int Called(EmergencyAlarmSummary alarm) => alarm.Coming + alarm.NotComing + alarm.Open;

    /// <summary>Share coming on the ring, never quite empty.</summary>
    public static int Percent(int coming, int called)
        => called <= 0 ? 2 : Math.Max(2, (int)Math.Round(100.0 * coming / called, MidpointRounding.AwayFromZero));

    /// <summary>Who has not answered, or "Niemand".</summary>
    public static string OpenNames(IReadOnlyList<EmergencyAlarmRow> rows)
    {
        var open = rows.Where(r => r.Answer is null).Select(r => r.Codename).ToList();
        return open.Count == 0 ? "Niemand"
            : open.Count <= NameLimit ? string.Join(", ", open)
            : $"{string.Join(", ", open.Take(NameLimit))} und {open.Count - NameLimit} weitere";
    }

    /// <summary>Running ones first, else as given; every searched word has to stand somewhere.</summary>
    public static IReadOnlyList<EmergencyAlarmSummary> Select(IReadOnlyList<EmergencyAlarmSummary> alarms,
        IReadOnlyDictionary<string, EmergencyAlarmRowExtras> extras, bool runningOnly, string? search)
    {
        var words = (search ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return alarms
            .Where(a => !runningOnly || IsRunning(a))
            .Where(a =>
            {
                if (words.Length == 0)
                {
                    return true;
                }
                var more = extras.GetValueOrDefault(a.Id);
                string?[] parts = [a.Situation, a.TriggeredByName, more?.Location, more?.Reason,
                    .. more?.Rows.Select(r => r.Codename) ?? []];
                var text = string.Join(' ', parts);
                return words.All(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
            })
            .OrderByDescending(IsRunning)
            .ToList();
    }
}

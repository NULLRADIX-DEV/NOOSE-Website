using System.Globalization;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Personnel;

/// <summary>Filter of the inactivity radar.</summary>
public sealed record SilentFilter(InactivityTier Tier = InactivityTier.None);

/// <summary>The silent agents as rows and as a page of their own; only what the radar returned.</summary>
public static class SilentRows
{
    public const string ByDays = "tage";

    private static readonly InactivityTier[] Tiers = [InactivityTier.Termination, InactivityTier.Note, InactivityTier.FollowUp];

    public static IReadOnlyList<FilterPreset<SilentFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        .. Tiers.Select(t => new FilterPreset<SilentFilter>(t.ToString(), InactivityDisplay.Tier(t), new(t))),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new(ByDays, "Die stillsten zuerst"), new(StaffRows.ByName, "Nach Codename"), new(StaffRows.ByRank, "Nach Dienstgrad"),
        new("zeichen", "Nach letztem Lebenszeichen"),
    ];

    public static bool Matches(InactivityRow row, SilentFilter filter, string? search)
        => (filter.Tier == InactivityTier.None || row.Tier == filter.Tier)
            && (string.IsNullOrWhiteSpace(search) || new[] { row.Codename, row.BadgeNumber, row.RealName }
                .Any(v => v?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true));

    public static IReadOnlyList<InactivityRow> Ordered(IEnumerable<InactivityRow> rows, string order)
        => (order switch
        {
            StaffRows.ByName => rows.OrderBy(r => r.Codename, StringComparer.CurrentCultureIgnoreCase),
            StaffRows.ByRank => rows.OrderByDescending(r => r.Rank),
            "zeichen" => rows.OrderBy(r => r.LastTraceAt),
            _ => rows.OrderByDescending(r => r.InactiveDays),
        }).ThenBy(r => r.Codename, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>"Still seit 19 Tagen", absences not counted.</summary>
    public static string Silence(InactivityRow row)
        => $"Seit {(row.InactiveDays == 1 ? "einem Tag" : $"{NumberWords.Of(row.InactiveDays)} Tagen")} still";

    /// <summary>What the last trace was.</summary>
    public static string LastTrace(InactivityRow row)
        => $"Zuletzt {InactivityDisplay.Trace(row.LastTraceKind)} am {StaffRows.Date(MonthWords.Local(row.LastTraceAt))}";

    /// <summary>An absence or a nudge that explains why nothing happens right now.</summary>
    public static string? Standing(InactivityRow row)
    {
        var parts = new List<string>();
        if (row.AbsentUntil is { } until)
        {
            parts.Add($"Abgemeldet bis {until.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}.");
        }
        if (row.NudgedAt is { } nudged)
        {
            var by = string.IsNullOrWhiteSpace(row.NudgedByName) ? string.Empty : $" von {row.NudgedByName}";
            parts.Add($"Nachgefasst am {StaffRows.Date(MonthWords.Local(nudged))}{by}.");
        }
        return parts.Count == 0 ? null : string.Join(' ', parts);
    }

    /// <summary>Why a tier may still be too low.</summary>
    public static string? Provisional(InactivityRow row, InactivityRadar radar)
        => !row.Provisional ? null
            : radar.VisitsCountedFrom is { } from
                ? $"Vorläufig: Seitenbesuche werden erst seit dem {StaffRows.Date(MonthWords.Local(from))} gezählt. Bis sie {radar.Thresholds.FollowUpDays} Tage lang gezählt wurden, bietet das Radar hier nur Nachfassen an."
                : "Vorläufig: Seitenbesuche werden erst seit kurzem gezählt.";

    public static RowView View(InactivityRow row, string order)
        => new(row.AgentId, StaffPages.Silent(row.AgentId), StaffWords.Name(row.Codename), row.BadgeNumber,
            $"{LastTrace(row)}{(row.AbsentUntil is null ? string.Empty : ", abgemeldet")}", null, $"{row.InactiveDays} {(row.InactiveDays == 1 ? "Tag" : "Tage")}",
            row.Tier == InactivityTier.Termination, order == ByDays ? InactivityDisplay.Tier(row.Tier) : null,
            StaffWords.Picture(row.AgentId, null, row.Codename, null),
            new PreviewView($"{Silence(row)}.", Standing(row), Preview(row)));

    private static IReadOnlyList<(string Label, string Value)> Preview(InactivityRow row)
        => Facts(row).Where(f => f.Value is not null).Take(PreviewView.FactLimit).Select(f => (f.Label, f.Value!)).ToList();

    /// <summary>The three traces and the days behind the figure.</summary>
    public static IReadOnlyList<FactView> Facts(InactivityRow row) =>
    [
        new("Zuletzt geschrieben", Stamp(row.LastWriteAt)),
        new("Zuletzt Akte geöffnet", Stamp(row.LastReadAt)),
        new("Zuletzt Seite besucht", Stamp(row.LastSeenAt)),
        new("Klarname", row.RealName),
        new("Dienstgrad", row.Rank is null ? null : RankDisplay.Name(row.Rank)),
        new("Abgemeldet", row.AbsentDays == 0 ? null : $"{row.AbsentDays} von {row.SilentDays} Tagen"),
    ];

    private static string? Stamp(DateTime? utc) => utc is { } at ? MonthWords.Moment(at) : null;

    /// <summary>How many are silent, for the head of the list.</summary>
    public static string Sentence(InactivityRadar radar) => radar.Rows.Count switch
    {
        0 => $"Jeder hat sich in den letzten {radar.Thresholds.FollowUpDays} Tagen gezeigt oder war abgemeldet.",
        1 => "Von einem Agenten kam lange kein Lebenszeichen, abgemeldete Tage zählen nicht mit.",
        var n => $"Von {NumberWords.Of(n)} Agenten kam lange kein Lebenszeichen, abgemeldete Tage zählen nicht mit.",
    };
}

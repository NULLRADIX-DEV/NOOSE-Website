using System.Globalization;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Nr;

/// <summary>Who reads a conversation; it decides how its messages look.</summary>
public enum TalkKind
{
    /// <summary>Colleagues among themselves.</summary>
    Team,

    /// <summary>A citizen reads along; the house is one side.</summary>
    Outside,

    /// <summary>Notes that never leave the house.</summary>
    Notes,
}

/// <summary>One message of a conversation, already as this viewer may see it.</summary>
/// <param name="Id">Unique within the conversation; stays out of the markup.</param>
/// <param name="Who">Name above the message.</param>
/// <param name="Own">Stands on the own side.</param>
/// <param name="At">UTC time of writing.</param>
/// <param name="Text">Plain wording, read out when it arrives.</param>
public sealed record TalkLine(string Id, string Who, bool Own, DateTime At, string Text)
{
    /// <summary>Account behind the name; null wherever the reader must not learn it.</summary>
    public string? WhoId { get; init; }

    /// <summary>UTC time of the last change by its author.</summary>
    public DateTime? EditedAt { get; init; }

    /// <summary>This reader may see what stood there before.</summary>
    public bool History { get; init; }

    /// <summary>Who reads this one, where a conversation mixes readers.</summary>
    public string? Mark { get; init; }

    /// <summary>Stays in the house although the conversation as a whole does not.</summary>
    public bool Note { get; init; }

    /// <summary>There is something to do with this message.</summary>
    public bool Tools { get; init; }

    /// <summary>Something hangs below it, such as a file.</summary>
    public bool Attached { get; init; }

    /// <summary>Picture while it is pointed at.</summary>
    public Scene? Scene { get; init; }
}

/// <summary>A message with what stands above it.</summary>
/// <param name="Day">The day, on its first message only.</param>
/// <param name="New">The mark for what is new stands above it.</param>
/// <param name="Head">Opens a run, so name and time stand above it.</param>
public sealed record TalkRow(TalkLine Line, string? Day, bool New, bool Head);

/// <summary>How a conversation is divided into days and runs.</summary>
public static class TalkRuns
{
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(5);

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <param name="lines">Oldest first.</param>
    /// <param name="firstNew">Id of the message the mark for what is new stands above.</param>
    public static IReadOnlyList<TalkRow> Of(IReadOnlyList<TalkLine> lines, string? firstNew, DateTime nowUtc)
    {
        var rows = new List<TalkRow>(lines.Count);
        TalkLine? before = null;
        foreach (var line in lines)
        {
            var turned = before is null || MonthWords.Local(before.At).Date != MonthWords.Local(line.At).Date;
            var fresh = line.Id == firstNew;
            var goesOn = !turned && !fresh && before!.Own == line.Own && before.Who == line.Who && before.WhoId == line.WhoId
                && before.Mark == line.Mark
                && line.At - before.At <= Pause;
            rows.Add(new TalkRow(line, turned ? Day(line.At, nowUtc) : null, fresh, !goesOn));
            before = line;
        }
        return rows;
    }

    /// <summary>Id of the first unanswered message; null if none waits or nothing was ever answered.</summary>
    public static string? Unanswered(IReadOnlyList<TalkLine> lines)
    {
        var at = lines.Count;
        while (at > 0 && !lines[at - 1].Own)
        {
            at--;
        }
        return at > 0 && at < lines.Count ? lines[at].Id : null;
    }

    /// <summary>Messages after the newest one known, oldest first; none on opening.</summary>
    public static IReadOnlyList<TalkLine> Since(IReadOnlyList<TalkLine> lines, IReadOnlySet<string>? known)
    {
        if (known is null)
        {
            return [];
        }
        var at = lines.Count;
        while (at > 0 && !known.Contains(lines[at - 1].Id))
        {
            at--;
        }
        return lines.Skip(at).ToList();
    }

    public static string Day(DateTime utc, DateTime nowUtc)
    {
        var (day, today) = (MonthWords.Local(utc).Date, MonthWords.Local(nowUtc).Date);
        return day == today ? "Heute"
            : day == today.AddDays(-1) ? "Gestern"
            : day.ToString(day.Year == today.Year ? "dddd, d. MMMM" : "dddd, d. MMMM yyyy", German);
    }

    public static string Time(DateTime utc) => MonthWords.Local(utc).ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>"bearbeitet 14:05", with the day where it is another one.</summary>
    public static string? Edited(TalkLine line) => line.EditedAt is not { } at ? null
        : MonthWords.Local(at).Date == MonthWords.Local(line.At).Date ? $"bearbeitet {Time(at)}"
        : $"bearbeitet {MonthWords.Moment(at)}";
}

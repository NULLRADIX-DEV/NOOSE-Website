using System.Globalization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Presentations;

namespace NOOSE_Website.Models.Scenes;

/// <summary>Pictures of the duty pages: a day with its clock, a table with its seats, a written slide.</summary>
public static class DutyScenes
{
    /// <summary>Seats one table draws.</summary>
    public const int SeatLimit = 60;

    private const int LineLimit = 8;

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>The day of a local start, its hour on the ring around it.</summary>
    /// <param name="clock">False for a whole day.</param>
    /// <param name="whole">What a day without an hour is called.</param>
    public static Scene Day(DateTime start, bool clock, string whole = "Ganztägig") => new("statistik", new Dictionary<string, object?>(StringComparer.Ordinal)
    {
        ["bild"] = "tagblatt",
        ["tag"] = start.Day,
        ["minute"] = clock ? (int)start.TimeOfDay.TotalMinutes : -1,
        ["monat"] = start.ToString("MMMM", German),
        ["zeit"] = clock ? start.ToString("HH:mm", CultureInfo.InvariantCulture) : whole,
    });

    /// <summary>One seat per agent; numbers only, no names.</summary>
    /// <param name="current">The seat pointed at.</param>
    public static Scene Table(IReadOnlyList<MeetingAttendanceStatus> seats, int current = -1)
        => new("statistik", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["bild"] = "runde",
            ["plaetze"] = seats.Take(SeatLimit).Select(s => s switch
            {
                MeetingAttendanceStatus.Present => 1,
                MeetingAttendanceStatus.SignedOff => 2,
                MeetingAttendanceStatus.Missing => 3,
                _ => 0,
            }).ToArray(),
            ["current"] = current < SeatLimit ? current : -1,
        });

    /// <summary>A slide with its words, drawn where no picture of it exists.</summary>
    /// <param name="href">Where its label leads.</param>
    public static Scene Slide(string title, string? text, string? foot, string? href)
        => new("vorschau", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["folie"] = true,
            ["art"] = foot ?? string.Empty,
            ["title"] = title,
            ["text"] = string.Join('\n', (text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries).Take(LineLimit)),
        }, Scene.LocalAddress(href) is { } target ? [new SceneLabel("u", "Präsentation öffnen", Href: target)] : []);

    /// <summary>The first slide of a presentation: its picture where it has one, else its words.</summary>
    public static Scene Cover(PresentationCover? cover, string presentation, string? foot, string href)
        => cover is null ? Slide(presentation, null, foot, href)
            : cover.ImageId is { Length: > 0 } image ? Scenes.Slide($"/dateien/textbilder/{image}", cover.Title ?? presentation, foot)
            : Slide(string.IsNullOrWhiteSpace(cover.Title) ? presentation : cover.Title, cover.Text, foot, href);
}

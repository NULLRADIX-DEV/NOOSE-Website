using System.Text.Json;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Nr;

/// <summary>A record's timeline as entries along one path; long lists stay small on the page.</summary>
public static class TimelineRows
{
    /// <summary>One entry per event; the picture is the path, or the photo the event is about.</summary>
    public static List<EntryView> Of(IReadOnlyList<TimelineEntry> entries, Func<TimelineEntry, bool> isNew)
        => entries.Select((e, i) =>
        {
            var date = RecordEntries.Moment(e.Timestamp, e.HasTime);
            var fresh = isNew(e);
            var href = Scenes.Scene.LocalAddress(e.Href);
            var photo = Scenes.Scene.LocalAddress(e.ImageUrl);
            return new EntryView(e.Title, fresh ? $"Neu, {date}" : date, TimelineCategoryDisplay.Name(e.Category),
                e.Detail, href, fresh,
                photo is null ? Scenes.Scenes.Trail(i) : Scenes.Scenes.Marked(Scenes.Scenes.Photo(photo, e.Title, date), e.ImageMarks ?? PhotoMarkSet.Empty),
                photo is not null && href is null);
        }).ToList();

    /// <summary>The events of the chosen categories; nothing chosen means all of them.</summary>
    public static IEnumerable<TimelineEntry> Narrow(IEnumerable<TimelineEntry> entries, IReadOnlySet<TimelineCategory> chosen)
        => chosen.Count == 0 ? entries : entries.Where(e => chosen.Contains(e.Category));

    /// <summary>One changed field as a line; a first value and a removed one say so.</summary>
    public static string Change(AuditDisplay.FieldChange change)
    {
        // dash means empty
        static bool None(string value) => string.IsNullOrWhiteSpace(value) || value == "—";
        return (None(change.Alt), None(change.New)) switch
        {
            (true, true) => $"{change.Field}: leer",
            (true, false) => $"{change.Field}: {change.New}",
            (false, true) => $"{change.Field}: vorher {PageText.Then(change.Alt, "jetzt leer")}",
            _ => $"{change.Field}: vorher {PageText.Then(change.Alt, $"jetzt {change.New}")}",
        };
    }

    /// <summary>The value of <c>data-pfad</c>: the day and time of every knot, in the order of the entries.</summary>
    public static string Dates(IReadOnlyList<TimelineEntry> entries)
        => JsonSerializer.Serialize(entries.Select(e => RecordEntries.Moment(e.Timestamp, e.HasTime)));
}

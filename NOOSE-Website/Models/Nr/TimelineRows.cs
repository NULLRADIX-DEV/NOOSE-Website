using System.Text.Json;
using NOOSE_Website.Models.People;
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
            var date = PersonEntries.Date(e.Timestamp);
            var fresh = isNew(e);
            var href = Scenes.Scene.LocalAddress(e.Href);
            var photo = Scenes.Scene.LocalAddress(e.ImageUrl);
            return new EntryView(e.Title, fresh ? $"Neu, {date}" : date, TimelineCategoryDisplay.Name(e.Category),
                e.Detail, href, fresh,
                photo is null ? Scenes.Scenes.Trail(i) : Scenes.Scenes.Photo(photo, e.Title, date),
                photo is not null && href is null);
        }).ToList();

    /// <summary>The value of <c>data-pfad</c>: the date of every knot, in the order of the entries.</summary>
    public static string Dates(IReadOnlyList<TimelineEntry> entries)
        => JsonSerializer.Serialize(entries.Select(e => PersonEntries.Date(e.Timestamp)));
}

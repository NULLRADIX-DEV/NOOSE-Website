using System.Globalization;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Taskforces;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Shift;

/// <summary>A record the agent follows, or one of its unread changes.</summary>
/// <param name="Type">Null for a change whose record is no longer in the list.</param>
/// <param name="Notice">The unread change.</param>
public sealed record WatchedRecord(string Display, string? Href, string? Type, DateTime FollowedAt, Notification? Notice);

/// <summary>One line of a topic; a notice is marked as read by opening it.</summary>
/// <param name="Notice">The notice behind the line.</param>
/// <param name="Thing">The thing behind the line.</param>
public sealed record ShiftLine(string Key, EntryView Entry, Notification? Notice = null, ShiftThing? Thing = null);

/// <summary>Lines of the shift that nobody has to work off.</summary>
public static class ShiftNews
{
    /// <summary>Followed records, unread changes first.</summary>
    public static List<WatchedRecord> Watched(IReadOnlyList<FollowedRecord> followed, IReadOnlyList<Notification> changes)
    {
        // one notice per record
        var byHref = changes
            .Where(n => !string.IsNullOrWhiteSpace(n.Href))
            .GroupBy(n => n.Href!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(n => n.CreatedAt).First(), StringComparer.OrdinalIgnoreCase);
        var rows = new List<WatchedRecord>();
        var matched = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in followed.Where(f => f.Accessible))
        {
            Notification? notice = null;
            if (record.Href is not null && byHref.TryGetValue(record.Href, out var change))
            {
                notice = change;
                matched.Add(change.Id);
            }
            rows.Add(new WatchedRecord(record.Display, record.Href, record.Type, record.CreatedAt, notice));
        }
        rows.AddRange(changes.Where(n => !matched.Contains(n.Id))
            .Select(n => new WatchedRecord(PageText.Commas(n.Title), n.Href, null, n.CreatedAt, n)));
        return rows
            .OrderByDescending(r => r.Notice is not null)
            .ThenByDescending(r => r.Notice?.CreatedAt)
            .ToList();
    }

    /// <summary>Mentions, chats and changed records, the newest first.</summary>
    public static List<ShiftLine> Lines(IReadOnlyList<Notification> mentions, IReadOnlyList<TaskforceActivity> chats,
        IReadOnlyList<WatchedRecord> watched)
        => mentions.Select(n => (n.CreatedAt, Line: new ShiftLine($"n:{n.Id}",
                new EntryView(PageText.Commas(n.Title), RecordEntries.Moment(n.CreatedAt), "Erwähnung", $"Am {MonthWords.Moment(n.CreatedAt)}.",
                    Scene: Scenes.Scenes.Figure("glocke")), n)))
            .Concat(chats.Select(c => (CreatedAt: c.LastAtUtc, Line: new ShiftLine($"c:{c.TaskforceId}",
                new EntryView(c.Name, RecordEntries.Moment(c.LastAtUtc), Messages(c.Count),
                    $"Zuletzt am {MonthWords.Moment(c.LastAtUtc)}{(string.IsNullOrWhiteSpace(c.LastAuthor) ? null : $" von {c.LastAuthor}")}.",
                    $"/taskforces/{c.TaskforceId}?tab=chat", Scene: Scenes.Scenes.Group(null))))))
            .Concat(watched.Where(w => w.Notice is not null).Select(w => (w.Notice!.CreatedAt, Line: new ShiftLine($"w:{w.Notice.Id}",
                new EntryView(RecordNames.Short(w.Display), RecordEntries.Moment(w.Notice.CreatedAt), w.Type is { } type ? RecordTypeDisplay.Name(type) : "Geändert",
                    $"Geändert am {MonthWords.Moment(w.Notice.CreatedAt)}.", Scene: Scenes.Scenes.Figure("auge")), w.Notice))))
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => x.Line)
            .ToList();

    /// <summary>Kept records that need care, then followed ones without news.</summary>
    public static List<ShiftLine> Records(IReadOnlyList<KeptRecord> kept, IReadOnlyList<WatchedRecord> watched)
        => Aging(kept).OrderByDescending(k => k.Level).ThenBy(k => k.ReferenceUtc)
            .Select(k => new ShiftLine($"k:{k.RecordType}:{k.Id}",
                new EntryView(k.Name, RecencyLevelDisplay.Name(k.Level), RecordTypeDisplay.Name(k.RecordType),
                    $"{k.Role}, {k.CaseNumber}, zuletzt am {MonthWords.Local(k.ReferenceUtc).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}.",
                    k.Href, k.Level == RecencyLevel.Stale, Scenes.Scenes.Figure("wieder"))))
            .Concat(watched.Where(w => w.Notice is null).Select((w, i) => new ShiftLine($"f:{i}:{w.Href}",
                new EntryView(RecordNames.Short(w.Display), "Beobachtet", w.Type is { } type ? RecordTypeDisplay.Name(type) : null,
                    $"Du folgst der Akte {ListWording.Since(w.FollowedAt, DateTime.UtcNow)}.", w.Href, Scene: Scenes.Scenes.Figure("auge")))))
            .ToList();

    /// <summary>Kept records that are no longer fresh.</summary>
    public static IReadOnlyList<KeptRecord> Aging(IReadOnlyList<KeptRecord> kept)
        => kept.Where(k => k.Level != RecencyLevel.Fresh).ToList();

    /// <summary>Appointments, meetings and own sign-offs of today; tasks and follow-ups stand in their own topic.</summary>
    /// <param name="now">Local, like the entries.</param>
    public static List<ShiftLine> Today(IReadOnlyList<CalendarEntry> entries, DateTime now)
        => entries.Where(e => !e.Obsolete && e.Source is CalendarSource.Appointment or CalendarSource.Meeting or CalendarSource.Absence)
            // the service counts the next midnight in
            .Where(e => e.StartLocal < now.Date.AddDays(1) && (e.EndLocal ?? e.StartLocal) >= now.Date)
            .OrderBy(e => e.WholeDay || e.StartLocal.Date < now.Date)
            .ThenBy(e => e.StartLocal)
            .Select(e =>
            {
                var whole = e.WholeDay || e.StartLocal.Date < now.Date;
                var over = !whole && (e.EndLocal ?? e.StartLocal.AddHours(1)) < now;
                return new ShiftLine($"h:{e.Id}", new EntryView(e.Title, whole ? "Ganztags" : WhenWords.Time(e.StartLocal),
                    over ? "Vorbei" : CalendarPlan.Word(e.Source), $"{WhenWords.Span(e.StartLocal, e.EndLocal, e.WholeDay)}.",
                    Scene.LocalAddress(e.Href), Scene: DutyScenes.Day(whole ? now.Date : e.StartLocal, !whole)));
            })
            .ToList();

    /// <summary>What others changed, the newest first.</summary>
    public static List<ShiftLine> Events(IReadOnlyList<ChronikEvent> events)
    {
        var dates = events.Select(e => RecordEntries.Moment(e.Timestamp)).ToList();
        return events.Select((e, i) => new ShiftLine($"e:{i}",
                new EntryView(e.Name, dates[i], RecordTypeDisplay.Name(e.EntityType),
                    $"{e.Title}, {e.ActorName ?? "System"}, {MonthWords.Moment(e.Timestamp)}.",
                    e.RecordDeleted ? null : Scene.LocalAddress(e.Href), Scene: Scenes.Scenes.Timeline(dates, i, still: false)) { Agents = NamedAgent.Of(e.ActorId, e.ActorName) }))
            .ToList();
    }

    private static string Messages(int count) => count == 1 ? "1 Nachricht" : $"{count} Nachrichten";
}

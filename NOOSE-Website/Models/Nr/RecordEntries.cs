using System.Globalization;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Nr;

/// <summary>Entries any record page builds from the shared record parts; plain text only.</summary>
public static class RecordEntries
{
    /// <summary>Contacts, pins and parts one picture draws at most.</summary>
    public const int DrawnLimit = 12;

    /// <summary>Longest plain text of an entry.</summary>
    public const int TextLimit = 600;

    // beyond this the path needs no labels of its own
    private const int PathLimit = 12;

    /// <summary>Long text without markup and mentions, cut without splitting a sign; null when empty.</summary>
    public static string? Plain(string? text, int limit = TextLimit)
    {
        var plain = MentionParser.Strip(HtmlCleanup.PlainText(text)).Trim();
        if (plain.Length == 0)
        {
            return null;
        }
        return plain.Length <= limit
            ? plain
            : plain[..(char.IsHighSurrogate(plain[limit - 1]) ? limit - 1 : limit)].TrimEnd() + "…";
    }

    /// <summary>Day and month, the year only when it differs.</summary>
    public static string Date(DateTime utc)
    {
        var local = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        return local.ToString(local.Year == DateTime.Now.Year ? "dd.MM." : "dd.MM.yyyy", CultureInfo.InvariantCulture);
    }

    /// <summary>"28.12. 14:30" in German time; without a known time only the day.</summary>
    public static string Moment(DateTime utc, bool hasTime = true)
    {
        var (local, now) = (MeetingTime.Local(utc), MeetingTime.Local(DateTime.UtcNow));
        var day = local.ToString(local.Year == now.Year ? "dd.MM." : "dd.MM.yyyy", CultureInfo.InvariantCulture);
        return hasTime ? $"{day} {local.ToString("HH:mm", CultureInfo.InvariantCulture)}" : day;
    }

    /// <summary>The web around a record; beyond its limit it shows the page of contacts holding the chosen one.</summary>
    public static Scene Web(IReadOnlyList<(string Name, string? Href)> contacts, int current)
    {
        // whoever is tied twice stands in the web once
        var unique = contacts.DistinctBy(Who).ToList();
        var at = current < 0 ? -1 : unique.FindIndex(c => Who(c) == Who(contacts[current]));
        var start = at < 0 ? 0 : at / DrawnLimit * DrawnLimit;
        return Scenes.Scenes.Web(unique.Skip(start).Take(DrawnLimit).Select(c => (Bare(c.Name), c.Href)).ToList(),
            at < 0 ? -1 : at - start);

        static string Who((string Name, string? Href) contact) => contact.Href ?? contact.Name;
    }

    // the entry beside the picture tells the file number
    private static string Bare(string name)
    {
        var at = name.LastIndexOf(" (", StringComparison.Ordinal);
        if (at <= 0 || !name.EndsWith(')'))
        {
            return name;
        }
        var number = name[(at + 2)..^1];
        return number.Contains('-') && number.Any(char.IsAsciiDigit)
            && number.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '-')
            ? name[..at]
            : name;
    }

    /// <summary>Newest first; the path has one knot per entry.</summary>
    public static List<EntryView> Timeline(IReadOnlyList<TimelineEntry> entries, int take = int.MaxValue)
    {
        var shown = entries.Take(take).ToList();
        var dates = shown.Select(e => Moment(e.Timestamp, e.HasTime)).ToList();
        return shown.Select((e, i) => new EntryView(e.Title, dates[i],
                string.Join(", ", new[] { TimelineCategoryDisplay.Name(e.Category), e.ActorName }
                    .Where(x => !string.IsNullOrWhiteSpace(x))),
                Plain(e.Detail), Scene.LocalAddress(e.Href),
                Scene: Path(dates, i)) { Agents = NamedAgent.Of(e.ActorId, e.ActorName) })
            .ToList();
    }

    /// <summary>The newest events for an overview: the kind at the end of the line, who did it on the stage.</summary>
    public static List<EntryView> Recent(IReadOnlyList<TimelineEntry> entries, int take = OverviewTopics.RowLimit)
        => Timeline(entries, take)
            .Select((e, i) => e with
            {
                Sub = TimelineCategoryDisplay.Name(entries[i].Category),
                More = OverviewTopics.Sentences(e.More, entries[i].ActorName),
            })
            .ToList();

    /// <summary>The path of a short list at one of its knots; none for a long one.</summary>
    public static Scene? Path(IReadOnlyList<string> dates, int current)
        => dates.Count > PathLimit ? null : Scenes.Scenes.Timeline(dates, current, still: false);

    public static List<EntryView> Comments(IReadOnlyList<Comment> comments)
        => comments.Select(c =>
        {
            var (title, rest) = NoteText.Plain(c.Text);
            return new EntryView(title.Length == 0 && rest is null ? "Notiz" : title, Moment(c.CreatedAt), c.AuthorName,
                Plain(rest), Scene: Scenes.Scenes.Figure("schrift")) { Agents = NamedAgent.Of(c.CreatedById, c.AuthorName) };
        }).ToList();

    public static List<EntryView> Followups(IReadOnlyList<FollowupItem> items)
        => items.Select(w =>
        {
            var (title, rest) = NoteText.Plain(w.Note);
            return new EntryView(title.Length == 0 && rest is null ? "Reminder" : title,
                w.HasTime ? $"{Date(w.DueAt)}, {ReminderTimes.Clock(w.DueAt)}" : Date(w.DueAt),
                w.Done ? "Erledigt" : $"Zuständig: {w.ResponsibleCodename ?? "niemand"}", Plain(rest),
                Urgent: w.Overdue && !w.Done, Scene: Scenes.Scenes.Figure("wieder")) { Agents = NamedAgent.Of(w.ResponsibleAgentId, w.ResponsibleCodename) };
        }).ToList();

    public static List<EntryView> Sources(IReadOnlyList<Source> sources)
        => sources.Select(q => new EntryView(q.Title, SourceTypeDisplay.Name(q.Type), Moment(q.CreatedAt), Plain(q.Description),
                Scene: Scenes.Scenes.Figure("klammer")))
            .ToList();

    public static List<EntryView> Investigations(IReadOnlyList<InvestigationListItem> rows)
        => rows.Select(r => new EntryView(r.Title, InvestigationDisplay.Name(r.Status),
                string.Join(", ", new[] { r.CaseNumber, r.TaskforceName }.Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: $"/ermittlungen/{r.Id}?tab={InvestigationTabs.People}", Scene: Scenes.Scenes.Figure("lupe")))
            .ToList();
}

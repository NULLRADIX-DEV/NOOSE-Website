using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Appointments;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;

namespace NOOSE_Website.Models.Appointments;

/// <summary>What the overview of an appointment has loaded beside it; null is still loading.</summary>
public sealed record AppointmentRecordData(IReadOnlyList<TimelineEntry>? Timeline, IReadOnlyList<LinkDisplay>? Links,
    IReadOnlyList<Tag> Tags, string? Description)
{
    public static AppointmentRecordData Loading { get; } = new(null, null, [], null);
}

/// <summary>What the viewer does next with an appointment.</summary>
public enum AppointmentStep
{
    None,
    Edit,
    /// <summary>It is over, nobody has said whether it took place.</summary>
    Finish,
    Reschedule,
}

/// <summary>Sections, overview and next step of an appointment.</summary>
public static class AppointmentRecord
{
    public const string Master = OrgSections.Master;
    public const string People = "teilnehmer";
    public const string Links = "verknuepfungen";
    public const string Comments = "kommentare";
    public const string Sources = "quellen";
    public const string History = OrgSections.Timeline;

    private const string Group = "Termin";
    private const string Course = "Verlauf";

    public static string Address(string id) => $"{CalendarPlan.Address}/{Uri.EscapeDataString(id)}";

    public static IReadOnlyList<SectionLink> Sections(string id)
    {
        var record = Address(id);
        SectionLink Section(string slug, string name, string group, string question) => new(slug, name, group, question, $"{record}?tab={slug}");
        return
        [
            new(OrgSections.List, "Zum Kalender", string.Empty, string.Empty, CalendarPlan.Address),
            new(OrgSections.Overview, "Überblick", Group, "Worum geht es?", record),
            Section(Master, "Eckdaten", Group, "Worum geht es genau?"),
            Section(People, "Teilnehmer", Group, "Wer kommt?"),
            Section(Links, "Akten", Group, "Worum dreht es sich?"),
            Section(Comments, "Notizen", Course, "Was sollten Kollegen wissen?"),
            Section(Sources, "Quellen", Course, "Worauf stützt es sich?"),
            Section(History, "Zeitstrahl", Course, "Was ist der Reihe nach passiert?"),
        ];
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List)
            ?? links.First(l => l.Slug == OrgSections.Overview);

    /// <summary>Its creator or the leadership; never who only reads.</summary>
    public static bool MayEdit(Appointment appointment, ClaimsPrincipal user)
        => user.MayWrite() && (user.IsLeadership() || (appointment.CreatedById is { Length: > 0 } author && author == user.GetAgentId()));

    public static DateTime Start(Appointment appointment) => MonthWords.Local(appointment.Start);

    public static DateTime? End(Appointment appointment) => appointment.End is { } end ? MonthWords.Local(end) : null;

    /// <summary>The appointment is behind us; a whole day ends with it.</summary>
    public static bool Past(Appointment appointment, DateTime now)
        => appointment.AllDay ? (End(appointment) ?? Start(appointment)).Date < now.Date : (End(appointment) ?? Start(appointment)) < now;

    public static AppointmentStep NextStep(Appointment appointment, bool mayEdit, DateTime now)
        => !mayEdit ? AppointmentStep.None : appointment.Status switch
        {
            AppointmentStatus.Planned when Past(appointment, now) => AppointmentStep.Finish,
            AppointmentStatus.Postponed => AppointmentStep.Reschedule,
            _ => AppointmentStep.Edit,
        };

    /// <summary>When, where and with whom, in one sentence.</summary>
    /// <param name="mine">The viewer takes part.</param>
    public static string Sentence(Appointment appointment, int people, bool mine, DateTime now)
    {
        var start = Start(appointment);
        var when = WhenWords.Start(start, appointment.AllDay, now);
        var place = WhenWords.At(appointment.Location) is { } at ? $" {at}" : string.Empty;
        if (appointment.Status == AppointmentStatus.Canceled)
        {
            return $"Abgesagt. Geplant war {WhenWords.Lower(when)}{place}.";
        }
        if (appointment.Status == AppointmentStatus.Postponed)
        {
            return $"Verschoben. Geplant war {WhenWords.Lower(when)}{place}.";
        }
        var past = Past(appointment, now);
        var who = (people, mine, past) switch
        {
            (0, _, _) => past ? "ohne Teilnehmer" : "noch ohne Teilnehmer",
            (1, true, false) => "nur du nimmst teil",
            (1, true, true) => "nur du warst eingetragen",
            (1, false, false) => "eine Person nimmt teil",
            (1, false, true) => "eine Person war eingetragen",
            (_, _, false) => $"{WhenWords.Number(people)} nehmen teil",
            _ => $"{WhenWords.Number(people)} waren eingetragen",
        };
        return $"{when}{place}, {who}.";
    }

    public static Scene Picture(Appointment appointment) => DutyScenes.Day(Start(appointment), !appointment.AllDay);

    public static IReadOnlyList<FactView> Facts(Appointment appointment, IReadOnlyList<string> people, DateTime now) =>
    [
        new("Zeit", WhenWords.Span(Start(appointment), End(appointment), appointment.AllDay)),
        new("Art", AppointmentCategoryDisplay.Name(appointment.Category)),
        new("Status", AppointmentStatusDisplay.Name(appointment.Status),
            Urgent: appointment.Status == AppointmentStatus.Planned && Past(appointment, now)),
        new("Datum", Start(appointment).ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture)),
        new("Ort", appointment.Location),
        new("Teilnehmer", people.Count == 0 ? null : WhenWords.Names(people)),
        new("Sichtbar für", appointment.Visibility == AppointmentVisibilityLevel.Public ? null
            : AppointmentVisibilityLevelDisplay.Help(appointment.Visibility).TrimEnd('.')),
        new("Angelegt", MonthWords.Moment(appointment.CreatedAt)),
    ];

    public static FileView Overview(Appointment appointment, IReadOnlyList<string> people, bool mine, DateTime now)
        => new(Picture(appointment), $"Termin, {appointment.CaseNumber}", Sentence(appointment, people.Count, mine, now),
            Facts(appointment, people, now));

    /// <summary>The chapters behind the topics of the overview.</summary>
    public static IReadOnlyList<FileChapter> Chapters(Appointment appointment, IReadOnlyList<OrgAgent> people, AppointmentRecordData data,
        IReadOnlyList<SectionLink> links)
    {
        List<SectionLink> Way(string slug, int total, string word)
            => FileRecordEntries.Group(links, Group, (slug, total, word)).Where(l => l.Slug == slug).ToList();

        var course = data.Timeline is { } timeline ? RecordEntries.Recent(timeline) : null;
        var related = data.Links is { } all ? FileRecordEntries.Ordered(all) : null;
        var profile = new List<EntryView>();
        if (data.Description is { } description)
        {
            profile.Add(new("Beschreibung", More: description, Scene: Scenes.Scenes.Figure("schrift")));
        }
        if (data.Tags.Count > 0)
        {
            profile.Add(FileRecordEntries.TagEntry(data.Tags));
        }
        return
        [
            new("teilnehmer", "Wer kommt", "Wer kommt?", Scenes.Scenes.Figure("gruppe"),
                OrgEntries.Agents(people, FileRecordEntries.ChapterLimit), "Noch niemand eingetragen.", Way(People, people.Count, "Teilnehmer")),
            new("verlauf", "Verlauf", "Was ist zuletzt passiert?", course?.FirstOrDefault()?.Scene ?? Picture(appointment), course,
                "Noch nichts passiert.", links.Where(l => l.Slug == History).ToList()),
            new("inhalt", "Worum es geht", "Worum dreht es sich?",
                related is { Count: > 0 } ? FileRecordEntries.Web(related, -1) : Scenes.Scenes.Figure("klammer"),
                related is null ? null : FileRecordEntries.Links(related, FileRecordEntries.ChapterLimit), "Noch keine Akte verknüpft.",
                Way(Links, related?.Count ?? 0, "Akten")),
            new("stand", "Stand", "Worum geht es genau?", Scenes.Scenes.Figure("schrift"), data.Timeline is null ? null : profile,
                string.Empty, links.Where(l => l.Slug == Master).ToList()),
        ];
    }

    /// <summary>The participants as entries of the shared kind.</summary>
    public static List<OrgAgent> Participants(IEnumerable<AppointmentAssignment> assignments)
        => assignments.Select(a => new OrgAgent(a.Id, a.AgentId, a.Agent?.Codename ?? "?", OrgEntries.RankName(a.Agent), false)).ToList();

    /// <summary>The form of a stored appointment, its times local.</summary>
    public static AppointmentInput InputOf(Appointment appointment) => new()
    {
        Title = appointment.Title,
        Category = appointment.Category,
        Status = appointment.Status,
        Location = appointment.Location,
        Start = Start(appointment),
        End = End(appointment),
        AllDay = appointment.AllDay,
        Description = appointment.Description,
        Visibility = appointment.Visibility,
    };
}

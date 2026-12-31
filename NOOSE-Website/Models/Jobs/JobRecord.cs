using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Jobs;

/// <summary>What the overview of a task has loaded beside the task; null is still loading.</summary>
public sealed record JobRecordData(IReadOnlyList<TimelineEntry>? Timeline, IReadOnlyList<LinkDisplay>? Links, IReadOnlyList<Tag> Tags,
    string? Description)
{
    public static JobRecordData Loading { get; } = new(null, null, [], null);
}

/// <summary>Sections, overview and next step of a task.</summary>
public static class JobRecord
{
    public const string Master = OrgSections.Master;
    public const string Agents = "beteiligte";
    public const string Links = "verknuepfungen";
    public const string Comments = "kommentare";
    public const string Sources = "quellen";
    public const string History = OrgSections.Timeline;

    private const string Group = "Aufgabe";
    private const string Course = "Verlauf";

    public static string Address(string id) => $"{JobBoardRules.Address}/{Uri.EscapeDataString(id)}";

    public static IReadOnlyList<SectionLink> Sections(string id)
    {
        var record = Address(id);
        SectionLink Section(string slug, string name, string group, string question) => new(slug, name, group, question, $"{record}?tab={slug}");
        return
        [
            new(OrgSections.List, "Alle Aufgaben", string.Empty, string.Empty, JobBoardRules.Address),
            new(OrgSections.Overview, "Überblick", Group, "Worum geht es?", record),
            Section(Master, "Eckdaten", Group, "Was genau ist zu tun?"),
            Section(Agents, "Agenten", Group, "Wer kümmert sich?"),
            Section(Links, "Akten", Group, "Worum dreht es sich?"),
            Section(Comments, "Notizen", Course, "Was sollten Kollegen wissen?"),
            Section(Sources, "Quellen", Course, "Worauf stützt es sich?"),
            Section(History, "Zeitstrahl", Course, "Was ist der Reihe nach passiert?"),
        ];
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List)
            ?? links.First(l => l.Slug == OrgSections.Overview);

    public static bool Overdue(Job job, DateOnly today)
        => job.DueDate is { } due && DateOnly.FromDateTime(due) < today && JobStatusDisplay.IsOpen(job.Status);

    /// <summary>The status a click on the main button leads to, and its verb.</summary>
    public static (JobStatus Status, string Verb) NextStep(JobStatus status) => status switch
    {
        JobStatus.Open => (JobStatus.InProcessing, "Anfangen"),
        JobStatus.InProcessing => (JobStatus.Done, "Erledigt"),
        _ => (JobStatus.Open, "Wieder öffnen"),
    };

    public static Scenes.Scene Picture(Job job)
        => Scenes.Scenes.Figure(job.Status == JobStatus.Done ? "haken" : "klammer");

    public static IReadOnlyList<FactView> Facts(Job job, DateOnly today)
    {
        var overdue = Overdue(job, today);
        return
        [
            new("Status", JobStatusDisplay.Name(job.Status)),
            new("Fällig", job.DueDate is not { } due ? "Ohne Frist" : JobBoardRules.Day(due), Urgent: overdue),
            new("Priorität", JobPriorityDisplay.Name(job.Priority)),
            new("Abgeschlossen", job.DoneAt is { } done ? MonthWords.Moment(done) : null),
            new("Sichtbar für", job.IsRestricted ? "Nur Zugeteilte, Ersteller und die Leitung" : null),
            new("Angelegt", MonthWords.Moment(job.CreatedAt)),
        ];
    }

    public static FileView Overview(Job job, string? description, DateOnly today)
        => new(Picture(job), $"Aufgabe, {job.CaseNumber}", ListWording.Summary(description) ?? "Noch nicht beschrieben.", Facts(job, today));

    /// <summary>What still has to happen; nothing for a finished task.</summary>
    /// <param name="agents">How many are assigned.</param>
    public static IReadOnlyList<UrgentView> Urgent(Job job, int agents, DateOnly today)
    {
        if (!JobStatusDisplay.IsOpen(job.Status))
        {
            return [];
        }
        var record = Address(job.Id);
        var lines = new List<UrgentView>();
        if (Overdue(job, today))
        {
            lines.Add(new("Die Frist ist abgelaufen", $"am {JobBoardRules.Day(job.DueDate!.Value)}", null, true));
        }
        if (agents == 0)
        {
            lines.Add(new("Niemand ist zugeteilt", "Agenten", $"{record}?tab={Agents}", false));
        }
        lines.Add(job.Status == JobStatus.Open
            ? new("Noch nicht angefangen", "Status", $"{record}?tab={Master}", false)
            : new("In Bearbeitung, noch nicht erledigt", "Status", $"{record}?tab={Master}", false));
        return lines;
    }

    /// <summary>The chapters behind the topics of the overview.</summary>
    public static IReadOnlyList<FileChapter> Chapters(Job job, IReadOnlyList<OrgAgent> agents, JobRecordData data,
        IReadOnlyList<SectionLink> links)
    {
        List<SectionLink> Way(string slug, int total, string word)
            => FileRecordEntries.Group(links, slug is Agents or Links ? Group : Course, (slug, total, word)).Where(l => l.Slug == slug).ToList();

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
            new("verlauf", "Verlauf", "Was ist zuletzt passiert?", course?.FirstOrDefault()?.Scene ?? Picture(job), course,
                "Noch nichts passiert.", links.Where(l => l.Slug == History).ToList()),
            new("agenten", "Agenten", "Wer kümmert sich?", Scenes.Scenes.Figure("gruppe"),
                OrgEntries.Agents(agents, FileRecordEntries.ChapterLimit), "Noch niemand zugeteilt.", Way(Agents, agents.Count, "Agenten")),
            new("inhalt", "Inhalt", "Worum dreht es sich?",
                related is { Count: > 0 } ? FileRecordEntries.Web(related, -1) : Scenes.Scenes.Figure("klammer"),
                related is null ? null : FileRecordEntries.Links(related, FileRecordEntries.ChapterLimit), "Noch keine Akte verknüpft.",
                Way(Links, related?.Count ?? 0, "Akten")),
            new("stand", "Stand", "Was genau ist zu tun?", Scenes.Scenes.Figure("schrift"), data.Timeline is null ? null : profile,
                string.Empty, links.Where(l => l.Slug == Master).ToList()),
        ];
    }

    /// <summary>The assigned accounts as entries of the shared kind.</summary>
    public static List<OrgAgent> Assigned(IEnumerable<JobAssignment> assignments)
        => assignments.Select(a => new OrgAgent(a.Id, a.AgentId, a.Agent?.Codename ?? "?", OrgEntries.RankName(a.Agent), false)).ToList();
}

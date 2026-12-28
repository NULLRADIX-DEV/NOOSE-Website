using System.Globalization;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Meetings;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Meetings;

/// <summary>What the viewer may do with a meeting; the services check every one of them again.</summary>
/// <param name="Write">Not one of those who only read.</param>
/// <param name="Agenda">Reads agenda and minutes, see <see cref="MeetingVisibility"/>.</param>
/// <param name="Plan">Writes the agenda and the meeting itself.</param>
/// <param name="Lead">Leadership: notes, minutes and attendance.</param>
public sealed record MeetingRights(bool Write, bool Agenda, bool Plan, bool Lead);

/// <summary>What the viewer does next with a meeting.</summary>
public enum MeetingStep
{
    None,
    SignOff,
    ComeBack,
    WriteAgenda,
    Join,
    CloseAttendance,
    WriteMinutes,
    ReadMinutes,
    PlanNext,
}

/// <summary>What the overview of a meeting has loaded beside it; null is still loading.</summary>
/// <param name="Minutes">The minutes as plain text; null without them or without the right.</param>
public sealed record MeetingRecordData(IReadOnlyList<TimelineEntry>? Timeline, IReadOnlyList<Tag> Tags, int Links, string? Minutes)
{
    public static MeetingRecordData Loading { get; } = new(null, [], 0, null);
}

/// <summary>Sections, overview and next step of a meeting.</summary>
public static class MeetingRecord
{
    public const string Agenda = "agenda";
    public const string Attendance = "anwesenheit";
    public const string Minutes = "protokoll";
    public const string Links = "verknuepfungen";
    public const string Comments = "kommentare";
    public const string Sources = "quellen";
    public const string History = OrgSections.Timeline;

    /// <summary>Asks for the overview while the meeting runs and opens its agenda by itself.</summary>
    public const string Overview = "ueberblick";

    private const string Group = "Besprechung";
    private const string Course = "Verlauf";

    /// <summary>The sections this viewer gets; agenda and minutes only with the right to read them.</summary>
    public static IReadOnlyList<SectionLink> Sections(string id, bool mayAgenda, bool running)
    {
        var record = MeetingRules.AddressOf(id);
        SectionLink Section(string slug, string name, string group, string question) => new(slug, name, group, question, $"{record}?tab={slug}");
        var links = new List<SectionLink>
        {
            new(OrgSections.List, "Alle Besprechungen", string.Empty, string.Empty, MeetingRules.Address),
            new(OrgSections.Overview, "Überblick", Group, "Worum geht es?", running && mayAgenda ? $"{record}?tab={Overview}" : record),
        };
        if (mayAgenda)
        {
            links.Add(Section(Agenda, running ? "Läuft gerade" : "Tagesordnung", Group, "Worüber wird gesprochen?"));
        }
        links.Add(Section(Attendance, "Anwesenheit", Group, "Wer ist da?"));
        if (mayAgenda)
        {
            links.Add(Section(Minutes, "Protokoll", Group, "Was wurde beschlossen?"));
        }
        links.Add(Section(Links, "Akten", Group, "Worum dreht es sich?"));
        links.Add(Section(Comments, "Notizen", Course, "Was sollten Kollegen wissen?"));
        links.Add(Section(Sources, "Quellen", Course, "Worauf stützt es sich?"));
        links.Add(Section(History, "Zeitstrahl", Course, "Was ist der Reihe nach passiert?"));
        return links;
    }

    /// <summary>The asked section; a running meeting opens on its agenda.</summary>
    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab, bool running)
    {
        var overview = links.First(l => l.Slug == OrgSections.Overview);
        if (string.IsNullOrEmpty(tab))
        {
            return running ? links.FirstOrDefault(l => l.Slug == Agenda) ?? overview : overview;
        }
        return links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List) ?? overview;
    }

    public static MeetingPhase Phase(Meeting meeting, DateTime nowUtc)
        => MeetingRules.Phase(meeting.Status, meeting.Start, meeting.End, meeting.AttendanceClosedAt is not null, nowUtc);

    /// <summary>The one thing to do next.</summary>
    /// <param name="own">The viewer's own line of the roster; null when not on it.</param>
    /// <param name="points">Number of agenda items.</param>
    public static MeetingStep NextStep(Meeting meeting, MeetingRights rights, MeetingAttendanceRow? own, int points, bool hasNext, DateTime nowUtc)
    {
        var phase = Phase(meeting, nowUtc);
        var minutes = !string.IsNullOrWhiteSpace(meeting.MinutesHtml);
        return phase switch
        {
            MeetingPhase.Soon or MeetingPhase.Running when rights.Agenda && points > 0 => MeetingStep.Join,
            MeetingPhase.Planned or MeetingPhase.Soon when rights.Write && own?.Origin == MeetingAbsenceOrigin.MeetingSignOff => MeetingStep.ComeBack,
            MeetingPhase.Planned or MeetingPhase.Soon or MeetingPhase.Running when rights.Plan && points == 0 => MeetingStep.WriteAgenda,
            MeetingPhase.Planned or MeetingPhase.Soon when MaySignOff(meeting, rights, own, nowUtc) => MeetingStep.SignOff,
            MeetingPhase.Unclosed when rights.Lead => MeetingStep.CloseAttendance,
            MeetingPhase.Held when rights.Lead && !minutes => MeetingStep.WriteMinutes,
            MeetingPhase.Held when rights.Plan && !hasNext => MeetingStep.PlanNext,
            MeetingPhase.Held when rights.Agenda && minutes => MeetingStep.ReadMinutes,
            _ => MeetingStep.None,
        };
    }

    /// <summary>Signing off is offered before the start only, and not to who is away anyway.</summary>
    public static bool MaySignOff(Meeting meeting, MeetingRights rights, MeetingAttendanceRow? own, DateTime nowUtc)
        => rights.Write && own is { Origin: not (MeetingAbsenceOrigin.MeetingSignOff or MeetingAbsenceOrigin.Absence) }
            && meeting.AttendanceClosedAt is null && nowUtc < meeting.Start;

    public static bool MayComeBack(Meeting meeting, MeetingRights rights, MeetingAttendanceRow? own, DateTime nowUtc)
        => rights.Write && own is { Origin: MeetingAbsenceOrigin.MeetingSignOff } && meeting.AttendanceClosedAt is null && nowUtc < meeting.Start;

    private static int Count(IReadOnlyList<MeetingAttendanceRow> rows, MeetingAttendanceStatus status) => rows.Count(r => r.Status == status);

    /// <summary>When, where and who, in one sentence.</summary>
    public static string Sentence(Meeting meeting, IReadOnlyList<MeetingAttendanceRow> rows, DateTime nowUtc)
    {
        var (start, now) = (MeetingTime.Local(meeting.Start), MeetingTime.Local(nowUtc));
        var place = WhenWords.At(meeting.Location) is { } at ? $" {at}" : string.Empty;
        var when = WhenWords.Start(start, false, now) + place;
        var there = Count(rows, MeetingAttendanceStatus.Present);
        var away = Count(rows, MeetingAttendanceStatus.SignedOff);
        var missing = Count(rows, MeetingAttendanceStatus.Missing);
        switch (Phase(meeting, nowUtc))
        {
            case MeetingPhase.Canceled:
                return $"Abgesagt. Geplant war {WhenWords.Lower(when)}.";
            case MeetingPhase.Postponed:
                return $"Verschoben. Geplant war {WhenWords.Lower(when)}.";
            case MeetingPhase.Running:
                return $"Läuft seit {WhenWords.Clock(start)}{place}, {There(there)}.";
            case MeetingPhase.Unclosed:
                return $"{when}. Die Anwesenheit ist noch offen.";
            case MeetingPhase.Held:
                return there == 0 && missing == 0 ? $"{when}."
                    : $"{when}, {(there == 1 ? "eine Person war" : $"{WhenWords.Number(there)} waren")} da{(missing switch
                    {
                        0 => string.Empty,
                        1 => ", eine fehlte",
                        _ => $", {WhenWords.Number(missing)} fehlten",
                    })}.";
            default:
                return $"{when}{(away switch { 0 => string.Empty, 1 => ", eine Person ist abgemeldet", _ => $", {WhenWords.Number(away)} sind abgemeldet" })}.";
        }
    }

    public static string There(int count) => count switch
    {
        0 => "noch niemand ist eingetragen",
        1 => "eine Person ist da",
        _ => $"{WhenWords.Number(count)} sind da",
    };

    /// <summary>The viewer's own state in words.</summary>
    public static string Own(MeetingAttendanceRow own, bool ahead) => own.Status switch
    {
        MeetingAttendanceStatus.Present => ahead ? "Anwesend" : "Warst da",
        MeetingAttendanceStatus.Missing => "Gefehlt",
        MeetingAttendanceStatus.SignedOff when own.To is { } until => $"Abgemeldet bis {until.ToString("dd.MM.", CultureInfo.InvariantCulture)}",
        MeetingAttendanceStatus.SignedOff => "Abgemeldet",
        _ => ahead ? "Wirst erwartet" : "Noch nicht eingetragen",
    };

    public static Scene Picture(Meeting meeting) => DutyScenes.Day(MeetingTime.Local(meeting.Start), true);

    public static Scene Table(IReadOnlyList<MeetingAttendanceRow> rows, int current = -1)
        => rows.Count == 0 ? Scenes.Scenes.Figure("gruppe") : DutyScenes.Table(rows.Select(r => r.Status).ToList(), current);

    /// <param name="items">The agenda; null where the viewer may not read it.</param>
    public static IReadOnlyList<FactView> Facts(Meeting meeting, MeetingAttendanceRow? own, IReadOnlyList<MeetingAgendaItem>? items, DateTime nowUtc)
    {
        var start = MeetingTime.Local(meeting.Start);
        DateTime? end = meeting.End is { } e ? MeetingTime.Local(e) : null;
        var open = items?.Count(i => !i.Done) ?? 0;
        var phase = Phase(meeting, nowUtc);
        return
        [
            new("Zeit", WhenWords.Span(start, end, false)),
            new("Du", own is null || phase is MeetingPhase.Canceled or MeetingPhase.Postponed ? null
                : Own(own, phase is MeetingPhase.Planned or MeetingPhase.Soon or MeetingPhase.Running)),
            new("Punkte", items is null ? null : items.Count == 0 ? "Noch keine" : open == 0 ? $"{items.Count}, alle erledigt" : $"{items.Count}, davon {open} offen"),
            new("Ort", meeting.Location),
            new("Status", MeetingStatusDisplay.Name(meeting.Status)),
            new("Datum", start.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)),
        ];
    }

    public static FileView View(Meeting meeting, IReadOnlyList<MeetingAttendanceRow> rows, MeetingAttendanceRow? own,
        IReadOnlyList<MeetingAgendaItem>? items, DateTime nowUtc)
        => new(Picture(meeting), $"Besprechung, {meeting.CaseNumber}", Sentence(meeting, rows, nowUtc), Facts(meeting, own, items, nowUtc));

    /// <summary>What still has to happen, for who may do it.</summary>
    public static IReadOnlyList<UrgentView> Urgent(Meeting meeting, MeetingRights rights, int points, DateTime nowUtc)
    {
        var record = MeetingRules.AddressOf(meeting.Id);
        var phase = Phase(meeting, nowUtc);
        var lines = new List<UrgentView>();
        if (rights.Lead && phase == MeetingPhase.Unclosed)
        {
            lines.Add(new("Die Anwesenheit ist noch offen", "Anwesenheit", $"{record}?tab={Attendance}", true));
        }
        if (rights.Lead && phase is MeetingPhase.Held or MeetingPhase.Unclosed && string.IsNullOrWhiteSpace(meeting.MinutesHtml))
        {
            lines.Add(new("Es gibt noch kein Protokoll", "Protokoll", $"{record}?tab={Minutes}", false));
        }
        if (rights.Plan && points == 0 && phase is MeetingPhase.Planned or MeetingPhase.Soon)
        {
            lines.Add(new("Die Tagesordnung ist noch leer", "Tagesordnung", $"{record}?tab={Agenda}", phase == MeetingPhase.Soon));
        }
        return lines;
    }

    /// <summary>The chapters behind the topics of the overview.</summary>
    public static IReadOnlyList<FileChapter> Chapters(Meeting meeting, IReadOnlyList<MeetingAttendanceRow> rows, IReadOnlyList<MeetingAgendaItem>? items,
        MeetingRecordData data, IReadOnlyList<SectionLink> links, DateTime nowUtc)
    {
        List<SectionLink> Way(string slug) => links.Where(l => l.Slug == slug).ToList();

        var course = data.Timeline is { } timeline ? RecordEntries.Recent(timeline) : null;
        var ahead = Phase(meeting, nowUtc) is MeetingPhase.Planned or MeetingPhase.Soon;
        var profile = new List<EntryView>();
        if (data.Minutes is { } minutes)
        {
            profile.Add(new("Protokoll", More: minutes, Scene: Scenes.Scenes.Figure("schrift")));
        }
        if (data.Tags.Count > 0)
        {
            profile.Add(FileRecordEntries.TagEntry(data.Tags));
        }
        var chapters = new List<FileChapter>
        {
            new("verlauf", "Verlauf", "Was ist zuletzt passiert?", course?.FirstOrDefault()?.Scene ?? Picture(meeting), course,
                "Noch nichts passiert.", Way(History)),
            new("anwesenheit", ahead ? "Wer kommt" : "Wer da ist", "Wer ist da?", Table(rows), People(rows, ahead),
                "Niemand steht auf der Liste.", Way(Attendance)),
        };
        if (items is not null)
        {
            chapters.Add(new("punkte", "Tagesordnung", "Worüber wird gesprochen?", Scenes.Scenes.Lines(Math.Max(items.Count, 4), -1, true),
                items.Select((item, i) => new EntryView(item.Title, $"Punkt {i + 1}", item.Done ? "Erledigt" : null,
                    Href: $"{MeetingRules.AddressOf(meeting.Id)}?tab={Agenda}&punkt={Uri.EscapeDataString(item.Id)}",
                    Scene: Scenes.Scenes.Lines(Math.Max(items.Count, 4), i, true))).ToList(),
                "Noch kein Punkt eingetragen.", Way(Agenda)));
        }
        chapters.Add(new("stand", "Stand", "Worum geht es genau?", Picture(meeting), data.Timeline is null ? null : profile, string.Empty,
            data.Links > 0 ? Way(Links) : []));
        return chapters;
    }

    // before the start whoever is away is the news, later whoever is there
    private static List<EntryView> People(IReadOnlyList<MeetingAttendanceRow> rows, bool ahead)
        => rows.Select((row, i) => (row, i))
            .OrderBy(x => x.row.Status == (ahead ? MeetingAttendanceStatus.SignedOff : MeetingAttendanceStatus.Present) ? 0
                : x.row.Status == MeetingAttendanceStatus.Missing ? 1 : 2)
            .Select(x => new EntryView(x.row.Codename, ahead && x.row.Status == MeetingAttendanceStatus.Open ? "Erwartet" : MeetingAttendanceStatusDisplay.Name(x.row.Status),
                x.row.Rank is { } rank ? RankDisplay.Name(rank) : null, Scene: Table(rows, x.i)) { Agents = [new(x.row.AgentId, x.row.Codename)] })
            .ToList();

    /// <summary>The rows of one state, by name.</summary>
    public static IReadOnlyList<MeetingAttendanceRow> Of(IReadOnlyList<MeetingAttendanceRow> rows, MeetingAttendanceStatus status)
        => rows.Where(r => r.Status == status).OrderBy(r => r.Codename, StringComparer.CurrentCulture).ToList();

    /// <summary>Why someone is away: its origin, the days and the reason as this viewer reads it.</summary>
    public static string? Why(MeetingAttendanceRow row, string? reason)
    {
        var origin = row.Origin switch
        {
            MeetingAbsenceOrigin.None => null,
            MeetingAbsenceOrigin.Absence when row is { From: { } from, To: { } to }
                => $"Abmeldung vom {from.ToString("dd.MM.", CultureInfo.InvariantCulture)} bis {to.ToString("dd.MM.", CultureInfo.InvariantCulture)}",
            _ => MeetingAbsenceOriginDisplay.Name(row.Origin),
        };
        return string.IsNullOrWhiteSpace(reason) ? origin : OverviewTopics.Sentences(origin, reason);
    }

    /// <summary>Two letters for the head of an agent.</summary>
    public static string Initials(string codename)
    {
        var word = codename.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "?";
        var letters = new StringInfo(word);
        return letters.SubstringByTextElements(0, Math.Min(2, letters.LengthInTextElements));
    }

    /// <summary>The first open item, else the first; null for an empty agenda.</summary>
    public static MeetingAgendaItem? Current(IReadOnlyList<MeetingAgendaItem> items, string? chosen)
        => items.FirstOrDefault(i => i.Id == chosen) ?? items.FirstOrDefault(i => !i.Done) ?? (items.Count > 0 ? items[0] : null);

    /// <summary>The item after this one that is still open, else simply the next one.</summary>
    public static MeetingAgendaItem? After(IReadOnlyList<MeetingAgendaItem> items, string id)
    {
        var at = items.ToList().FindIndex(i => i.Id == id);
        var later = items.Skip(at + 1).ToList();
        return later.FirstOrDefault(i => !i.Done) ?? later.FirstOrDefault();
    }

    /// <summary>A measure in one line: who, until when and how it stands.</summary>
    public static EntryView Measure(MeetingMeasureRow measure, DateTime today)
    {
        var late = !measure.Done && measure.DueAt is { } due && due.Date < today.Date;
        return new EntryView(measure.Title, measure.Status,
            string.Join(", ", new[]
            {
                MeetingMeasureKindDisplay.Name(measure.Kind), measure.ResponsibleCodename,
                measure is { Done: false, DueAt: { } until } ? $"bis {WhenWords.Short(until)}{(measure.HasTime ? $", {WhenWords.Clock(until)}" : null)}" : null,
            }.Where(p => !string.IsNullOrWhiteSpace(p))),
            Href: measure.Href, Urgent: late) { Agents = measure.Responsible };
    }
}

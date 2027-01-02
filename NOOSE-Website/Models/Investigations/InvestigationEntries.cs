using System.Globalization;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Investigations;

/// <summary>Entries of an investigation, built from the detail the viewer got and nothing else; plain text only.</summary>
public static class InvestigationEntries
{
    /// <summary>Plain field without references, cut without splitting a sign; null when empty.</summary>
    public static string? Text(string? value, int limit = RecordEntries.TextLimit)
    {
        var plain = MentionParser.Strip(value).Trim();
        if (plain.Length == 0)
        {
            return null;
        }
        return PageText.Cut(plain, limit);
    }

    public static string Day(DateTime utc) => Local(utc).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    /// <summary>Day with time; without a time only the date was entered.</summary>
    public static string Moment(DateTime utc)
    {
        var local = Local(utc);
        return local.ToString(local.TimeOfDay == TimeSpan.Zero ? "dd.MM.yyyy" : "dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
    }

    private static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    /// <summary>Who may see a limited entry; null for one everyone with the tab sees.</summary>
    public static string? LimitNote(InvestigationDetail detail, string itemId)
    {
        if (!detail.RestrictedIds.Contains(itemId))
        {
            return null;
        }
        return detail.Restrictions.TryGetValue(itemId, out var targets) && targets.Count > 0
            ? "Nur sichtbar für: " + string.Join(", ", targets.Select(t => t.Label))
            : "Nur für ausgewählte Beteiligte sichtbar";
    }

    public static string Designation(InvestigationChargeView charge)
    {
        var name = string.Join(" ", new[] { charge.Paragraph, charge.LawBook }.Where(x => !string.IsNullOrWhiteSpace(x)));
        return name.Length == 0 ? "Tatvorwurf" : name;
    }

    public static List<EntryView> Charges(InvestigationDetail detail)
        => detail.Charges.Select((c, i) =>
        {
            var title = Designation(c);
            var check = InvestigationDisplay.Name(c.Check);
            return new EntryView(title, check, Text(c.Description),
                Href: InvestigationSections.Address(detail.Id, InvestigationTabs.Charges, c.Id),
                Scene: Scenes.Scenes.Paper("Tatvorwurf", title, check, Text(c.Description), i % 2 == 1, null));
        }).ToList();

    /// <summary>The person file behind a name; never for partners, only where the viewer may open it.</summary>
    public static string? PersonHref(InvestigationPersonView person, bool partner)
        => !partner && person.PersonId is { } id && person.PersonCaseNumber is not null ? $"/personen/{id}" : null;

    /// <summary>The web of the listed people, the chosen one lit.</summary>
    public static Scene PeopleWeb(IReadOnlyList<InvestigationPersonView> people, bool partner, int current)
        => RecordEntries.Web(people.Select(p => (p.Name, PersonHref(p, partner))).ToList(), current);

    public static List<EntryView> People(InvestigationDetail detail, bool partner)
        => detail.People.Select((p, i) => new EntryView(p.Name, InvestigationDisplay.Name(p.Status),
                string.Join(", ", new[] { p.Role, p.Phone }.Where(x => !string.IsNullOrWhiteSpace(x))), Text(p.Note),
                InvestigationSections.Address(detail.Id, InvestigationTabs.People, p.Id),
                Scene: PeopleWeb(detail.People, partner, i)))
            .ToList();

    /// <summary>The listed people under their role, suspects first; the numbers are their places in the file.</summary>
    public static IReadOnlyList<(string Role, IReadOnlyList<int> Places)> PeopleByRole(IReadOnlyList<InvestigationPersonView> people)
        => people.Select((p, i) => (Role: string.IsNullOrWhiteSpace(p.Role) ? NoRole : p.Role.Trim(), Place: i))
            .GroupBy(x => x.Role, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => RoleOrder(g.Key))
            .Select(g => (RoleHeading(g.Key, g.Count()), (IReadOnlyList<int>)g.Select(x => x.Place).ToList()))
            .ToList();

    private const string NoRole = "Ohne Rolle";

    private static int RoleOrder(string role)
    {
        var at = Array.FindIndex(CasePersonRoles.Suggestions, s => s.Equals(role, StringComparison.OrdinalIgnoreCase));
        return at >= 0 ? at : role == NoRole ? int.MaxValue : CasePersonRoles.Suggestions.Length;
    }

    private static string RoleHeading(string role, int count) => count < 2 ? role : role.ToLowerInvariant() switch
    {
        "beschuldigter" => "Beschuldigte",
        "tatverdächtiger" => "Tatverdächtige",
        "zeuge" => "Zeugen",
        "geschädigter" => "Geschädigte",
        "informant" => "Informanten",
        "kontaktperson" => "Kontaktpersonen",
        "sachverständiger" => "Sachverständige",
        _ => role,
    };

    /// <summary>Number, owner, officer and moment of one piece.</summary>
    public static string EvidenceLine(InvestigationEvidenceView e)
        => string.Join(", ", new[]
        {
            $"Nr. {e.Number}",
            string.IsNullOrWhiteSpace(e.Owner) ? null : $"Besitzer {e.Owner}",
            string.IsNullOrWhiteSpace(e.Officer) ? null : $"gesichert von {e.Officer}",
            e.SecuredAt is { } at ? KnownTime.Text(at, e.HasTime) : null,
        }.Where(x => x is not null));

    public static List<EntryView> Evidence(InvestigationDetail detail)
        => detail.Evidence.Select((e, i) => new EntryView(e.Name, InvestigationDisplay.Name(e.Status), EvidenceLine(e), Text(e.Description),
                InvestigationSections.Address(detail.Id, InvestigationTabs.Evidence, e.Id),
                Scene: ThingScenes.All(Things(detail), i)))
            .ToList();

    /// <summary>The pieces of evidence as things for the stage.</summary>
    public static IReadOnlyList<SceneThing> Things(InvestigationDetail detail)
        => detail.Evidence.Select(e => new SceneThing(e.Name)).ToList();

    public static List<EntryView> Interrogations(InvestigationDetail detail)
        => detail.Interrogations.Select((v, i) =>
        {
            var when = v.HeldAt is { } at ? KnownTime.Text(at, KnownTime.Of(at, v.HasTime)) : null;
            var sub = string.Join(", ", new[]
            {
                v.Role,
                v.Usable ? null : "nicht verwertbar",
                v.Entries.Count switch { 0 => null, 1 => "1 Frage", var n => $"{n} Fragen" },
            }.Where(x => !string.IsNullOrWhiteSpace(x)));
            return new EntryView(v.Name, when, sub, Text(v.Summary),
                InvestigationSections.Address(detail.Id, InvestigationTabs.Interrogations, v.Id),
                Scene: Scenes.Scenes.Paper("Vernehmung", v.Name, when, Text(v.Summary), i % 2 == 1, null));
        }).ToList();

    /// <summary>Open with a due day before today.</summary>
    public static bool Overdue(InvestigationTaskView task, DateTime nowUtc)
        => !task.Done && task.DueAt is { } due && Local(due).Date < Local(nowUtc).Date;

    public static EntryView TaskEntry(InvestigationDetail detail, InvestigationTaskView task, int index, DateTime nowUtc)
    {
        var state = task.Done
            ? task.DoneAt is { } done ? $"erledigt {Day(done)}" : "erledigt"
            : task.DueAt is { } due ? $"fällig {Day(due)}" : "offen";
        var who = task.AssigneeName is { } name ? $"Zuständig: {name}" : "Niemand zugewiesen";
        var (title, more) = NoteText.Plain(task.Text);
        return new EntryView(title.Length == 0 ? "Aufgabe" : title, state, who, Text(more),
            Href: InvestigationSections.Address(detail.Id, InvestigationTabs.Tasks, task.Id),
            Urgent: Overdue(task, nowUtc), Scene: Scenes.Scenes.Lines(detail.Tasks.Count, index)) { Agents = NamedAgent.Of(task.AssigneeId, task.AssigneeName) };
    }

    public static List<EntryView> Tasks(InvestigationDetail detail, DateTime nowUtc)
        => detail.Tasks.Select((t, i) => TaskEntry(detail, t, i, nowUtc)).ToList();

    public static List<EntryView> Notes(InvestigationDetail detail)
        => detail.Notes.Select(n => new EntryView(n.AuthorName ?? "Notiz", Moment(n.CreatedAt), More: Text(n.Text),
                Href: InvestigationSections.Address(detail.Id, InvestigationTabs.Notes, n.Id),
                Scene: Scenes.Scenes.Figure("schrift")) { Agents = NamedAgent.Of(n.AuthorId, n.AuthorName) })
            .ToList();

    public static string RoleName(InvestigationParticipantView p) => p.IsUnit ? "Einheit" : InvestigationDisplay.Name(p.Role);

    /// <summary>What a participant row grants, tab by tab, in words.</summary>
    public static string Rights(InvestigationParticipantView p)
    {
        InvestigationAccessLevel Level(string slug)
            => p.Overrides.TryGetValue(slug, out var set) ? set : p.Defaults.GetValueOrDefault(slug);

        var parts = new List<string>();
        foreach (var (level, word) in new[]
        {
            (InvestigationAccessLevel.Edit, "Bearbeitet"), (InvestigationAccessLevel.Read, "Liest"),
            (InvestigationAccessLevel.None, "Kein Zugriff"),
        })
        {
            var tabs = InvestigationTabs.All.Where(t => Level(t.Slug) == level).Select(t => t.Label).ToList();
            if (tabs.Count > 0)
            {
                parts.Add($"{word}: {(tabs.Count == InvestigationTabs.All.Count ? "alles" : string.Join(", ", tabs))}.");
            }
        }
        var own = InvestigationTabs.All.Where(t => p.Overrides.ContainsKey(t.Slug)).Select(t => t.Label).ToList();
        if (own.Count > 0)
        {
            parts.Add($"Eigene Einstellung: {string.Join(", ", own)}.");
        }
        return string.Join(" ", parts);
    }

    public static List<EntryView> Participants(InvestigationDetail detail)
        => detail.Participants.Select(p => new EntryView(p.Label, RoleName(p), p.Detail, Rights(p),
                InvestigationSections.Address(detail.Id, InvestigationTabs.Participants),
                Scene: Scenes.Scenes.Figure("gruppe")))
            .ToList();
}

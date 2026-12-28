using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Records;

namespace NOOSE_Website.Models.Informants;

/// <summary>Filter of the informant list; null means every status.</summary>
public sealed record InformantFilter(InformantStatus? Status = null);

/// <summary>Rows, overview and sections of informants. Everything is built from what the service returned: a person the
/// viewer may not see has no name, number or face in it.</summary>
public static class InformantRules
{
    public const string ListAddress = "/informanten";

    public const string Meetings = "treffen";
    public const string Profile = "profil";

    private const string Group = "Quelle";

    public static IReadOnlyList<FilterPreset<InformantFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        new("aktiv", "Aktiv", new(InformantStatus.Active)),
        new("inaktiv", "Inaktiv", new(InformantStatus.Inactive)),
        new("verbrannt", "Verbrannt", new(InformantStatus.Burned)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
        [new("name", "Nach Name"), new("stufe", "Nach Zuverlässigkeit"), new("az", "Nach Aktenzeichen")];

    public static string Address(string id) => $"{ListAddress}/{Uri.EscapeDataString(id)}";

    public static bool Matches(InformantDisplay row, InformantFilter filter, string? search)
        => (filter.Status is null || row.Status == filter.Status)
            && (string.IsNullOrWhiteSpace(search)
                || new[] { row.Name, row.CaseNumber, row.FactionName, row.HandlerName, row.PersonCaseNumber }
                    .Any(v => v?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true));

    public static IReadOnlyList<InformantDisplay> Ordered(IEnumerable<InformantDisplay> rows, string order)
        => (order switch
        {
            "stufe" => rows.OrderBy(r => r.Reliability).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase),
            "az" => rows.OrderBy(r => r.CaseNumber, StringComparer.Ordinal),
            _ => rows.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase),
        }).ToList();

    public static LevelView Grade(InformantReliability grade)
        => new(InformantEnumDisplay.Reliability(grade), 5 - (int)grade, 5);

    /// <summary>The face of a source: only the look of a linked person the viewer may see, else a mask.</summary>
    public static Scenes.Scene Picture(InformantDisplay row, PersonLook? look)
        => row.PersonId is not null && look is { Drawable: true } ? Scenes.Scenes.Portrait(look) : Scenes.Scenes.Figure("maske");

    public static RowView View(InformantDisplay row, PersonLook? look, string? description)
    {
        var preview = new PreviewView(description, null,
        [
            ("Führung", row.HandlerName ?? string.Empty),
            ("Fraktion", row.FactionName ?? string.Empty),
            ("Akte", row.PersonCaseNumber ?? string.Empty),
        ]) { Agents = NamedAgent.Of(row.HandlerId, row.HandlerName) };
        return new RowView(row.Id, Address(row.Id), row.Name, row.CaseNumber,
            row.FactionName ?? (row.HandlerName is { } handler ? $"geführt von {handler}" : string.Empty), Grade(row.Reliability),
            InformantEnumDisplay.Status(row.Status), row.Status == InformantStatus.Burned, null, Picture(row, look), preview)
        {
            Short = description ?? row.CaseNumber,
        };
    }

    public static IReadOnlyList<SectionLink> Sections(string id)
    {
        var record = Address(id);
        return
        [
            new(OrgSections.List, "Alle Informanten", string.Empty, string.Empty, ListAddress),
            new(OrgSections.Overview, "Überblick", Group, "Wer ist die Quelle?", record),
            new(Meetings, "Treffen", Group, "Was wurde besprochen?", $"{record}?tab={Meetings}"),
            new(Profile, "Stammdaten", Group, "Was wissen wir über die Quelle?", $"{record}?tab={Profile}"),
        ];
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List)
            ?? links.First(l => l.Slug == OrgSections.Overview);

    public static FileView Overview(InformantDisplay row, PersonLook? look, string? description)
        => new(Picture(row, look), $"V-Person, {row.CaseNumber}", ListWording.Summary(description) ?? "Noch nichts über die Quelle notiert.",
        [
            new("Status", InformantEnumDisplay.Status(row.Status), Urgent: row.Status == InformantStatus.Burned),
            new("Zuverlässigkeit", InformantEnumDisplay.Reliability(row.Reliability), Level: Grade(row.Reliability)),
            FactView.Agent("Führung", row.HandlerId, row.HandlerName, "niemand"),
        ]);

    public static IReadOnlyList<UrgentView> Urgent(InformantDisplay row)
        => row.Status == InformantStatus.Burned
            ? [new("Die Quelle ist verbrannt", "Nicht mehr einsetzen.", null, true)]
            : [];

    /// <param name="contents">The meeting texts as this viewer reads them, in the order of the meetings.</param>
    public static List<EntryView> MeetingEntries(IReadOnlyList<InformantMeetingDisplay> meetings, IReadOnlyList<string?> contents,
        int take = int.MaxValue)
    {
        var shown = meetings.Take(take).ToList();
        var dates = shown.Select(m => RecordEntries.Moment(m.MeetingDate, m.HasTime)).ToList();
        return shown.Select((m, i) => new EntryView(string.IsNullOrWhiteSpace(m.Location) ? "Treffen" : m.Location, dates[i],
                i < contents.Count ? contents[i] : null,
                string.IsNullOrWhiteSpace(m.AuthorName) ? null : $"erfasst von {m.AuthorName}",
                Scene: RecordEntries.Path(dates, i)) { Agents = NamedAgent.Of(m.AuthorId, m.AuthorName) })
            .ToList();
    }

    /// <summary>The chapters of the overview, ordered by use.</summary>
    /// <param name="notes">The notes as this viewer reads them.</param>
    public static IReadOnlyList<FileChapter> Chapters(InformantDisplay row, PersonLook? look, string? description, string? notes,
        IReadOnlyList<EntryView>? meetings, IReadOnlyList<SectionLink> links)
    {
        List<SectionLink> Only(string slug) => links.Where(l => l.Slug == slug).ToList();

        var contact = new List<EntryView>();
        if (!string.IsNullOrWhiteSpace(row.ContactInfo))
        {
            contact.Add(new("Kontakt", More: row.ContactInfo, Scene: Scenes.Scenes.Figure("telefon")));
        }
        contact.Add(new("Führung", More: row.HandlerName ?? "niemand", Scene: Scenes.Scenes.Figure("maske")) { Agents = NamedAgent.Of(row.HandlerId, row.HandlerName) });

        var ties = new List<EntryView>();
        if (row.PersonId is { } person)
        {
            ties.Add(new("Personenakte", row.PersonCaseNumber, row.PersonName, Href: $"/personen/{person}",
                Scene: Picture(row, look)));
        }
        if (row.FactionId is { } faction)
        {
            ties.Add(new("Fraktion", More: row.FactionName, Href: $"/fraktionen/{faction}", Scene: Scenes.Scenes.Group(null)));
        }

        var profile = new List<EntryView>();
        if (description is not null)
        {
            profile.Add(new("Beschreibung", More: description, Scene: Scenes.Scenes.Figure("schrift")));
        }
        if (notes is not null)
        {
            profile.Add(new("Notizen", More: notes, Scene: Scenes.Scenes.Figure("stift")));
        }

        return
        [
            new("verlauf", "Treffen", "Was kam zuletzt?", meetings?.FirstOrDefault()?.Scene ?? Scenes.Scenes.Figure("umschlag"), meetings,
                "Noch kein Treffen erfasst.", Only(Meetings)),
            new("kontakt", "Kontakt", "Wie erreichen wir die Quelle?", Scenes.Scenes.Figure("telefon"), contact, "Kein Kontakt notiert.", []),
            new("akten", "Akten", "Wen kennt die Akte?", Picture(row, look), ties, "Nichts verknüpft.", []),
            new("profil", "Profil", "Wer ist die Quelle?", Scenes.Scenes.Figure("schrift"), profile, "Noch nichts beschrieben.",
                Only(Profile)),
        ];
    }
}

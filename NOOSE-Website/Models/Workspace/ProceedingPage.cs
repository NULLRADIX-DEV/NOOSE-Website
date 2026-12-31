using NOOSE_Website.Data.Entities.Administration;
using NOOSE_Website.Models.Administration;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Models.Workspace;

/// <summary>One disciplinary proceeding as its page tells it.</summary>
public static class ProceedingPage
{
    public const string Overview = "verfahren";
    public const string Sources = "quellen";
    public const string Notes = "kommentare";
    public const string Reminders = "wiedervorlagen";
    public const string History = "historie";
    public const string List = "liste";

    /// <summary>The parts of the page; the accused reads the outcome and nothing else.</summary>
    public static IReadOnlyList<SectionLink> Sections(DisciplinaryProceeding row, bool own)
    {
        var address = DisciplinaryService.Href(row.Id);
        var first = new SectionLink(Overview, "Überblick", "Verfahren", string.Empty, address);
        if (own)
        {
            return [first];
        }
        var closed = DisciplinaryRules.IsClosed(row.Status);
        return
        [
            first,
            new(Sources, "Quellen", "Verfahren", "Was belegt den Vorwurf?", $"{address}?tab={Sources}"),
            new(Notes, "Ermittlungsnotizen", "Verfahren", "Was ist aufgefallen?", $"{address}?tab={Notes}"),
            new(Reminders, "Reminder", "Verfahren", "Woran willst du erinnert werden?", $"{address}?tab={Reminders}"),
            new(History, "Zeitstrahl", "Verfahren", "Was ist bisher passiert?", $"{address}?tab={History}"),
            new(List, closed ? "Abgeschlossene Verfahren" : "Laufende Verfahren", "Administration", string.Empty,
                AdministrationSections.Route(closed ? "verfuegungen" : "ermittlungsverfahren")),
        ];
    }

    public static string Sentence(DisciplinaryProceeding row, bool own) => row.Status switch
    {
        DisciplinaryStatus.Decided => own ? "Gegen dich wurde eine Disziplinarverfügung erlassen." : "Endete mit einer Disziplinarverfügung.",
        DisciplinaryStatus.Discontinued => own ? "Das Verfahren gegen dich wurde eingestellt." : "Das Verfahren wurde eingestellt.",
        DisciplinaryStatus.Suspended => row.ProvisionallySuspended ? "Ruht gerade. Der Agent ist vorläufig suspendiert." : "Ruht gerade.",
        _ => row.ProvisionallySuspended ? "Läuft noch. Der Agent ist vorläufig suspendiert." : "Läuft noch.",
    };

    public static IReadOnlyList<CourseStep> Course(DisciplinaryProceeding row)
    {
        var closed = DisciplinaryRules.IsClosed(row.Status);
        return
        [
            new("Eingeleitet", WorkspaceRows.Day(row.OpenedAt), CourseState.Done),
            new(row.Simplified ? "Vereinfachte Anhörung" : "Ermittlung", closed ? null : row.Status == DisciplinaryStatus.Suspended ? "ausgesetzt" : "läuft", closed ? CourseState.Done : CourseState.Now),
            new(row.Status == DisciplinaryStatus.Discontinued ? "Eingestellt" : "Verfügung", row.ClosedAt is { } at ? WorkspaceRows.Day(at) : null, closed ? CourseState.Done : CourseState.Ahead),
        ];
    }

    public static IReadOnlyList<FactView> Facts(DisciplinaryView view) =>
    [
        new("Dienstgrad", view.CurrentRank is { } rank ? RankDisplay.Name(rank) : null),
        new("Maßnahme", view.Row.Measure is { } measure ? AdministrationDisplay.Name(measure) : null),
        new("Entschieden von", view.Row.ClosedAt is null ? null : view.Row.DecidedByName),
    ];

    /// <summary>The texts by name; the grounds are kept from the accused, the notice belongs to a decision.</summary>
    /// <param name="Html">Written in the editor; the notice is plain text.</param>
    public static IReadOnlyList<(string Name, string Text, bool Html)> Texts(DisciplinaryProceeding row, bool own)
        => new (string Name, string? Text, bool Html)[]
            {
                ("Anlass", own ? null : row.Grounds, true),
                ("Sachverhalt", row.Facts, true),
                ("Begründung", row.Reasoning, true),
                ("Belehrung", row.Status == DisciplinaryStatus.Decided ? row.RightsNotice : null, false),
            }
            .Where(t => !string.IsNullOrWhiteSpace(t.Text)).Select(t => (t.Name, t.Text!, t.Html)).ToList();
}

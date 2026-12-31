using NOOSE_Website.Data.Entities.Administration;
using NOOSE_Website.Models.Administration;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Models.Workspace;

/// <summary>One parliamentary inquiry as its page tells it, to the house and to parliament.</summary>
public static class InquiryPage
{
    public const string Overview = "anfrage";
    public const string Notes = "kommentare";
    public const string Reminders = "wiedervorlagen";
    public const string List = "liste";

    public static IReadOnlyList<SectionLink> Sections(string id, bool partner)
    {
        var address = partner ? ParliamentService.PartnerHref(id) : ParliamentService.InternalHref(id);
        var first = new SectionLink(Overview, "Überblick", "Anfrage", string.Empty, address);
        var all = new SectionLink(List, "Alle Anfragen", "Parlament", string.Empty, partner ? "/parlament" : AdministrationSections.Route("parlament"));
        return partner ? [first, all] :
        [
            first,
            new(Notes, "Interne Notizen", "Anfrage", "Was sollen die anderen wissen?", $"{address}?tab={Notes}"),
            new(Reminders, "Reminder", "Anfrage", "Woran willst du erinnert werden?", $"{address}?tab={Reminders}"),
            all,
        ];
    }

    public static bool Overdue(ParliamentaryInquiry row, DateTime nowUtc) => WorkspaceRows.Running(row.Status) && row.DueAt < nowUtc;

    public static string Sentence(ParliamentaryInquiry row, bool partner, DateTime nowUtc)
    {
        if (row.Status == ParliamentaryInquiryStatus.Answered)
        {
            return partner ? "Die Antwort ist da." : "Ist beantwortet.";
        }
        if (row.Status == ParliamentaryInquiryStatus.Withdrawn)
        {
            return "Wurde ohne Antwort zurückgezogen.";
        }
        var days = (MonthWords.Local(row.DueAt).Date - MonthWords.Local(nowUtc).Date).Days;
        var time = Overdue(row, nowUtc) ? days == 0 ? "Die Frist ist heute abgelaufen." : $"Die Frist ist seit {Days(-days)} überschritten."
            : days switch { 0 => "Die Frist endet heute.", 1 => "Die Frist endet morgen.", _ => $"Bis zur Frist bleiben {NumberWords.Of(days)} Tage." };
        return !partner ? time : row.Status == ParliamentaryInquiryStatus.InProgress ? $"Das FIB arbeitet an der Antwort. {time}" : $"Ihre Anfrage ist eingegangen. {time}";
    }

    private static string Days(int days) => days == 1 ? "einem Tag" : $"{NumberWords.Of(days)} Tagen";

    public static IReadOnlyList<CourseStep> Course(ParliamentaryInquiry row) => row.Status switch
    {
        ParliamentaryInquiryStatus.Withdrawn =>
            [Received(row), new("Zurückgezogen", null, CourseState.Done)],
        ParliamentaryInquiryStatus.Answered =>
            [Received(row), new("In Bearbeitung", null, CourseState.Done), new("Beantwortet", row.AnsweredAt is { } at ? WorkspaceRows.Day(at) : null, CourseState.Done)],
        ParliamentaryInquiryStatus.InProgress =>
            [Received(row), new("In Bearbeitung", null, CourseState.Now), new("Beantwortet", null, CourseState.Ahead)],
        _ => [Received(row) with { State = CourseState.Now }, new("In Bearbeitung", null, CourseState.Ahead), new("Beantwortet", null, CourseState.Ahead)],
    };

    private static CourseStep Received(ParliamentaryInquiry row) => new("Eingegangen", WorkspaceRows.Day(row.ReceivedAt), CourseState.Done);

    public static IReadOnlyList<FactView> Facts(ParliamentView view, bool partner, DateTime nowUtc) =>
    [
        new("Frist", WorkspaceRows.Day(view.Row.DueAt), Urgent: Overdue(view.Row, nowUtc)),
        new(view.Row.FromParliament ? "Gestellt von" : "Erfasst von", view.Row.SubmitterName),
        partner ? new("Bearbeitet von", null) : FactView.Agent("Bearbeitet von", view.Row.AssignedToId, view.AssignedToName, "niemand"),
    ];
}

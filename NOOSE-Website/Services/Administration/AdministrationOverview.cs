using NOOSE_Website.Models.Administration;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Services.Administration;

/// <summary>One workspace start card: a section's open and urgent items.</summary>
/// <param name="Slug">Section the card links to.</param>
/// <param name="Open">Items still waiting on the Administration.</param>
/// <param name="Urgent">Items among them that are overdue or otherwise pressing.</param>
/// <param name="Note">Short line under the number; null when nothing is open.</param>
public sealed record AdministrationOverviewCard(string Slug, string Title, int Open, int Urgent, string? Note);

/// <summary>Counts the workspace start shows; the lists come from the section services.</summary>
public static class AdministrationOverview
{
    public static AdministrationOverviewCard Chat(AdministrationChatState state)
        => Card(AdministrationChatRules.Slug, state.Unread, 0,
            state.Unread == 0 ? null : state.Unread == 1 ? "ungelesene Nachricht" : "ungelesene Nachrichten");

    public static AdministrationOverviewCard SecurityChecks(IEnumerable<SecurityCheckRow> rows)
    {
        var running = rows.Count(r => r.Passed is null && r.DecidedAt is null);
        return Card("sicherheitspruefungen", running, 0, running == 0 ? null : "laufen gerade");
    }

    public static AdministrationOverviewCard Evaluations(IEnumerable<EvaluationOverviewRow> rows)
    {
        var list = rows.ToList();
        var stale = list.Count(r => r.Stale);
        var negative = list.Count(r => r.Negative);
        var open = list.Count(r => r.Stale || r.Negative);
        return Card("beurteilungen", open, negative,
            open == 0 ? null : Join(Part(stale, "überfällig"), Part(negative, "negativ")));
    }

    public static AdministrationOverviewCard Promotions(IEnumerable<PromotionOverviewRow> rows)
    {
        var list = rows.ToList();
        var blocked = list.Count(r => r.BlockedByProceeding);
        return Card("befoerderungen", list.Count, blocked,
            list.Count == 0 ? null : blocked == 0 ? "Anträge offen" : $"{blocked} durch ein Verfahren gesperrt");
    }

    public static AdministrationOverviewCard Transfers(IEnumerable<TransferRow> rows)
    {
        var open = rows.Where(r => r.Status is TransferRequestStatus.Open or TransferRequestStatus.Heard).ToList();
        var unheard = open.Count(r => r.Status == TransferRequestStatus.Open);
        return Card("versetzungen", open.Count, unheard,
            open.Count == 0 ? null : unheard == 0 ? "angehört, Entscheidung offen" : $"{unheard} ohne Anhörung");
    }

    public static AdministrationOverviewCard Decorations(IEnumerable<DecorationProposalRow> rows)
    {
        var open = rows.Count(r => r.Status == DecorationProposalStatus.Open);
        return Card("auszeichnungen", open, 0, open == 0 ? null : open == 1 ? "Vorschlag offen" : "Vorschläge offen");
    }

    public static AdministrationOverviewCard Proceedings(IEnumerable<DisciplinaryRow> rows)
    {
        var open = rows.Where(r => r.Status is DisciplinaryStatus.Open or DisciplinaryStatus.Suspended).ToList();
        var suspended = open.Count(r => r.ProvisionallySuspended);
        return Card("ermittlungsverfahren", open.Count, suspended,
            open.Count == 0 ? null : suspended == 0 ? "laufen" : $"{suspended} vorläufig suspendiert");
    }

    public static AdministrationOverviewCard Parliament(IEnumerable<ParliamentRow> rows)
    {
        var open = rows.Where(r => r.Status is ParliamentaryInquiryStatus.Received or ParliamentaryInquiryStatus.InProgress).ToList();
        var overdue = open.Count(r => r.Overdue);
        return Card("parlament", open.Count, overdue,
            open.Count == 0 ? null : overdue == 0 ? "Anfragen in Frist" : $"{overdue} über der Frist");
    }

    public static AdministrationOverviewCard DepartmentPending(IEnumerable<DepartmentPendingRow> rows)
    {
        var count = rows.Count();
        return new("agents", "Department-Zuordnung", count, 0, count == 0 ? null : "Agents ohne Department");
    }

    private static AdministrationOverviewCard Card(string slug, int open, int urgent, string? note)
        => new(slug, AdministrationSections.BySlug(slug)!.Label, open, urgent, note);

    private static string? Part(int count, string label) => count == 0 ? null : $"{count} {label}";

    private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => p is not null));
}

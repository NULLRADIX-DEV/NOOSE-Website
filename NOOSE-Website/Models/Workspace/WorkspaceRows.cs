using System.Globalization;
using NOOSE_Website.Models.Administration;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Models.Workspace;

/// <summary>Filter of a workspace list: the key of the chosen view.</summary>
public sealed record WorkspaceFilter(string View);

/// <summary>One entry under "Zeigen" of a workspace list.</summary>
/// <param name="Holds">Which rows it shows; null shows all.</param>
public sealed record WorkspaceView<TRow>(string Key, string Label, Func<TRow, bool>? Holds = null);

/// <summary>A member, or an agent whose department is still open.</summary>
public sealed record MemberLine(string Id, string Codename, Rank? Rank, Division? Division, MemberKind Kind);

/// <summary>Why an agent stands in the list of members.</summary>
public enum MemberKind
{
    Division,
    Board,
    DepartmentOpen,
}

/// <summary>A transfer request or a change that already happened.</summary>
public sealed record TransferLine(TransferRow? Request, TransferHistoryRow? Move)
{
    public string Id => Request?.Id ?? $"wechsel-{Move!.AgentId}-{Move.At.Ticks}";

    public string AgentName => Request?.AgentName ?? Move!.AgentName;
}

/// <summary>Rows of the workspace lists; only what the services returned to this viewer.</summary>
public static class WorkspaceRows
{
    public const string Everything = "alle";

    private const int PlaceLimit = 90;
    private const int PreviewLimit = 280;

    public static string Day(DateTime utc) => StaffRows.Date(MonthWords.Local(utc));

    private static string File(string agentId, string? tab = null)
        => tab is null ? StaffPages.File(agentId) : $"{StaffPages.File(agentId)}?tab={tab}";

    private static Scene Head(string agentId) => Scenes.Scenes.Portrait(StaffWords.Look(agentId));

    private static string? Cut(string? text, int limit) => RecordEntries.Plain(text, limit);

    // ---------- members ----------

    public static IReadOnlyList<WorkspaceView<MemberLine>> MemberViews { get; } =
    [
        new(Everything, "Alle"),
        new("division", "Administration", m => m.Kind == MemberKind.Division),
        new("board", "Board", m => m.Kind == MemberKind.Board),
        new("offen", DepartmentRules.PendingLabel, m => m.Kind == MemberKind.DepartmentOpen),
    ];

    /// <summary>Division, Board, then those without a department.</summary>
    public static IReadOnlyList<MemberLine> Members(IReadOnlyList<AdministrationMemberRow> members, IReadOnlyList<DepartmentPendingRow> pending)
        => members.Where(m => m.IsHrb).Select(m => new MemberLine(m.Id, m.Codename, m.Rank, m.Division, MemberKind.Division))
            .Concat(members.Where(m => !m.IsHrb).Select(m => new MemberLine(m.Id, m.Codename, m.Rank, m.Division, MemberKind.Board)))
            .Concat(pending.Select(p => new MemberLine(p.Id, p.Codename, p.Rank, p.Division, MemberKind.DepartmentOpen)))
            .ToList();

    public static RowView Member(MemberLine row)
    {
        var place = Words(RankDisplay.Name(row.Rank, row.Division), row.Kind == MemberKind.Board ? null : row.Division is { } d ? DivisionDisplay.Name(d) : null);
        return new RowView($"{row.Kind}-{row.Id}", File(row.Id), row.Codename, null, place, null,
            row.Kind == MemberKind.DepartmentOpen ? "Ohne Department" : null, false, row.Kind switch
            {
                MemberKind.Division => "Administration Division",
                MemberKind.Board => "Board",
                _ => "Department steht noch aus",
            }, Head(row.Id), new PreviewView(place, row.Kind == MemberKind.DepartmentOpen
                ? "Ab Special Agent gehört jeder Agent unterhalb des Boards zu einem Department." : null, []));
    }

    public static string MemberSentence(IReadOnlyList<MemberLine> rows)
    {
        var (own, board, open) = (rows.Count(r => r.Kind == MemberKind.Division), rows.Count(r => r.Kind == MemberKind.Board), rows.Count(r => r.Kind == MemberKind.DepartmentOpen));
        var lead = board switch { 0 => "niemand sonst", 1 => "einer", _ => NumberWords.Of(board) };
        var people = $"{NumberWords.Start(NumberWords.Count(own, "ein Agent", "Agenten"))} in der Administration, {lead} im Board.";
        return open == 0 ? people : $"{people} {NumberWords.Start(NumberWords.Count(open, "ein Agent", "Agenten"))} {NumberWords.Verb(open, "braucht", "brauchen")} noch ein Department.";
    }

    // ---------- relationships ----------

    public static RowView Relationship(RelationshipRow row)
    {
        var place = Words(AdministrationDisplay.Name(row.Kind), row.Since is { } since ? $"seit {StaffRows.Date(since)}" : null);
        return new RowView(row.Id, string.Empty, $"{row.AgentAName} und {row.AgentBName}", null, place, null, null, false, null,
            Scenes.Scenes.Pair(StaffWords.Look(row.AgentAId), StaffWords.Look(row.AgentBId)),
            new PreviewView($"{row.AgentAName} und {row.AgentBName}", null, [("Art", AdministrationDisplay.Name(row.Kind)), ("Seit", row.Since is { } day ? StaffRows.Date(day) : "")], row.Note)
            {
                Agents = [new(row.AgentAId, row.AgentAName), new(row.AgentBId, row.AgentBName)],
            }) { Short = row.Note ?? string.Empty };
    }

    public static IReadOnlyList<WorkspaceView<SecurityCheckRow>> CheckViews { get; } =
    [
        new(Everything, "Alle"),
        new("laufend", "Läuft", c => c.Passed is null),
        new("bestanden", "Bestanden", c => c.Passed is true),
        new("durchgefallen", "Nicht bestanden", c => c.Passed is false),
    ];

    /// <summary>The running ones first.</summary>
    public static IReadOnlyList<SecurityCheckRow> Ordered(IEnumerable<SecurityCheckRow> rows) => rows.OrderBy(c => c.Passed is not null).ToList();

    public static RowView Check(SecurityCheckRow row)
    {
        var state = row.Passed switch { true => "Bestanden", false => "Nicht bestanden", _ => "Läuft" };
        return new RowView(row.Id, $"/bewerbungen/{row.Id}", row.Name, row.CaseNumber, $"eingereicht am {Day(row.SubmittedAt)}", null, state,
            row.Passed is false, row.Passed is null ? "Läuft gerade" : "Entschieden", Scenes.Scenes.Figure(row.Passed switch { true => "haken", false => "schloss", _ => "lupe" }),
            new PreviewView($"Bewerbung {row.CaseNumber}, eingereicht am {Day(row.SubmittedAt)}.", null, [("Stand", state), ("Zuständig", row.AssignedAgentName ?? "niemand")])
            {
                Agents = NamedAgent.Of(row.AssignedAgentId, row.AssignedAgentName),
            });
    }

    // ---------- evaluations ----------

    public static IReadOnlyList<WorkspaceView<EvaluationOverviewRow>> EvaluationViews { get; } =
    [
        new(Everything, "Alle"),
        new("offen", "Braucht eine", e => e.Stale),
        new("negativ", "Zuletzt negativ", e => e.Negative),
        new("befoerderung", "Beförderung wartet", e => e.PromotionWaits),
    ];

    /// <summary>Who waits for a promotion, then who has none or a bad one.</summary>
    public static IReadOnlyList<EvaluationOverviewRow> Ordered(IEnumerable<EvaluationOverviewRow> rows) => rows.OrderBy(Need).ToList();

    private static int Need(EvaluationOverviewRow row) => row.PromotionWaits && (row.Stale || row.Negative) ? 0 : row.Stale || row.Negative ? 1 : 2;

    public static RowView Evaluation(EvaluationOverviewRow row)
    {
        var last = row.LastGrade is { } grade ? $"zuletzt {EvaluationGradeDisplay.Word(grade)}{(row.LastDate is { } at ? $", am {StaffRows.Date(at)}" : null)}" : "noch nie beurteilt";
        var need = Need(row);
        var state = row.Negative ? "Negativ" : row.Stale ? row.LastDate is null ? "Fehlt" : "Überfällig" : null;
        return new RowView(row.AgentId, File(row.AgentId, StaffRecord.Evaluations), row.Codename, null, Words(row.Rank is { } rank ? RankDisplay.Name(rank) : null, last), null, state,
            need < 2, need switch { 0 => "Die Beförderung wartet darauf", 1 => "Beurteilung nötig", _ => "In Ordnung" }, Head(row.AgentId),
            new PreviewView(NumberWords.Start(last) + ".", need < 2 ? "Bis dahin ist eine Beförderung gesperrt." : null, [("Beförderung", row.PromotionWaits ? "beantragt" : "")]));
    }

    // ---------- promotions ----------

    public static RowView Promotion(PromotionOverviewRow row)
    {
        var way = row.CurrentRank is { } from ? $"{RankDisplay.Name(from)}, soll {RankDisplay.Name(row.TargetRank)} werden" : $"soll {RankDisplay.Name(row.TargetRank)} werden";
        return new RowView(row.Id, File(row.AgentId, StaffRecord.Promotions), row.Codename, null, way, null, row.BlockedByProceeding ? "Verfahren läuft" : null, row.BlockedByProceeding,
            null, StaffScenes.Ladder(row.CurrentRank, row.TargetRank),
            new PreviewView(NumberWords.Start(way) + ".", row.BlockedByProceeding ? "Ein laufendes Disziplinarverfahren sperrt die Beförderung." : null,
                [("Beantragt", $"am {Day(row.CreatedAt)}"), ("Von", row.RequesterName ?? "")]) { Agents = NamedAgent.Of(row.RequesterId, row.RequesterName) });
    }

    // ---------- transfers ----------

    public static IReadOnlyList<WorkspaceView<TransferLine>> TransferViews { get; } =
    [
        new("antraege", "Anträge", t => t.Request is not null),
        new("offen", "Noch offen", t => t.Request is { } r && TransferRules.IsPending(r.Status)),
        new("wechsel", "Bisherige Wechsel", t => t.Move is not null),
    ];

    /// <summary>Requests by what they wait for, then the changes; the newest first in each part.</summary>
    public static IReadOnlyList<TransferLine> Transfers(IReadOnlyList<TransferRow> requests, IReadOnlyList<TransferHistoryRow> moves)
        => requests.OrderBy(Stage).ThenByDescending(r => r.CreatedAt).Select(r => new TransferLine(r, null))
            .Concat(moves.Select(m => new TransferLine(null, m))).ToList();

    private static int Stage(TransferRow row) => row.Status switch { TransferRequestStatus.Open => 0, TransferRequestStatus.Heard => 1, _ => 2 };

    public static string Address(TransferRow row) => $"{AdministrationSections.Route("versetzungen")}?antrag={Uri.EscapeDataString(row.Id)}";

    public static string Way(Division? from, Division? to) => (from, to) switch
    {
        ({ } a, { } b) => $"von {DivisionDisplay.Name(a)} nach {DivisionDisplay.Name(b)}",
        (null, { } b) => $"neu in {DivisionDisplay.Name(b)}",
        ({ } a, null) => $"raus aus {DivisionDisplay.Name(a)}",
        _ => "Wechsel",
    };

    public static RowView Transfer(TransferLine line)
    {
        var picture = Scenes.Scenes.Figure("tuer");
        if (line.Move is { } move)
        {
            return new RowView(line.Id, File(move.AgentId), move.AgentName, null, Way(move.From, move.To), null, Day(move.At), false,
                MonthWords.Month(move.At), picture, new PreviewView(NumberWords.Start(Way(move.From, move.To)) + ".", null, [("Am", Day(move.At)), ("Durch", move.ByName ?? "")])
                {
                    Agents = NamedAgent.Of(move.ById, move.ByName),
                });
        }
        var row = line.Request!;
        return new RowView(row.Id, Address(row), row.AgentName, null, Way(row.From, row.To), null, AdministrationDisplay.Name(row.Status),
            row.Status == TransferRequestStatus.Open, Stage(row) switch { 0 => "Wartet auf die Anhörung", 1 => "Wartet auf die Entscheidung", _ => "Entschieden" }, picture,
            new PreviewView(Cut(row.Reason, PreviewLimit), null, [("Beantragt", $"am {Day(row.CreatedAt)}"), ("Von", row.RequesterName ?? "")])
            {
                Agents = NamedAgent.Of(row.RequesterId, row.RequesterName),
            });
    }

    public static string TransferSentence(IReadOnlyList<TransferLine> rows)
    {
        var open = rows.Select(r => r.Request).OfType<TransferRow>().Where(r => TransferRules.IsPending(r.Status)).ToList();
        var unheard = open.Count(r => r.Status == TransferRequestStatus.Open);
        return open.Count == 0 ? "Gerade wartet kein Antrag."
            : unheard == 0 ? $"{WorkspaceWords.Waiting(open.Count, "ein Antrag", "Anträge")} auf die Entscheidung."
            : $"{WorkspaceWords.Waiting(open.Count, "ein Antrag", "Anträge")}, {(unheard == open.Count ? "zuerst" : $"{(unheard == 1 ? "einer" : NumberWords.Of(unheard))} davon")} auf die Anhörung.";
    }

    // ---------- proposals ----------

    public static IReadOnlyList<WorkspaceView<DecorationProposalRow>> ProposalViews { get; } =
    [
        new(Everything, "Alle"),
        new("offen", "Offen", p => p.Status == DecorationProposalStatus.Open),
        new("verliehen", "Verliehen", p => p.Status == DecorationProposalStatus.Accepted),
        new("abgelehnt", "Abgelehnt", p => p.Status == DecorationProposalStatus.Refused),
    ];

    public static IReadOnlyList<DecorationProposalRow> Ordered(IEnumerable<DecorationProposalRow> rows)
        => rows.OrderBy(p => p.Status != DecorationProposalStatus.Open).ThenByDescending(p => p.CreatedAt).ToList();

    public static string Address(DecorationProposalRow row) => $"{AdministrationSections.Route("auszeichnungen")}?vorschlag={Uri.EscapeDataString(row.Id)}";

    public static RowView Proposal(DecorationProposalRow row)
        => new(row.Id, Address(row), row.AgentName, null, row.DecorationName, null, AdministrationDisplay.Name(row.Status), false,
            row.Status == DecorationProposalStatus.Open ? "Wartet auf euch" : "Entschieden", Scenes.Scenes.Figure("schild"),
            new PreviewView(Cut(row.Reason, PreviewLimit), null, [("Vorgeschlagen", $"am {Day(row.CreatedAt)}"), ("Von", row.ProposerName ?? "")])
            {
                Agents = NamedAgent.Of(row.ProposerId, row.ProposerName),
            });

    // ---------- references ----------

    public static RowView Reference(ServiceReferenceRow row)
    {
        var place = Words(AdministrationDisplay.Name(row.Reason), row.Grade is { } grade ? $"Note {EvaluationGradeDisplay.Word(grade)}" : null);
        return new RowView(row.Id, File(row.AgentId, StaffRecord.Administration), row.AgentName, null, place, null, StaffRows.Date(row.IssuedOn), false,
            row.IssuedOn.Year.ToString(CultureInfo.InvariantCulture), Scenes.Scenes.Figure("unterschrift"),
            new PreviewView($"Dienstzeugnis: {place}.", null, [("Ausgestellt", StaffRows.Date(row.IssuedOn)), ("Von", row.IssuedByName ?? "")]) { Agents = NamedAgent.Of(row.IssuedById, row.IssuedByName) });
    }

    // ---------- proceedings ----------

    /// <summary>The row says what the list always said: number, agent, stage, measure, day. Nothing of the grounds.</summary>
    public static RowView Proceeding(DisciplinaryRow row)
    {
        var closed = DisciplinaryRules.IsClosed(row.Status);
        var day = closed ? row.ClosedAt : row.OpenedAt;
        var place = Words(day is { } at ? $"{(closed ? "abgeschlossen" : "eingeleitet")} am {Day(at)}" : null, row.Measure is { } measure ? AdministrationDisplay.Name(measure) : null);
        return new RowView(row.Id, DisciplinaryService.Href(row.Id), row.AgentName, row.CaseNumber, place, null,
            row.ProvisionallySuspended ? "Suspendiert" : AdministrationDisplay.Name(row.Status), row.ProvisionallySuspended,
            closed && day is { } month ? MonthWords.Month(month) : null, WorkspaceScenes.Scale(row.Status),
            new PreviewView($"{AdministrationDisplay.Name(row.Status)}, {place}.", null, []));
    }

    /// <summary>Closed ones by the day they ended.</summary>
    public static IReadOnlyList<DisciplinaryRow> Ordered(IEnumerable<DisciplinaryRow> rows, bool closed)
        => (closed ? rows.OrderByDescending(r => r.ClosedAt) : rows.OrderByDescending(r => r.OpenedAt)).ToList();

    public static IReadOnlyList<WorkspaceView<DisciplinaryRow>> ProceedingViews(bool closed) => closed
        ? [new(Everything, "Alle"), new("verfuegt", "Verfügung erlassen", p => p.Status == DisciplinaryStatus.Decided), new("eingestellt", "Eingestellt", p => p.Status == DisciplinaryStatus.Discontinued)]
        : [new(Everything, "Alle"), new("suspendiert", "Suspendiert", p => p.ProvisionallySuspended), new("ausgesetzt", "Ausgesetzt", p => p.Status == DisciplinaryStatus.Suspended)];

    public static string ProceedingSentence(IReadOnlyList<DisciplinaryRow> rows, bool closed)
    {
        if (closed)
        {
            var decided = rows.Count(r => r.Status == DisciplinaryStatus.Decided);
            return rows.Count == 0 ? "Noch kein Verfahren ist abgeschlossen."
                : rows.Count == 1 ? $"Das einzige Verfahren {(decided == 1 ? "endete mit einer Verfügung" : "wurde eingestellt")}."
                : $"{NumberWords.Part(decided, rows.Count, "Verfahren", "eines")} {NumberWords.Verb(decided, "endete", "endeten")} mit einer Verfügung.";
        }
        var suspended = rows.Count(r => r.ProvisionallySuspended);
        return rows.Count == 0 ? "Gerade läuft kein Verfahren."
            : $"{NumberWords.Start(NumberWords.Count(rows.Count, "ein Verfahren", "Verfahren"))} {NumberWords.Verb(rows.Count, "läuft", "laufen")}{(suspended == 0 ? "." : $", {NumberWords.Count(suspended, "ein Agent", "Agenten")} {NumberWords.Verb(suspended, "ist", "sind")} suspendiert.")}";
    }

    // ---------- parliament ----------

    public static bool Running(ParliamentaryInquiryStatus status) => status is ParliamentaryInquiryStatus.Received or ParliamentaryInquiryStatus.InProgress;

    public static IReadOnlyList<WorkspaceView<ParliamentRow>> InquiryViews { get; } =
    [
        new(Everything, "Alle"),
        new("offen", "Offen", p => Running(p.Status)),
        new("ueberfaellig", "Über der Frist", p => p.Overdue),
        new("beantwortet", "Beantwortet", p => p.Status == ParliamentaryInquiryStatus.Answered),
    ];

    /// <param name="partner">Parliament's own view: no name of the house.</param>
    public static RowView Inquiry(ParliamentRow row, bool partner, DateTime nowUtc)
    {
        var running = Running(row.Status);
        var place = running ? $"eingegangen am {Day(row.ReceivedAt)}" : row.AnsweredAt is { } at ? $"beantwortet am {Day(at)}" : $"eingegangen am {Day(row.ReceivedAt)}";
        return new RowView(row.Id, partner ? ParliamentService.PartnerHref(row.Id) : ParliamentService.InternalHref(row.Id), row.Title, row.CaseNumber, place, null,
            running ? $"Frist {Day(row.DueAt)}" : AdministrationDisplay.Name(row.Status), row.Overdue, running ? "Offen" : "Erledigt",
            WorkspaceScenes.Dome(row.ReceivedAt, row.DueAt, row.Status == ParliamentaryInquiryStatus.Answered, nowUtc),
            new PreviewView($"{AdministrationDisplay.Name(row.Status)}, {place}.", row.Overdue ? "Die Frist ist überschritten." : null,
                [("Frist", Day(row.DueAt)), ("Gestellt von", row.SubmitterName ?? ""), ("Bearbeitung", partner ? "" : row.AssignedToName ?? "niemand")]));
    }

    public static string InquirySentence(IReadOnlyList<ParliamentRow> rows)
    {
        var open = rows.Count(r => Running(r.Status));
        var late = rows.Count(r => r.Overdue);
        var time = (open, late) switch
        {
            (1, 0) => "in der Frist",
            (1, _) => "über der Frist",
            (_, 0) => "alle in der Frist",
            (_, 1) => "eine davon über der Frist",
            _ => $"{(late == open ? "alle" : $"{NumberWords.Of(late)} davon")} über der Frist",
        };
        return open == 0 ? "Gerade ist keine Anfrage offen."
            : $"{NumberWords.Start(NumberWords.Count(open, "eine Anfrage", "Anfragen"))} {NumberWords.Verb(open, "ist", "sind")} offen, {time}.";
    }

    // ---------- shared ----------

    private static string Words(params string?[] parts) => string.Join(", ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
}

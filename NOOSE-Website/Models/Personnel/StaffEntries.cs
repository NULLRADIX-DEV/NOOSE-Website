using System.Globalization;
using NOOSE_Website.Data.Entities.Financing;
using NOOSE_Website.Data.Entities.Food;
using NOOSE_Website.Data.Entities.Llm;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Administration;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Decorations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Financing;
using NOOSE_Website.Models.Food;
using NOOSE_Website.Models.Gamification;
using NOOSE_Website.Models.Llm;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Tests;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Models.Personnel;

/// <summary>What the sections of a personnel file list, one line per thing; only of what the services returned.</summary>
public static class StaffEntries
{
    private static string Local(DateTime utc) => StaffRows.Date(MonthWords.Local(utc));

    // wall clock
    private static string Entered(DateTime local)
        => local.ToString(local.TimeOfDay == TimeSpan.Zero ? "dd.MM.yyyy" : "dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

    private static string? Words(params string?[] parts)
    {
        var filled = parts.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        return filled.Count == 0 ? null : string.Join(", ", filled);
    }

    // ---------- career ----------

    public static IReadOnlyList<EntryView> Ranks(IReadOnlyList<AgentRankHistory> rows)
        => rows.Select(r => new EntryView(StaffRecord.RankWords(r), RecordEntries.Moment(r.Timestamp), r.ActorName, r.Reason, Scene: StaffScenes.Ladder(r.Alt, r.New))).ToList();

    public static EntryView Request(AgentPromotionRequest request, bool demotion, Scene ladder)
        => new($"{(demotion ? PromotionRules.DemotionLabel : PromotionRules.PromotionLabel)} zum {RankDisplay.Name(request.TargetRank)}",
            PromotionStatusDisplay.Name(request.Status),
            request.DecidedAt is { } decided && request.Status != PromotionStatus.Requested
                ? Words($"am {Local(decided)}", request.DeciderName is null ? null : $"entschieden von {request.DeciderName}")
                : Words($"am {Local(request.CreatedAt)}", request.RequesterName is null ? null : $"beantragt von {request.RequesterName}"),
            Urgent: request.Status == PromotionStatus.Requested, Scene: ladder)
            {
                // no decider id
                Agents = request.DecidedAt is not null && request.Status != PromotionStatus.Requested ? [] : NamedAgent.Of(request.CreatedById, request.RequesterName),
            };

    /// <summary>Where the training stands.</summary>
    public static string? Training(IReadOnlyList<AgentModuleStatus>? modules, ProbationView? probation)
    {
        if (modules is not { Count: > 0 })
        {
            return null;
        }
        var done = modules.Count(m => m.IsCompleted);
        var learned = modules.Count == 1 ? $"Das einzige Modul ist {(done == 1 ? null : "noch nicht ")}geschafft"
            : done == modules.Count ? "Alle Module sind geschafft"
            : $"{NumberWords.Part(done, modules.Count, "Modulen", "eines")} {NumberWords.Verb(done, "ist", "sind")} geschafft";
        if (probation is not { IsOpen: true })
        {
            return $"{learned}.";
        }
        var trial = probation.Light switch
        {
            ProbationLight.Green => "liegt im Plan",
            ProbationLight.Yellow => "ist im Verzug",
            ProbationLight.Red => "ist abgelaufen",
            _ => "läuft",
        };
        return $"{learned}, die Probezeit {trial}.";
    }

    public static IReadOnlyList<FactView> Probation(ProbationView probation) =>
    [
        FactView.Agent("Pate", probation.MentorAgentId, probation.MentorCodename, "Noch keiner"),
        probation.IsOpen ? new("Probezeit bis", Local(probation.EndsAt), Urgent: probation.EndsAt <= DateTime.UtcNow)
            : new("Probezeit", $"{Local(probation.StartedAt)} bis {Local(probation.EndsAt)}"),
        new("Pflichtmodule", $"{probation.MandatoryDone} von {probation.MandatoryTotal}"),
        new("Abgeschlossen", probation.ClosedAt is { } closed
            ? Words(ProbationRules.LightLabel(probation.Light), $"am {Local(closed)}", string.IsNullOrWhiteSpace(probation.ClosedByName) ? null : $"durch {probation.ClosedByName}") : null),
    ];

    public static EntryView Module(AgentModuleStatus status, Scene scene)
        => new(status.Module.Name, status.IsCompleted ? "Geschafft" : "Offen",
            Words(status.CompletedAt is { } at ? $"am {MonthWords.Moment(at)}" : null, status.IsCompleted ? status.CompleterName : null,
                status.Module.IsMandatory ? "Pflicht" : null, status.Module.IsActive ? null : "nicht mehr aktiv"), Scene: scene) { Agents = NamedAgent.Of(status.CompleterId, status.CompleterName) };

    public static IReadOnlyList<EntryView> Tests(IReadOnlyList<AgentTestRow> rows, DateTime nowUtc)
        => rows.Select(r => new EntryView(r.TestTitle, r.State switch
                {
                    AgentTestState.Korrigiert => r.Passed switch { true => "Bestanden", false => "Nicht bestanden", _ => "Korrigiert" },
                    AgentTestState.ZuKorrigieren => "Zu korrigieren",
                    AgentTestState.Laeuft => "Läuft",
                    _ => r.IsOverdue(nowUtc) ? "Überfällig" : "Offen",
                },
                Words($"zugewiesen am {Local(r.AssignedAt)}", r.State == AgentTestState.Korrigiert ? $"{r.Points} von {r.MaxPoints} {(r.MaxPoints == 1 ? "Punkt" : "Punkten")}, {r.Percent} %" : null),
                Href: $"/tests/korrektur/{r.AssignmentId}", Urgent: r.Passed is false || (r.State == AgentTestState.Offen && r.IsOverdue(nowUtc)),
                Scene: r.Percent is { } percent ? Scenes.Scenes.Ring(percent, [], -1, $"{percent} %") : Scenes.Scenes.Figure("stift")))
            .ToList();

    public static IReadOnlyList<EntryView> Evaluations(IReadOnlyList<AgentEvaluation> rows)
        => rows.Select((e, i) => new EntryView(NumberWords.Start(EvaluationGradeDisplay.Word(e.Grade)), Entered(e.EntryDate),
                Words(e.Title == EvaluationRules.DefaultTitle(e.EntryDate) ? null : e.Title, string.IsNullOrWhiteSpace(e.AuthorName) ? null : $"von {e.AuthorName}"),
                Urgent: EvaluationRules.IsNegative(e.Grade), Scene: StaffScenes.Grades(rows, i)) { Agents = NamedAgent.Of(e.CreatedById, e.AuthorName) })
            .ToList();

    public static string EvaluationLead(IReadOnlyList<AgentEvaluation> rows, DateTime now)
        => rows.Count == 0 ? "Noch keine Beurteilung. Üblich ist alle vier Wochen eine."
            : StaffRecord.Overdue(rows, now) ? $"Zuletzt {EvaluationGradeDisplay.Word(rows[0].Grade)}, das liegt mehr als vier Wochen zurück."
            : $"Zuletzt {EvaluationGradeDisplay.Word(rows[0].Grade)}, am {StaffRows.Date(rows[0].EntryDate)}.";

    // ---------- file ----------

    public static IReadOnlyList<EntryView> Notes(IReadOnlyList<AgentNote> notes)
        => notes.Select(n => new EntryView(n.ArtLabel, Entered(n.EntryDate), string.IsNullOrWhiteSpace(n.AuthorName) ? null : $"von {n.AuthorName}",
                Scene: Scenes.Scenes.Figure("schrift")) { Agents = NamedAgent.Of(n.CreatedById, n.AuthorName) })
            .ToList();

    public static IReadOnlyList<EntryView> Awards(IReadOnlyList<DecorationAwardView> awards)
        => awards.Select(a => new EntryView(a.DecorationName, a.IsRevoked ? "Aberkannt" : StaffRows.Date(a.AwardedOn),
                Words(DecorationTierDisplay.Name(a.Tier), string.IsNullOrWhiteSpace(a.AwardedByName) ? null : $"von {a.AwardedByName}"), Urgent: a.IsRevoked,
                Scene: Scenes.Scenes.Figure("schild")) { Agents = NamedAgent.Of(a.AwardedById, a.AwardedByName) })
            .ToList();

    public static IReadOnlyList<EntryView> Badges(IReadOnlyList<BadgeView> badges)
        => badges.Select((b, i) => new EntryView(b.Label, StaffRows.Date(b.AwardedAt), b.Description, Scene: StaffScenes.Medals(badges.Count, i))).ToList();

    public static IReadOnlyList<EntryView> Clearances(IReadOnlyList<ClearanceHoldingView> holdings)
        => holdings.Select(h => new EntryView(h.Ended ? h.Program : DocumentClassificationDisplay.Label(h.Level), h.Ended ? "Abgelaufen" : null,
                Words(h.Source, h.GrantedAt is { } at ? $"vergeben am {MeetingTime.Text(at)}{(h.GrantedBy is { } by ? $" von {by}" : string.Empty)}" : null),
                h.Reason, Scene: Scenes.Scenes.Figure("schluessel")) { MoreLabel = "Grund", Agents = NamedAgent.Of(h.GrantedById, h.GrantedBy) })
            .ToList();

    public static IReadOnlyList<EntryView> FirearmUses(IReadOnlyList<FirearmUseRow> rows)
        => rows.Select(r => new EntryView(MonthWords.Moment(r.Timestamp), null, r.CoAgents.Count == 0 ? null : FirearmUseViews.With(r), r.Reason,
                Scene: Scenes.Scenes.Figure("waffe")) { MoreLabel = "Grund", Agents = r.With })
            .ToList();

    // ---------- administration ----------

    public static IReadOnlyList<EntryView> Proceedings(IReadOnlyList<DisciplinaryRow> rows)
        => rows.Select(p => new EntryView(p.CaseNumber, AdministrationDisplay.Name(p.Status),
                Words(p.Measure is { } measure ? AdministrationDisplay.Name(measure) : null, p.ClosedAt is { } closed ? $"am {Local(closed)}" : null),
                Href: DisciplinaryService.Href(p.Id), Scene: Scenes.Scenes.Figure("klammer")))
            .ToList();

    public static EntryView Transfer(TransferRow row)
        => new($"{(row.From is { } from ? $"Von {DivisionDisplay.Short(from)} n" : "N")}ach {DivisionDisplay.Short(row.To)}", AdministrationDisplay.Name(row.Status),
            Words($"am {Local(row.CreatedAt)}", row.RequesterName is null ? null : $"beantragt von {row.RequesterName}"),
            Urgent: TransferRules.IsPending(row.Status), Scene: Scenes.Scenes.Figure("tuer")) { Agents = NamedAgent.Of(row.RequesterId, row.RequesterName) };

    public static string Hearing(TransferRow row)
        => $"Anhörung{(row.HearingAt is { } at ? $" am {Local(at)}" : string.Empty)}{(row.HearingByName is { } by ? $" durch {by}" : string.Empty)}: {row.HearingNote}";

    public static string Decision(TransferRow row)
        => $"Entschieden{(row.DecidedByName is { } by ? $" von {by}" : string.Empty)} am {Local(row.DecidedAt!.Value)}{(string.IsNullOrWhiteSpace(row.DecisionNote) ? "." : $": {row.DecisionNote}")}";

    public static IReadOnlyList<EntryView> Moves(IReadOnlyList<TransferHistoryRow> rows)
        => rows.Select(h => new EntryView((h.From, h.To) switch
                {
                    ({ } from, { } to) => $"Von {DivisionDisplay.Short(from)} nach {DivisionDisplay.Short(to)}",
                    (null, { } to) => $"Neu in {DivisionDisplay.Short(to)}",
                    ({ } from, null) => $"Raus aus {DivisionDisplay.Short(from)}",
                    _ => "Wechsel",
                }, RecordEntries.Moment(h.At), h.ByName is null ? null : $"durch {h.ByName}", Scene: Scenes.Scenes.Figure("tuer")) { Agents = NamedAgent.Of(h.ById, h.ByName) })
            .ToList();

    public static IReadOnlyList<EntryView> References(IReadOnlyList<ServiceReferenceRow> rows)
        => rows.Select(r => new EntryView(AdministrationDisplay.Name(r.Reason), StaffRows.Date(r.IssuedOn),
                Words(r.Grade is { } grade ? $"Note {EvaluationGradeDisplay.Word(grade)}" : null, r.IssuedByName is null ? null : $"von {r.IssuedByName}"),
                Scene: Scenes.Scenes.Figure("unterschrift")) { Agents = NamedAgent.Of(r.IssuedById, r.IssuedByName) })
            .ToList();

    // ---------- supply ----------

    public static string Budget(FinancingBudgetStatus status)
        => status.Remaining >= 0 ? $"Im {FinancingPeriod.Label(status.Year, status.Month)} bleiben {Money.Format(status.Remaining)} von {Money.Format(status.Available)}."
            : $"Im {FinancingPeriod.Label(status.Year, status.Month)} ist das Budget um {Money.Format(-status.Remaining)} überzogen.";

    public static IReadOnlyList<FactView> BudgetFacts(FinancingBudgetStatus status) =>
    [
        new("Verbraucht", Money.Format(status.Consumed)),
        new(status.IsOverride ? "Eigenes Budget" : $"Budget als {RankDisplay.Name(status.Rank)}", Money.Format(status.BaseBudget)),
        new($"Aus dem Vormonat ({status.CarryPercent} %)", Money.Format(status.CarryIn)),
    ];

    public static IReadOnlyList<EntryView> FinancingRequests(IReadOnlyList<FinancingRequestDisplay> rows)
        => rows.Select(r => new EntryView(r.Request.Lines.Count == 0 ? r.Request.CaseNumber : Items(r.Request.Lines.Select(l => (FinancingMath.EffectiveQuantity(l), l.ItemName))),
                FinancingStatusDisplay.Name(r.Request.Status),
                Words(Local(r.Request.CreatedAt), r.Request.ApprovedSubsidy is { } sum ? $"{Money.Format(sum)} genehmigt" : $"{Money.Format(r.Request.RequestedSubsidy)} beantragt"),
                Href: $"/finanzierungen/{r.Request.Id}", Scene: Scenes.Scenes.Figure("korb")))
            .ToList();

    public static IReadOnlyList<EntryView> Months(IReadOnlyList<FinancingBudgetPeriod> periods)
        => periods.Select(p => new EntryView(FinancingPeriod.Label(p.Year, p.Month), $"{Money.Format(p.Consumed)} verbraucht",
                Words($"Budget {Money.Format(p.BaseBudget)}", $"dazu {Money.Format(p.CarryIn)}", $"{Money.Format(p.CarryOut)} weitergegeben ({p.CarryPercent} %)"),
                Scene: StaffScenes.Left(p.BaseBudget + p.CarryIn - p.Consumed, p.BaseBudget + p.CarryIn)))
            .ToList();

    public static string Food(FoodLimitStatus status)
        => $"Noch {Of(status.FoodRemaining, status.FoodLimit)} Essen und {Of(status.DrinkRemaining, status.DrinkLimit)} Getränke diese Woche.";

    private static string Of(int left, int limit) => $"{Math.Max(0, left)} von {limit}";

    public static IReadOnlyList<FactView> FoodFacts(FoodLimitStatus status) =>
    [
        new("Essen verbraucht", status.FoodConsumed.ToString(CultureInfo.InvariantCulture), Urgent: status.FoodRemaining < 0),
        new("Trinken verbraucht", status.DrinkConsumed.ToString(CultureInfo.InvariantCulture), Urgent: status.DrinkRemaining < 0),
        new("Limits", (status.FoodIsOverride, status.DrinkIsOverride) switch
        {
            (true, true) => "Beide eigens gesetzt",
            (true, false) => "Essen eigens gesetzt",
            (false, true) => "Trinken eigens gesetzt",
            _ => $"Üblich für {RankDisplay.Name(status.Rank)}",
        }),
    ];

    public static IReadOnlyList<EntryView> FoodRequests(IReadOnlyList<FoodRequestDisplay> rows)
        => rows.Select(r => new EntryView(r.Request.Lines.Count == 0 ? r.Request.CaseNumber : Items(r.Request.Lines.Select(l => (FoodService.EffectiveQuantity(l), l.ItemName))),
                FoodRequestStatusDisplay.Name(r.Request.Status),
                Words(Local(r.Request.CreatedAt), r.Request.FoodApproved is null && r.Request.DrinkApproved is null
                    ? $"{FoodService.Summary(r.Request.FoodRequested, r.Request.DrinkRequested)} angefordert"
                    : $"{FoodService.Summary(r.Request.FoodApproved ?? 0, r.Request.DrinkApproved ?? 0)} genehmigt"),
                Href: $"/verpflegung/{r.Request.Id}", Scene: Scenes.Scenes.Figure("korb")))
            .ToList();

    private static string Items(IEnumerable<(int Quantity, string Name)> lines)
    {
        var all = lines.Select(l => $"{l.Quantity}× {l.Name}").ToList();
        return all.Count == 1 ? all[0] : $"{all[0]} und {(all.Count == 2 ? "ein weiteres" : $"{NumberWords.Of(all.Count - 1)} weitere")}";
    }

    public static string Quota(LlmQuotaStatus status)
        => status.IsBlocked ? $"Das Kontingent für {status.PeriodLabel} ist aufgebraucht."
            : $"{NumberWords.Digits(status.Remaining)} von {NumberWords.Digits(status.Available)} Token bleiben in {status.PeriodLabel}.";

    public static IReadOnlyList<FactView> QuotaFacts(LlmQuotaStatus status) =>
    [
        new("Verbraucht", NumberWords.Digits(status.Consumed)),
        new(status.IsOverride ? "Eigenes Kontingent" : "Nach Dienstgrad", NumberWords.Digits(status.BaseWeekly)),
        new("Aus der Vorwoche", NumberWords.Digits(status.CarryIn)),
    ];

    public static IReadOnlyList<EntryView> Weeks(IReadOnlyList<LlmQuotaPeriod> periods)
        => periods.Select(p => new EntryView(IsoWeekPeriod.Label(p.Year, p.Week), $"{NumberWords.Digits(p.Consumed)} verbraucht",
                Words($"Kontingent {NumberWords.Digits(p.BaseWeekly)}", $"dazu {NumberWords.Digits(p.CarryIn)}", $"{NumberWords.Digits(p.CarryOut)} weitergegeben ({p.CarryPercent} %)"),
                Scene: StaffScenes.Left(p.BaseWeekly + p.CarryIn - p.Consumed, p.BaseWeekly + p.CarryIn)))
            .ToList();

    public static IReadOnlyList<EntryView> Corrections(IReadOnlyList<LlmQuotaAdjustment> rows)
        => rows.Select(a => new EntryView($"{(a.Tokens > 0 ? "+" : "\u2212")}{NumberWords.Digits(Math.Abs(a.Tokens))} für {IsoWeekPeriod.Label(a.Year, a.Week)}", Local(a.CreatedAt),
                a.CreatedByName is null ? null : $"von {a.CreatedByName}", a.Reason, Scene: Scenes.Scenes.Figure("stift")) { Agents = NamedAgent.Of(a.CreatedById, a.CreatedByName) })
            .ToList();
}

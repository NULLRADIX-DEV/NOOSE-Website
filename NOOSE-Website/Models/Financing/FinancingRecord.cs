using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Financing;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Financing;

/// <summary>What a decision needs to know; only deciders get it.</summary>
public sealed record FinancingBasis(FinancingBudgetStatus Budget, decimal Balance);

/// <summary>Who may do what on one funding request; the service asks again.</summary>
public sealed record FinancingRights(bool Decide, bool OwnOpen, bool Delete, bool Write)
{
    public static FinancingRights Of(FinancingRequest request, ClaimsPrincipal user)
    {
        var decide = user.IsLeadership() && user.MayWrite();
        // the requester's own controls; read-only supervision and partners never get them
        var ownOpen = user.MayWrite() && request.AgentId is not null && request.AgentId == user.GetAgentId() && request.Status == FinancingStatus.Requested;
        return new(decide, ownOpen, request.Status != FinancingStatus.Paid && (decide || ownOpen), user.MayWrite());
    }
}

/// <summary>One funding request on one screen: what is asked for, how it stands and what comes next.</summary>
public static class FinancingRecord
{
    public const string Request = "antrag";
    public const string Comments = "kommentare";
    public const string History = OrgSections.Timeline;

    public const string Positions = "positionen";

    private const string Group = "Antrag";

    public static string Address(string id) => $"{AreaPages.Financing.Address}/{Uri.EscapeDataString(id)}";

    /// <param name="everyone">The viewer reads all requests, so the way back leads there.</param>
    public static IReadOnlyList<SectionLink> Sections(string id, bool everyone)
    {
        var record = Address(id);
        return
        [
            new(OrgSections.List, everyone ? "Alle Anträge" : "Meine Anträge", string.Empty, string.Empty,
                AreaPages.Financing.Of(everyone ? AreaPages.Everyone : AreaPages.Mine)),
            new(OrgSections.Overview, "Überblick", Group, "Worum geht es?", record),
            new(Request, "Antrag", Group, "Was genau wird beantragt?", $"{record}?tab={Request}"),
            new(Comments, "Notizen", Group, "Was sollten Kollegen wissen?", $"{record}?tab={Comments}"),
            new(History, "Zeitstrahl", Group, "Was ist der Reihe nach passiert?", $"{record}?tab={History}"),
        ];
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List)
            ?? links.First(l => l.Slug == OrgSections.Overview);

    /// <summary>What is asked for, by name.</summary>
    public static string Title(FinancingRequest request)
        => BasketWords.Title(request.Lines.Select(l => (FinancingMath.EffectiveQuantity(l), l.ItemName)).ToList()) ?? request.CaseNumber;

    /// <summary>The amount that counts now: granted once decided, else asked for.</summary>
    public static decimal Amount(FinancingRequest request) => request.ApprovedSubsidy ?? request.RequestedSubsidy;

    /// <param name="who">The requester's codename; null for one's own request.</param>
    public static string Sentence(FinancingRequest request, string? who, DateTime nowUtc)
    {
        var amount = $"{Money.Format(Amount(request))} für {who ?? "dich"}";
        return request.Status switch
        {
            FinancingStatus.Requested => $"{amount}, wartet {ListWording.Since(request.CreatedAt, nowUtc)} auf eine Entscheidung.",
            FinancingStatus.Approved => $"{amount}, genehmigt und noch nicht ausgezahlt.",
            FinancingStatus.Paid => $"{amount}, ausgezahlt{On(request.PaidAt, nowUtc)}.",
            FinancingStatus.Rejected => $"{amount}, abgelehnt{On(request.DecidedAt, nowUtc)}{By(request.DeciderName)}.",
            _ => who is null ? "Du hast den Antrag zurückgezogen." : $"{who} hat den Antrag zurückgezogen.",
        };
    }

    private static string On(DateTime? utc, DateTime nowUtc)
        => utc is { } at ? $" {WhenWords.Lower(WhenWords.Day(MonthWords.Local(at), MonthWords.Local(nowUtc)))}" : string.Empty;

    private static string By(string? name) => string.IsNullOrWhiteSpace(name) ? string.Empty : $" von {name}";

    public static RequestStep NextStep(FinancingRequest request, FinancingRights rights) => request.Status switch
    {
        // a request without its requester cannot be decided any more
        FinancingStatus.Requested when rights.Decide && request.AgentId is not null => RequestStep.Decide,
        FinancingStatus.Rejected when rights.Decide && request.AgentId is not null => RequestStep.DecideAgain,
        FinancingStatus.Approved when rights.Decide => RequestStep.Fulfil,
        FinancingStatus.Requested when rights.OwnOpen => RequestStep.AddNote,
        _ => RequestStep.None,
    };

    /// <summary>Why the money cannot go out yet; null when it can.</summary>
    public static string? PayoutProblem(FinancingRequest request, FinancingBasis? basis)
    {
        var amount = request.ApprovedSubsidy ?? 0m;
        return basis is null ? "Der Kassenstand lädt noch."
            : amount <= 0 ? "Für diesen Antrag ist kein Zuschuss genehmigt."
            : basis.Balance < amount
                ? $"Im Grüngeld liegen {Money.Format(basis.Balance)}, gebraucht werden {Money.Format(amount)}. Es fehlen {Money.Format(amount - basis.Balance)}."
            : null;
    }

    /// <summary>The cash now and after the payout; null for who does not decide, and while the money cannot go out.</summary>
    public static (decimal Now, decimal After)? Payout(FinancingRequest request, FinancingBasis? basis)
        => basis is not null && request.Status == FinancingStatus.Approved && PayoutProblem(request, basis) is null
            ? (basis.Balance, basis.Balance - (request.ApprovedSubsidy ?? 0m))
            : null;

    /// <summary>"Im Grüngeld liegen 954.920 $, danach 874.920 $."</summary>
    public static string? PayoutSentence(FinancingRequest request, FinancingBasis? basis)
        => Payout(request, basis) is { } cash ? $"Im Grüngeld liegen {Money.Format(cash.Now)}, danach {Money.Format(cash.After)}." : null;

    /// <summary>The cash losing its coins; null without a payout to show.</summary>
    public static Scene? PayoutPicture(FinancingRequest request, FinancingBasis? basis)
        => Payout(request, basis) is { } cash ? MoneyScenes.Booked(cash.After - cash.Now, cash.After) : null;

    /// <param name="basis">Set for deciders only.</param>
    public static IReadOnlyList<FactView> Facts(FinancingRequest request, string who, FinancingBasis? basis)
    {
        var open = request.Status is FinancingStatus.Requested or FinancingStatus.Rejected;
        return
        [
            new(request.ApprovedSubsidy is null ? "Zuschuss" : "Genehmigt", Money.Format(Amount(request))),
            open && basis is not null
                ? new("Budget übrig", Money.Format(basis.Budget.Remaining), Urgent: request.RequestedSubsidy > basis.Budget.Remaining)
                : new("Warenwert", Money.Format(request.RequestedGross)),
            FactView.Agent("Beantragt von", request.AgentId, who),
        ];
    }

    public static Scene Picture(FinancingRequest request, int current = -1)
        => MoneyScenes.Stacks(request.Lines.Select(l => new CoinStack(l.ItemName, FinancingMath.RequestedSubsidy(l), FinancingMath.EffectiveSubsidy(l))).ToList(), current);

    /// <summary>What a piece costs and how much of it is covered.</summary>
    private static string Price(FinancingRequestLine line)
        => $"Je {Money.Format(line.UnitPrice)}, {line.SubsidyPercent} % Zuschuss";

    /// <summary>The positions as lines of the overview, the amount at their end.</summary>
    public static IReadOnlyList<EntryView> Lines(FinancingRequest request)
        => request.Lines.Select((l, i) => new EntryView(l.ItemName, BasketWords.Pieces(l.Quantity, l.ApprovedQuantity),
                Money.Format(FinancingMath.EffectiveSubsidy(l)), $"{Price(l)}.", Urgent: l.ApprovedQuantity < l.Quantity, Scene: Picture(request, i)))
            .ToList();

    /// <summary>The positions with everything about them, for the page of the request.</summary>
    public static IReadOnlyList<EntryView> Details(FinancingRequest request)
        => request.Lines.Select((l, i) => new EntryView(l.Quantity == 1 ? l.ItemName : $"{l.Quantity}× {l.ItemName}", Money.Format(FinancingMath.EffectiveSubsidy(l)),
                string.IsNullOrWhiteSpace(l.Category) ? Price(l) : $"{Price(l)}, {l.Category}",
                l.ApprovedQuantity is { } granted ? $"Genehmigt: {granted} von {l.Quantity}" : null, Scene: Picture(request, i)))
            .ToList();

    public static IReadOnlyList<FactView> Sums(FinancingRequest request) =>
    [
        new("Warenwert", Money.Format(request.RequestedGross)),
        new("Beantragter Zuschuss", Money.Format(request.RequestedSubsidy)),
        new("Genehmigter Zuschuss", request.ApprovedSubsidy is { } sum ? Money.Format(sum) : null),
    ];

    /// <summary>Who did what when, as the profile lists it.</summary>
    /// <param name="booking">Deciders reach the booking of the payout.</param>
    public static IReadOnlyList<FactView> Course(FinancingRequest request, bool booking) =>
    [
        new("Gestellt", MonthWords.Moment(request.CreatedAt)),
        new("Entschieden", request.DecidedAt is { } decided ? $"{MonthWords.Moment(decided)}{By(request.DeciderName)}" : null),
        new("Ausgezahlt", request.PaidAt is { } paid ? $"{MonthWords.Moment(paid)}{By(request.PaidByName)}" : null,
            Href: booking && !string.IsNullOrEmpty(request.KassenBuchungId) ? $"/kasse/buchung/{request.KassenBuchungId}" : null),
        new("Akte", request.CaseNumber),
    ];

    /// <param name="timeline">Null while it loads.</param>
    /// <param name="payout">Stands on the stage while the money waits to go out.</param>
    public static IReadOnlyList<OverviewTopic> Topics(FinancingRequest request, FinancingRights rights,
        IReadOnlyList<TimelineEntry>? timeline, IReadOnlyList<SectionLink> links, Scene? payout = null)
    {
        SectionLink? Way(string slug, string name) => links.FirstOrDefault(l => l.Slug == slug) is { } link ? link with { Name = name } : null;
        var picture = Picture(request);
        return
        [
            new(Positions, "Positionen", Lines(request), "Der Antrag ist leer.", payout ?? picture, Way(Request, "Ganzer Antrag"),
                Lead: request.OverrunAmount is { } over ? $"Das liegt {Money.Format(over)} über dem Budget." : null),
            OverviewTopics.Happened(timeline is null ? null : RecordEntries.Recent(timeline), "Noch nichts passiert.", picture, Way(History, "Ganzer Zeitstrahl")),
            new(OverviewTopics.Profile, "Eckdaten", OverviewTopics.Lines(Sums(request).Concat(Course(request, rights.Decide)).Where(f => f.Value is not null)).ToList(),
                string.Empty, picture),
        ];
    }

    // ---------- the decision ----------

    public static IReadOnlyList<DecisionLine> Asked(FinancingRequest request)
        => request.Lines.Select(l => new DecisionLine(l.Id, l.ItemName, Price(l), l.Quantity)).ToList();

    /// <summary>What the chosen quantities cost and whether the budget holds them.</summary>
    public static DecisionVerdict Judge(FinancingRequest request, FinancingBudgetStatus budget, IReadOnlyDictionary<string, int> quantities)
    {
        var subsidy = FinancingMath.SubsidyTotal(request.Lines, l => quantities.GetValueOrDefault(l.Id));
        var over = subsidy - budget.Remaining;
        var name = string.IsNullOrWhiteSpace(budget.Codename) ? "Unbekannt" : budget.Codename;
        return subsidy <= 0 ? new("Es ist nichts genehmigt. Dann lehne den Antrag ab.", false, true)
            : over > 0 ? new($"{Money.Format(subsidy)} Zuschuss, das sind {Money.Format(over)} mehr, als {name} noch hat.", true, false)
            : new($"{Money.Format(subsidy)} Zuschuss. Danach bleiben {name} {Money.Format(-over)}.", false, false);
    }

    // ---------- a new request ----------

    /// <summary>What a basket costs and what stays, while it is filled.</summary>
    public static string Basket(decimal gross, decimal subsidy, FinancingBudgetStatus budget)
    {
        if (gross <= 0)
        {
            return StandingBudget(budget);
        }
        var own = gross - subsidy;
        var share = own > 0 ? $"Das FIB zahlt {Money.Format(subsidy)}, du {Money.Format(own)}." : $"Das FIB zahlt alles, {Money.Format(subsidy)}.";
        var left = budget.Remaining - subsidy;
        return left >= 0 ? $"{share} Danach bleiben dir {Money.Format(left)} im Budget."
            : $"{share} Das sind {Money.Format(-left)} mehr, als du noch hast. Du kannst den Antrag stellen, die Führung muss die Überschreitung dann begründen.";
    }

    /// <summary>What is left of the month.</summary>
    public static string StandingBudget(FinancingBudgetStatus budget)
        => budget.Year == 0 ? "Für dich ist kein Budget hinterlegt."
            : budget.Remaining >= 0 ? $"Im {FinancingPeriod.Label(budget.Year, budget.Month)} bleiben dir {Money.Format(budget.Remaining)} von {Money.Format(budget.Available)}."
            : $"Dein Budget für {FinancingPeriod.Label(budget.Year, budget.Month)} ist um {Money.Format(-budget.Remaining)} überzogen.";

    /// <summary>The one glass that fills with the basket.</summary>
    public static Scene Glass(FinancingBudgetStatus budget, decimal added)
        => AnalysisScenes.Left([("Dein Budget", (double)(budget.Consumed + added), (double)budget.Available)]);
}

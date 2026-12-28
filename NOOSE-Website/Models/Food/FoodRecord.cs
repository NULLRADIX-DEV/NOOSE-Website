using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Food;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Food;

/// <summary>Who may do what on one food request; the service asks again.</summary>
/// <param name="Issue">Hands out of the evidence room.</param>
public sealed record FoodRights(bool Decide, bool Issue, bool OwnOpen, bool Delete, bool Write)
{
    public static FoodRights Of(FoodRequest request, ClaimsPrincipal user)
    {
        var decide = user.IsLeadership() && user.MayWrite();
        var ownOpen = user.MayWrite() && request.AgentId is not null && request.AgentId == user.GetAgentId() && request.Status == FoodRequestStatus.Requested;
        return new(decide, user.MayEvidenceWithdraw() && user.MayWrite(), ownOpen,
            request.Status != FoodRequestStatus.Issued && (decide || ownOpen), user.MayWrite());
    }
}

/// <summary>One food request on one screen: what is asked for, how it stands and what comes next.</summary>
public static class FoodRecord
{
    public const string Request = "anforderung";
    public const string Comments = "kommentare";
    public const string History = OrgSections.Timeline;

    public const string Positions = "positionen";

    private const string Group = "Anforderung";

    public static string Address(string id) => $"{AreaPages.Food.Address}/{Uri.EscapeDataString(id)}";

    /// <param name="everyone">The viewer reads all requests, so the way back leads there.</param>
    public static IReadOnlyList<SectionLink> Sections(string id, bool everyone)
    {
        var record = Address(id);
        return
        [
            new(OrgSections.List, everyone ? "Alle Anforderungen" : "Meine Anforderungen", string.Empty, string.Empty,
                AreaPages.Food.Of(everyone ? AreaPages.Everyone : AreaPages.Mine)),
            new(OrgSections.Overview, "Überblick", Group, "Worum geht es?", record),
            new(Request, "Anforderung", Group, "Was genau wird gebraucht?", $"{record}?tab={Request}"),
            new(Comments, "Notizen", Group, "Was sollten Kollegen wissen?", $"{record}?tab={Comments}"),
            new(History, "Zeitstrahl", Group, "Was ist der Reihe nach passiert?", $"{record}?tab={History}"),
        ];
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List)
            ?? links.First(l => l.Slug == OrgSections.Overview);

    public static string Title(FoodRequest request)
        => BasketWords.Title(request.Lines.Select(l => (FoodService.EffectiveQuantity(l), l.ItemName)).ToList()) ?? request.CaseNumber;

    /// <summary>"drei Essen und zwei Getränke".</summary>
    public static string Pieces(int food, int drink)
    {
        var parts = new List<string>(2);
        if (food > 0)
        {
            parts.Add(NumberWords.Count(food, "ein Essen", "Essen"));
        }
        if (drink > 0)
        {
            parts.Add(NumberWords.Count(drink, "ein Getränk", "Getränke"));
        }
        return parts.Count == 0 ? "nichts" : NumberWords.Join(parts);
    }

    /// <summary>What counts now: granted once decided, else asked for.</summary>
    private static string Amount(FoodRequest request)
        => Pieces(request.FoodApproved ?? (request.DrinkApproved is null ? request.FoodRequested : 0),
            request.DrinkApproved ?? (request.FoodApproved is null ? request.DrinkRequested : 0));

    /// <param name="who">The requester's codename; null for one's own request.</param>
    public static string Sentence(FoodRequest request, string? who, DateTime nowUtc)
    {
        var amount = NumberWords.Start($"{Amount(request)} für {who ?? "dich"}");
        return request.Status switch
        {
            FoodRequestStatus.Requested => $"{amount}, wartet {ListWording.Since(request.CreatedAt, nowUtc)} auf eine Entscheidung.",
            FoodRequestStatus.Approved => $"{amount}, genehmigt und noch nicht ausgegeben.",
            FoodRequestStatus.Issued => $"{amount}, ausgegeben{On(request.IssuedAt, nowUtc)}.",
            FoodRequestStatus.Rejected => $"{amount}, abgelehnt{On(request.DecidedAt, nowUtc)}{By(request.DeciderName)}.",
            _ => who is null ? "Du hast die Anforderung zurückgezogen." : $"{who} hat die Anforderung zurückgezogen.",
        };
    }

    private static string On(DateTime? utc, DateTime nowUtc)
        => utc is { } at ? $" {WhenWords.Lower(WhenWords.Day(MonthWords.Local(at), MonthWords.Local(nowUtc)))}" : string.Empty;

    private static string By(string? name) => string.IsNullOrWhiteSpace(name) ? string.Empty : $" von {name}";

    public static RequestStep NextStep(FoodRequest request, FoodRights rights) => request.Status switch
    {
        // a request without its requester cannot be decided any more
        FoodRequestStatus.Requested when rights.Decide && request.AgentId is not null => RequestStep.Decide,
        FoodRequestStatus.Rejected when rights.Decide && request.AgentId is not null => RequestStep.DecideAgain,
        FoodRequestStatus.Approved when rights.Issue => RequestStep.Fulfil,
        FoodRequestStatus.Requested when rights.OwnOpen => RequestStep.AddNote,
        _ => RequestStep.None,
    };

    private static int StockOf(FoodRequestLine line, IReadOnlyDictionary<string, int> stock)
        => line.EvidenceItemId is { } item ? stock.GetValueOrDefault(item) : 0;

    /// <summary>Why nothing can be handed out yet; null when it can.</summary>
    /// <param name="stock">Pieces in the evidence room by item; null while it is unknown.</param>
    public static string? IssueProblem(FoodRequest request, IReadOnlyDictionary<string, int>? stock)
    {
        var lines = request.Lines.Where(l => FoodService.EffectiveQuantity(l) > 0).ToList();
        if (lines.Count == 0)
        {
            return "Für diese Anforderung ist nichts genehmigt.";
        }
        if (stock is null)
        {
            return "Der Bestand lädt noch.";
        }
        var missing = lines.Where(l => FoodService.EffectiveQuantity(l) > StockOf(l, stock))
            .Select(l => string.IsNullOrEmpty(l.EvidenceItemId)
                ? $"„{l.ItemName}“ gehört zu keinem Gegenstand mehr"
                : $"von „{l.ItemName}“ {(StockOf(l, stock) == 1 ? "ist" : "sind")} {StockOf(l, stock)} da und {FoodService.EffectiveQuantity(l)} nötig")
            .ToList();
        return missing.Count == 0 ? null : $"In der Asservatenkammer liegt nicht genug: {NumberWords.Join(missing)}.";
    }

    /// <summary>Each granted position on the shelf now and after the hand-out; empty for who may not hand out, and while it cannot happen.</summary>
    public static IReadOnlyList<(string Name, int Now, int After)> Shelf(FoodRequest request, IReadOnlyDictionary<string, int>? stock)
        => stock is null || request.Status != FoodRequestStatus.Approved || IssueProblem(request, stock) is not null ? []
            : request.Lines.Where(l => FoodService.EffectiveQuantity(l) > 0)
                // two lines may take the same item
                .GroupBy(l => l.EvidenceItemId, StringComparer.Ordinal)
                .Select(g => (g.First().ItemName, StockOf(g.First(), stock), StockOf(g.First(), stock) - g.Sum(FoodService.EffectiveQuantity)))
                .ToList();

    // more names would not be a short line
    private const int NamedLimit = 3;

    /// <summary>"Von „Burger“ sind 12 auf Lager, danach 10."; many positions are summed.</summary>
    public static string? ShelfSentence(IReadOnlyList<(string Name, int Now, int After)> shelf) => shelf.Count switch
    {
        0 => null,
        1 => $"Von „{shelf[0].Name}“ sind {shelf[0].Now} auf Lager, danach {shelf[0].After}.",
        <= NamedLimit => $"Danach bleiben auf Lager: {NumberWords.Join(shelf.Select(s => $"„{s.Name}“ {s.After} statt {s.Now}").ToList())}.",
        _ => $"Auf Lager sind davon {shelf.Sum(s => s.Now)} Stück, danach {shelf.Sum(s => s.After)}.",
    };

    /// <param name="limit">Set for deciders only.</param>
    public static IReadOnlyList<FactView> Facts(FoodRequest request, string who, FoodLimitStatus? limit)
    {
        var open = request.Status is FoodRequestStatus.Requested or FoodRequestStatus.Rejected;
        return
        [
            new(request.FoodApproved is null && request.DrinkApproved is null ? "Angefordert" : "Genehmigt", NumberWords.Start(Amount(request))),
            open && limit is not null
                ? new("Diese Woche übrig", $"{limit.FoodRemaining} Essen, {limit.DrinkRemaining} Trinken",
                    Urgent: (request.FoodRequested > 0 && request.FoodRequested > limit.FoodRemaining) || (request.DrinkRequested > 0 && request.DrinkRequested > limit.DrinkRemaining))
                : new("Zählt für", request.LimitWeekStart is { } week ? Week(week) : null),
            FactView.Agent("Angefordert von", request.AgentId, who),
        ];
    }

    /// <summary>"Woche ab 21. Dezember".</summary>
    public static string Week(DateTime start) => $"Woche ab {WhenWords.Date(start, start)}";

    /// <summary>One heap per position, every piece a grain.</summary>
    public static Scene Picture(FoodRequest request, int current = -1)
    {
        if (request.Lines.Count == 0)
        {
            return AnalysisScenes.Quiet;
        }
        // the page of heaps that holds the chosen one
        var from = current < 0 ? 0 : current / MoneyScenes.StackLimit * MoneyScenes.StackLimit;
        return AnalysisScenes.Heaps(request.Lines.Skip(from).Take(MoneyScenes.StackLimit).Select(l => new ScenePart(l.ItemName, FoodService.EffectiveQuantity(l))).ToList(),
            current < 0 ? -1 : current - from, from);
    }

    /// <summary>The positions as lines of the overview; the stock ends the line while it matters.</summary>
    public static IReadOnlyList<EntryView> Lines(FoodRequest request, IReadOnlyDictionary<string, int>? stock)
        => request.Lines.Select((l, i) => new EntryView(l.ItemName, BasketWords.Pieces(l.Quantity, l.ApprovedQuantity),
                stock is null ? FoodKindDisplay.Name(l.Kind) : $"{StockOf(l, stock)} auf Lager",
                stock is null ? null : $"{FoodKindDisplay.Name(l.Kind)}.",
                Urgent: l.ApprovedQuantity < l.Quantity || (stock is not null && StockOf(l, stock) < FoodService.EffectiveQuantity(l)), Scene: Picture(request, i)))
            .ToList();

    /// <summary>The positions with everything about them, for the page of the request.</summary>
    public static IReadOnlyList<EntryView> Details(FoodRequest request, IReadOnlyDictionary<string, int>? stock)
        => request.Lines.Select((l, i) => new EntryView(l.Quantity == 1 ? l.ItemName : $"{l.Quantity}× {l.ItemName}", FoodKindDisplay.Name(l.Kind),
                stock is null ? null : $"{StockOf(l, stock)} auf Lager",
                l.ApprovedQuantity is { } granted ? $"Genehmigt: {granted} von {l.Quantity}" : null, Scene: Picture(request, i)))
            .ToList();

    public static IReadOnlyList<FactView> Sums(FoodRequest request) =>
    [
        new("Angefordert", NumberWords.Start(Pieces(request.FoodRequested, request.DrinkRequested))),
        new("Genehmigt", request.FoodApproved is null && request.DrinkApproved is null ? null
            : NumberWords.Start(Pieces(request.FoodApproved ?? 0, request.DrinkApproved ?? 0))),
        new("Zählt für", request.LimitWeekStart is { } week ? Week(week) : null),
    ];

    /// <summary>Who did what when, as the profile lists it.</summary>
    /// <param name="evidence">The viewer may open the evidence room.</param>
    /// <param name="entryNumber">Case number of the withdrawal; null while unknown.</param>
    public static IReadOnlyList<FactView> Course(FoodRequest request, bool evidence, string? entryNumber) =>
    [
        new("Gestellt", MonthWords.Moment(request.CreatedAt)),
        new("Entschieden", request.DecidedAt is { } decided ? $"{MonthWords.Moment(decided)}{By(request.DeciderName)}" : null),
        new("Ausgegeben", request.IssuedAt is { } issued ? $"{MonthWords.Moment(issued)}{By(request.IssuedByName)}" : null),
        new("Herausnahme", evidence && !string.IsNullOrEmpty(request.EvidenceEntryId) ? entryNumber ?? "Eintrag öffnen" : null,
            Href: $"/asservatenkammer/eintrag/{request.EvidenceEntryId}"),
        new("Akte", request.CaseNumber),
    ];

    /// <summary>"Essen um zwei"; null within the limits.</summary>
    public static string? Overrun(int? food, int? drink)
    {
        var parts = new List<string>(2);
        if (food is > 0)
        {
            parts.Add($"{NumberWords.Of(food.Value)} Essen");
        }
        if (drink is > 0)
        {
            parts.Add($"{NumberWords.Of(drink.Value)} Trinken");
        }
        return parts.Count == 0 ? null : NumberWords.Join(parts);
    }

    /// <param name="timeline">Null while it loads.</param>
    public static IReadOnlyList<OverviewTopic> Topics(FoodRequest request, IReadOnlyDictionary<string, int>? stock, bool evidence, string? entryNumber,
        IReadOnlyList<TimelineEntry>? timeline, IReadOnlyList<SectionLink> links)
    {
        SectionLink? Way(string slug, string name) => links.FirstOrDefault(l => l.Slug == slug) is { } link ? link with { Name = name } : null;
        var picture = Picture(request);
        // the shelf loses what goes out
        var shelf = Shelf(request, stock);
        return
        [
            new(Positions, "Positionen", Lines(request, stock), "Die Anforderung ist leer.", shelf.Count > 0 ? MoneyScenes.Issued(shelf) : picture, Way(Request, "Ganze Anforderung"),
                Lead: Overrun(request.OverrunFood, request.OverrunDrink) is { } over ? $"Über dem Wochenlimit: {over}." : null),
            OverviewTopics.Happened(timeline is null ? null : RecordEntries.Recent(timeline), "Noch nichts passiert.", picture, Way(History, "Ganzer Zeitstrahl")),
            new(OverviewTopics.Profile, "Eckdaten", OverviewTopics.Lines(Sums(request).Concat(Course(request, evidence, entryNumber)).Where(f => f.Value is not null)).ToList(),
                string.Empty, picture),
        ];
    }

    // ---------- the decision ----------

    public static IReadOnlyList<DecisionLine> Asked(FoodRequest request)
        => request.Lines.Select(l => new DecisionLine(l.Id, l.ItemName, FoodKindDisplay.Name(l.Kind), l.Quantity)).ToList();

    /// <summary>How far a number goes beyond what is left; only a kind really granted can.</summary>
    public static int Over(int asked, int remaining) => asked > 0 ? Math.Max(0, asked - remaining) : 0;

    /// <summary>What the chosen quantities use of the week.</summary>
    public static DecisionVerdict Judge(FoodRequest request, FoodLimitStatus limit, IReadOnlyDictionary<string, int> quantities)
    {
        int Sum(FoodKind kind) => request.Lines.Where(l => l.Kind == kind).Sum(l => quantities.GetValueOrDefault(l.Id));
        var (food, drink) = (Sum(FoodKind.Food), Sum(FoodKind.Drink));
        if (food + drink <= 0)
        {
            return new("Es ist nichts genehmigt. Dann lehne die Anforderung ab.", false, true);
        }
        var name = string.IsNullOrWhiteSpace(limit.Codename) ? "Unbekannt" : limit.Codename;
        var (overFood, overDrink) = (Over(food, limit.FoodRemaining), Over(drink, limit.DrinkRemaining));
        return Overrun(overFood, overDrink) is { } over
            ? new($"{NumberWords.Start(Pieces(food, drink))}, das ist mehr, als {name} noch hat: {over} zu viel.", true, false)
            : new($"{NumberWords.Start(Pieces(food, drink))}. Danach bleiben {name} {limit.FoodRemaining - food} Essen und {limit.DrinkRemaining - drink} Trinken.", false, false);
    }

    // ---------- a new request ----------

    /// <summary>What a basket uses of the week, while it is filled.</summary>
    public static string Basket(int food, int drink, FoodLimitStatus limit)
    {
        if (food + drink == 0)
        {
            return StandingLimit(limit);
        }
        return Overrun(Over(food, limit.FoodRemaining), Over(drink, limit.DrinkRemaining)) is { } over
            ? $"Das ist mehr, als dir diese Woche bleibt: {over} zu viel. Du kannst es anfordern, die Führung muss die Überschreitung dann begründen."
            : $"Danach bleiben dir diese Woche {limit.FoodRemaining - food} Essen und {limit.DrinkRemaining - drink} Trinken.";
    }

    /// <summary>What is left of the week.</summary>
    public static string StandingLimit(FoodLimitStatus limit)
        => $"Bis Sonntag stehen dir noch {Math.Max(0, limit.FoodRemaining)} von {limit.FoodLimit} Essen und {Math.Max(0, limit.DrinkRemaining)} von {limit.DrinkLimit} Getränken zu.";

    /// <summary>The apple and the glass, emptied further by the basket.</summary>
    public static Scene Larder(FoodLimitStatus limit, int food = 0, int drink = 0)
        => MoneyScenes.Larder([new("Essen", limit.FoodRemaining - food, limit.FoodLimit, false), new("Trinken", limit.DrinkRemaining - drink, limit.DrinkLimit, true)]);
}

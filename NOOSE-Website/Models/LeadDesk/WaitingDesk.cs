using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Requests;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Warrants;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.LeadDesk;

/// <summary>The approvals as a queue: who waits, since when and for what. Holds only what the services returned.</summary>
public static class WaitingDesk
{
    private static readonly IReadOnlyDictionary<WaitingKind, (string Slug, string Title)> Kinds = new Dictionary<WaitingKind, (string, string)>
    {
        [WaitingKind.Account] = ("konto", "Neue Konten"),
        [WaitingKind.NameChange] = ("name", "Neue Namen"),
        [WaitingKind.Picture] = ("bild", "Profilbilder"),
        [WaitingKind.Promotion] = ("befoerderung", "Beförderungen"),
        [WaitingKind.Taskforce] = ("taskforce", "Taskforces"),
        [WaitingKind.Warrant] = ("anordnung", "Anordnungen"),
        [WaitingKind.Upgrade] = ("hochstufung", "Hochstufungen"),
        [WaitingKind.Publication] = ("veroeffentlichung", "Ausschreibungen"),
        [WaitingKind.Bounty] = ("kopfgeld", "Kopfgeld"),
        [WaitingKind.PartnerShare] = ("partner", "Partner-Freigaben"),
        [WaitingKind.PartnerInquiry] = ("anfrage", "Partner fragen"),
    };

    public static string Slug(WaitingKind kind) => Kinds[kind].Slug;

    public static string Title(WaitingKind kind) => Kinds[kind].Title;

    /// <summary>Name of an account, its Discord name before the release.</summary>
    public static string Name(Agent agent)
        => !string.IsNullOrWhiteSpace(agent.Codename) ? agent.Codename
            : !string.IsNullOrWhiteSpace(agent.DiscordUsername) ? agent.DiscordUsername : "Neuer Agent";

    /// <summary>The queue: the kind whose request waits longest first, inside a kind the oldest first.</summary>
    public static IReadOnlyList<WaitingItem> Build(WaitingStock stock, ClaimsPrincipal user, DateTime nowUtc)
    {
        var standing = PromotionStanding.Of(user);
        var realNames = RealNameScope.For(user);
        var closed = user.MayWrite() ? null : "Du liest hier nur mit.";
        IEnumerable<WaitingItem> items =
        [
            .. stock.Accounts.Select(Account),
            .. stock.NameChanges.Select(a => NameChange(a, realNames)),
            .. stock.Pictures.Select(Picture),
            .. stock.Promotions.Select(p => Promotion(p, stock, user, standing)),
            .. stock.Taskforces.Select(Taskforce),
            .. stock.Warrants.Select(Warrant),
            .. stock.Upgrades.Select(Upgrade),
            .. stock.Publications.Select(Publication),
            .. stock.Bounties.Select(Bounty),
            .. stock.PartnerShares.Select(r => PartnerShare(r, stock.Agents, nowUtc)),
            .. stock.Inquiries.Select(Inquiry),
        ];
        return items.Select(i => closed is null ? i : i with { Closed = closed })
            .GroupBy(i => i.Kind)
            .Select(g => g.OrderBy(i => i.Since ?? nowUtc).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList())
            .OrderBy(g => g[0].Since ?? nowUtc).ThenBy(g => g[0].Kind)
            .SelectMany(g => g)
            .ToList();
    }

    /// <summary>The queue in its order under one heading per kind.</summary>
    public static IReadOnlyList<(string Title, IReadOnlyList<WaitingItem> Items)> Groups(IReadOnlyList<WaitingItem> items)
        => items.GroupBy(i => i.Kind).Select(g => (Title(g.Key), (IReadOnlyList<WaitingItem>)g.ToList())).ToList();

    /// <summary>Place of the open one: by its key, else the one that moved up after a decision.</summary>
    public static int Place(IReadOnlyList<WaitingItem> items, string? key, int last = 0)
    {
        var at = items.ToList().FindIndex(i => i.Key == key);
        return at >= 0 ? at : Math.Clamp(last, 0, Math.Max(0, items.Count - 1));
    }

    /// <summary>How many wait and who waits longest.</summary>
    public static string Sentence(IReadOnlyList<WaitingItem> items, DateTime nowUtc)
    {
        if (items.Count == 0)
        {
            return "Alles entschieden, niemand wartet.";
        }
        var longest = items.Where(i => i.Since is not null).MinBy(i => i.Since);
        var since = longest?.Since is { } start ? ListWording.Since(start, nowUtc) : null;
        if (items.Count == 1)
        {
            return since is null ? "Einer wartet." : $"Einer wartet, {since}.";
        }
        var many = $"{NumberWords.Start(NumberWords.Of(items.Count))} warten";
        return since is null ? $"{many}." : $"{many}, am längsten {longest!.Name}, {since}.";
    }

    /// <summary>Who asked and since when.</summary>
    public static string Filed(WaitingItem item, DateTime nowUtc)
    {
        var since = item.Since is { } start ? ListWording.Since(start, nowUtc) : null;
        return (item.By, since) switch
        {
            ({ } by, { } time) => $"{by} wartet {time}.",
            ({ } by, null) => $"{by} wartet.",
            (null, { } time) => $"Wartet {time}.",
            _ => "Wartet.",
        };
    }

    // ---------- people ----------

    private static WaitingItem Account(Agent agent) => new(WaitingKind.Account, agent.Id, Name(agent), agent.RegisteredAt,
        "Hat sich angemeldet und möchte herein.",
        "Beim Freischalten vergibst du einen Dienstgrad oder eine Partnerbehörde. Der Zugang öffnet sich mit der nächsten Anmeldung.",
        Scenes.Scenes.Figure("tuer"))
    {
        Yes = "Freischalten",
        Facts = Filled(("Discord", agent.DiscordUsername ?? agent.DiscordId), ("Angemeldet", MonthWords.Moment(agent.RegisteredAt))),
    };

    /// <summary>The fields someone wants changed, before and after.</summary>
    public static IReadOnlyList<(string Label, string Before, string After)> Changes(Agent agent, RealNameScope realNames)
    {
        var changes = new List<(string, string, string)>();
        void Check(string label, string? before, string? after, bool open = true)
        {
            if (!string.Equals(before ?? string.Empty, after ?? string.Empty, StringComparison.Ordinal))
            {
                changes.Add((label, open ? Shown(before) : "verdeckt", open ? Shown(after) : "verdeckt"));
            }
        }
        Check("Codename", agent.Codename, agent.PendingCodename);
        Check("Klarname", agent.RealName, agent.PendingRealName, realNames.MaySee(agent));
        Check("Dienstnummer", agent.BadgeNumber, agent.PendingBadgeNumber);
        return changes;
    }

    private static string Shown(string? value) => string.IsNullOrWhiteSpace(value) ? "nichts" : value;

    private static WaitingItem NameChange(Agent agent, RealNameScope realNames)
    {
        var changes = Changes(agent, realNames);
        return new WaitingItem(WaitingKind.NameChange, agent.Id, Name(agent), agent.NameChangeRequestedAt,
            changes.Count == 1 ? $"Möchte einen anderen Eintrag: {changes[0].Label}." : "Möchte andere Stammdaten.",
            "Die neuen Angaben gelten sofort, der Agent sieht sie mit der nächsten Anmeldung.",
            StaffWords.Picture(agent))
        {
            Href = StaffPages.File(agent.Id),
            Facts = changes.Select(c => new FactView(c.Label, $"{c.After}, bisher {c.Before}")).ToList(),
        };
    }

    private static WaitingItem Picture(Agent agent) => new(WaitingKind.Picture, agent.Id, Name(agent), agent.AvatarRequestedAt,
        "Möchte dieses Profilbild.", "Genehmigt ist das Bild sofort überall zu sehen, abgelehnt wird es verworfen.",
        AgentAvatar.Url(agent.PendingAvatarFileName) is { } url
            ? Scenes.Scenes.Photo(url, Name(agent), "Beantragtes Profilbild") : Scenes.Scenes.Figure("frage"))
    {
        Href = StaffPages.File(agent.Id),
    };

    private static WaitingItem Promotion(AgentPromotionRequest request, WaitingStock stock, ClaimsPrincipal user, PromotionStanding standing)
    {
        var agent = stock.Agents.GetValueOrDefault(request.AgentId);
        var target = RankDisplay.Name(request.TargetRank);
        var down = PromotionRules.IsDemotion(agent?.Rank, request.TargetRank);
        // the coarse gate names another floor than the fine one
        var closed = !(user.MayWrite() && user.MayPromotionDecide()) ? "Darüber entscheidet erst ein Deputy Section Chief oder ein Admin."
            : !PromotionRules.MayDecide(standing, agent, request.TargetRank) ? "Darüber entscheidet erst ein Assistant Director." : null;
        return new WaitingItem(WaitingKind.Promotion, request.Id, StaffWords.Name(agent?.Codename ?? "Agent"), request.CreatedAt,
            down ? $"Soll auf {target} zurückgestuft werden." : $"Soll {target} werden.",
            "Der Dienstgrad gilt sofort, der Agent muss sich neu anmelden.",
            StaffScenes.Ladder(agent?.Rank, request.TargetRank))
        {
            By = request.RequesterName,
            Reason = request.Justification,
            Href = StaffPages.File(request.AgentId),
            Closed = closed,
            Hurdle = !down && stock.Locks.TryGetValue(request.AgentId, out var hurdle) ? $"Gesperrt: {hurdle}" : null,
            Facts = Filled(("Bisher", agent?.Rank is null ? null : StaffWords.Rank(agent)), ("Danach", target), ("Beantragt", MonthWords.Moment(request.CreatedAt))),
        };
    }

    // ---------- records ----------

    private static WaitingItem Taskforce(Taskforce taskforce) => new(WaitingKind.Taskforce, taskforce.Id, taskforce.Name, taskforce.CreatedAt,
        "Eine neue Taskforce soll anfangen.", "Genehmigt ist die Taskforce sofort aktiv.", Scenes.Scenes.Figure("gruppe"))
    {
        Href = $"/taskforces/{taskforce.Id}",
        Facts = Filled(("Aktenzeichen", taskforce.CaseNumber), ("Geltungsbereich", TaskforceScopeDisplay.Name(taskforce.Scope)),
            ("Beantragt", MonthWords.Moment(taskforce.CreatedAt)), ("Einstufung", taskforce.IsClassified ? "Verschlusssache" : null)),
    };

    private static WaitingItem Warrant(WarrantView view) => new(WaitingKind.Warrant, view.Warrant.Id, view.PersonName, view.Warrant.CreatedAt,
        $"{WarrantTypeDisplay.Name(view.Warrant.Type)}, es fehlt die Unterschrift.",
        "Mit der Unterschrift gilt das Papier für die gewählte Dauer. Die eigene Anordnung unterzeichnet jemand anderes.",
        Scenes.Scenes.Figure("unterschrift"))
    {
        By = view.Warrant.RequesterName,
        Reason = view.Warrant.Subject,
        Href = $"/anordnungen/{view.Warrant.Id}",
        Yes = "Unterzeichnen",
        Facts = Filled(("Anordnung", view.Warrant.CaseNumber), ("Beantragt", MonthWords.Moment(view.Warrant.CreatedAt))),
    };

    private static WaitingItem Upgrade(Request request) => new(WaitingKind.Upgrade, request.Id, request.TargetDesignation, request.CreatedAt,
        $"Soll als „{ClassificationDisplay.Name(request.TargetClassification)}“ gelten.",
        "Genehmigt wird die Akte sofort so eingestuft, und es steht in ihrem Verlauf.", Scenes.Scenes.Figure("schild"))
    {
        By = request.RequesterName,
        Reason = request.Justification,
        Href = SearchNavigation.For(request.TargetType, request.TargetId),
        Facts = Filled(("Beantragt", MonthWords.Moment(request.CreatedAt))),
    };

    private static WaitingItem Publication(PublicWantedRequestRow row) => new(WaitingKind.Publication, row.RequestId, row.DisplayName, row.CreatedAt,
        "Soll öffentlich gesucht werden.",
        "Genehmigt steht der Steckbrief sofort für alle im Netz. Das geht nur bei einer Akte mit der Freigabestufe „Offen“.",
        Scenes.Scenes.Figure("umschlag"))
    {
        By = row.RequesterName,
        Reason = row.Justification,
        Facts = Filled(("Akte", row.TargetDesignation), ("Beantragt", MonthWords.Moment(row.CreatedAt))),
    };

    private static WaitingItem Bounty(BountyRequestRow row) => new(WaitingKind.Bounty, row.RequestId, row.DisplayName, row.CreatedAt,
        $"{MoneyText.Of(row.Amount)} sollen auf diesen Kopf.",
        "Genehmigt zählt der Anteil zur Summe, die alle sehen. Abgelehnt wird er zurückgezogen.",
        MoneyScenes.Stacks([new CoinStack("Kopfgeld", row.Amount, row.Amount)]))
    {
        By = row.RequesterName,
        Reason = row.Justification,
        Facts = Filled(("Kasse", row.Account is { } account ? KassenKontoDisplay.Name(account) : null), ("Akte", row.TargetDesignation),
            ("Beantragt", MonthWords.Moment(row.CreatedAt))),
    };

    private static WaitingItem PartnerShare(Request request, IReadOnlyDictionary<string, Agent> agents, DateTime nowUtc)
    {
        var agency = request.FreigabeAgency is { } known ? PartnerAgencyDisplay.Name(known) : "Eine Partnerbehörde";
        var single = request.FreigabePartnerAgentId is { } id
            ? agents.TryGetValue(id, out var partner) ? StaffWords.Name(partner) : "ein einzelner Partner" : null;
        return new WaitingItem(WaitingKind.PartnerShare, request.Id, request.TargetDesignation, request.CreatedAt,
            single is null ? $"{agency} soll diese Akte lesen." : $"{NumberWords.Start(single)} von {agency} soll diese Akte lesen.",
            "Genehmigt ist die Freigabe sofort gesetzt.", Scenes.Scenes.Figure("schluessel"))
        {
            By = request.RequesterName,
            Reason = request.Justification,
            Href = SearchNavigation.For(request.TargetType, request.TargetId),
            Facts = Filled(("Umfang", request.FreigabeIncludesChildren ? "Ganze Akte" : "Nur die Akte selbst"),
                ("Gültig", PartnerShareExpiry.Describe(request.FreigabeValidUntil, nowUtc)), ("Beantragt", MonthWords.Moment(request.CreatedAt))),
        };
    }

    private static WaitingItem Inquiry(Request request) => new(WaitingKind.PartnerInquiry, request.Id, request.TargetDesignation, request.CreatedAt,
        $"{(request.FreigabeAgency is { } agency ? PartnerAgencyDisplay.Name(agency) : "Eine Partnerbehörde")} fragt nach dieser Akte.",
        "Zum Genehmigen wählst du die passende Akte aus. Sie wird freigegeben, und das Konto bekommt Bescheid.", Scenes.Scenes.Figure("lupe"))
    {
        By = request.RequesterName,
        Reason = request.Justification,
        Yes = "Akte wählen",
        Facts = Filled(("Gestellt", MonthWords.Moment(request.CreatedAt))),
    };

    private static List<FactView> Filled(params (string Label, string? Value)[] facts)
        => facts.Where(f => !string.IsNullOrWhiteSpace(f.Value)).Select(f => new FactView(f.Label, f.Value)).ToList();
}

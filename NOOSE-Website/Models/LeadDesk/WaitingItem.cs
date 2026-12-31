using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Requests;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.Warrants;

namespace NOOSE_Website.Models.LeadDesk;

/// <summary>What someone waits for.</summary>
public enum WaitingKind
{
    Account,
    NameChange,
    Picture,
    Promotion,
    Taskforce,
    Warrant,
    Upgrade,
    Publication,
    Bounty,
    PartnerShare,
    PartnerInquiry,
}

/// <summary>One person or request on the desk, in words.</summary>
/// <param name="Name">Who or what is decided on.</param>
/// <param name="Asks">What is asked for, one sentence.</param>
/// <param name="Effect">What a yes does.</param>
public sealed record WaitingItem(WaitingKind Kind, string Id, string Name, DateTime? Since, string Asks, string Effect, Scenes.Scene Scene)
{
    /// <summary>Stands in the address.</summary>
    public string Key => $"{WaitingDesk.Slug(Kind)}-{Id}";

    /// <summary>Who asked; null where the person asks for themselves.</summary>
    public string? By { get; init; }

    /// <summary>The reason as stored, with its mentions.</summary>
    public string? Reason { get; init; }

    /// <summary>The record it is about.</summary>
    public string? Href { get; init; }

    public IReadOnlyList<FactView> Facts { get; init; } = [];

    /// <summary>What stands in the way.</summary>
    public string? Hurdle { get; init; }

    public string Yes { get; init; } = "Genehmigen";

    /// <summary>Why this viewer cannot decide it; null when they can.</summary>
    public string? Closed { get; init; }
}

/// <summary>Everything the services gave this viewer to decide.</summary>
public sealed record WaitingStock
{
    public IReadOnlyList<Agent> Accounts { get; init; } = [];

    public IReadOnlyList<Agent> NameChanges { get; init; } = [];

    public IReadOnlyList<Agent> Pictures { get; init; } = [];

    public IReadOnlyList<AgentPromotionRequest> Promotions { get; init; } = [];

    /// <summary>Why a promotion is locked, by agent.</summary>
    public IReadOnlyDictionary<string, string> Locks { get; init; } = new Dictionary<string, string>();

    public IReadOnlyList<Taskforce> Taskforces { get; init; } = [];

    public IReadOnlyList<WarrantView> Warrants { get; init; } = [];

    public IReadOnlyList<Request> Upgrades { get; init; } = [];

    public IReadOnlyList<PublicWantedRequestRow> Publications { get; init; } = [];

    public IReadOnlyList<BountyRequestRow> Bounties { get; init; } = [];

    public IReadOnlyList<Request> PartnerShares { get; init; } = [];

    public IReadOnlyList<Request> Inquiries { get; init; } = [];

    /// <summary>The accounts by id, for names and current ranks.</summary>
    public IReadOnlyDictionary<string, Agent> Agents { get; init; } = new Dictionary<string, Agent>();
}

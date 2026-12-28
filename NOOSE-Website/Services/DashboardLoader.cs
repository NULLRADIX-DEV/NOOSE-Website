using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Models.Warrants;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Services;

/// <summary>Independent parts of the dashboard page.</summary>
public enum DashboardSection
{
    Metrics,
    Distributions,
    Chronicle,
    DueFollowups,
    UpdateNeed,
    FactionHazards,
    PeopleHazards,
    Sparklines,
    Inventory,
    Pulse,
    PartnerEntries,
    ToSign,
    MyInvestigations,
}

/// <summary>Per-section results; each section writes only its own fields.</summary>
public sealed class DashboardSnapshot(IReadOnlyList<DashboardSection>? expected = null)
{
    private const int Pending = 0;
    private const int Ready = 1;
    private const int Failed = 2;

    private readonly int[] _state = new int[Enum.GetValues<DashboardSection>().Length];
    private readonly DashboardSection[] _expected = expected?.ToArray() ?? [];

    private DashboardMetrics? _metrics;
    private DashboardDistributions? _distributions;
    private IReadOnlyList<ChronikEvent>? _chronicle;
    private List<FollowupDashboardItem>? _dueFollowups;
    private List<DashboardStaleRecord>? _updateNeed;
    private List<DashboardFactionHazard>? _factionHazards;
    private List<DashboardFactionHazard>? _peopleHazards;
    private IReadOnlyDictionary<string, IReadOnlyList<int>>? _factionTrends;
    private IReadOnlyDictionary<string, IReadOnlyList<int>>? _peopleTrends;
    private IReadOnlyList<InventoryCell>? _inventory;
    private DashboardPulse? _pulse;
    private IReadOnlyList<NavEntry>? _partnerEntries;
    private List<WarrantView>? _toSign;
    private List<InvestigationListItem>? _myInvestigations;
    private int _mayShares;

    public DashboardMetrics? Metrics { get => Volatile.Read(ref _metrics); internal set => Volatile.Write(ref _metrics, value); }
    public DashboardDistributions? Distributions { get => Volatile.Read(ref _distributions); internal set => Volatile.Write(ref _distributions, value); }
    public IReadOnlyList<ChronikEvent>? Chronicle { get => Volatile.Read(ref _chronicle); internal set => Volatile.Write(ref _chronicle, value); }
    public List<FollowupDashboardItem>? DueFollowups { get => Volatile.Read(ref _dueFollowups); internal set => Volatile.Write(ref _dueFollowups, value); }
    public List<DashboardStaleRecord>? UpdateNeed { get => Volatile.Read(ref _updateNeed); internal set => Volatile.Write(ref _updateNeed, value); }
    public List<DashboardFactionHazard>? FactionHazards { get => Volatile.Read(ref _factionHazards); internal set => Volatile.Write(ref _factionHazards, value); }
    public List<DashboardFactionHazard>? PeopleHazards { get => Volatile.Read(ref _peopleHazards); internal set => Volatile.Write(ref _peopleHazards, value); }
    public IReadOnlyDictionary<string, IReadOnlyList<int>>? FactionTrends { get => Volatile.Read(ref _factionTrends); internal set => Volatile.Write(ref _factionTrends, value); }
    public IReadOnlyDictionary<string, IReadOnlyList<int>>? PeopleTrends { get => Volatile.Read(ref _peopleTrends); internal set => Volatile.Write(ref _peopleTrends, value); }
    public IReadOnlyList<InventoryCell>? Inventory { get => Volatile.Read(ref _inventory); internal set => Volatile.Write(ref _inventory, value); }
    public DashboardPulse? Pulse { get => Volatile.Read(ref _pulse); internal set => Volatile.Write(ref _pulse, value); }
    public IReadOnlyList<NavEntry>? PartnerEntries { get => Volatile.Read(ref _partnerEntries); internal set => Volatile.Write(ref _partnerEntries, value); }
    public List<WarrantView>? ToSign { get => Volatile.Read(ref _toSign); internal set => Volatile.Write(ref _toSign, value); }
    public List<InvestigationListItem>? MyInvestigations { get => Volatile.Read(ref _myInvestigations); internal set => Volatile.Write(ref _myInvestigations, value); }

    /// <summary>Whether the viewer passes the page policy that gates the shares link.</summary>
    public bool MayShares { get => Volatile.Read(ref _mayShares) == 1; internal set => Volatile.Write(ref _mayShares, value ? 1 : 0); }

    public bool IsFailed(DashboardSection section) => Volatile.Read(ref _state[(int)section]) == Failed;

    /// <summary>True once every section of the audience is ready or failed.</summary>
    public bool IsComplete => _expected.Length > 0 && _expected.All(s => Volatile.Read(ref _state[(int)s]) != Pending);

    internal void Mark(DashboardSection section, bool failed) => Volatile.Write(ref _state[(int)section], failed ? Failed : Ready);
}

/// <summary>Runs the dashboard queries side by side.</summary>
public sealed class DashboardLoader(
    IDashboardService dashboard,
    IGlobalChronikService chronik,
    IFollowupService followups,
    IThreatTrendService trends,
    IAuthorizationService authorization,
    IPartnerVisibilityPolicyService partnerPolicy,
    IPartnerAgencyProfileService partnerProfiles,
    IInvestigationService investigations,
    IWarrantService warrants,
    ILogger<DashboardLoader> logger,
    DbFanOutGate gate)
{
    private const int ChronicleCount = 20;

    private readonly DbFanOutGate _gate = gate;

    private static readonly DashboardSection[] _internalSections =
    [
        DashboardSection.Metrics, DashboardSection.Distributions, DashboardSection.Chronicle, DashboardSection.DueFollowups,
        DashboardSection.UpdateNeed, DashboardSection.FactionHazards, DashboardSection.PeopleHazards, DashboardSection.Sparklines,
        DashboardSection.Inventory, DashboardSection.Pulse,
    ];

    private static readonly DashboardSection[] _partnerSections =
        [DashboardSection.PartnerEntries, DashboardSection.ToSign, DashboardSection.MyInvestigations];

    private volatile DashboardSnapshot _snapshot = new();

    public DashboardSnapshot Snapshot => _snapshot;

    /// <summary>Raised after a section is ready or failed; may come from any thread.</summary>
    public event Action<DashboardSection>? SectionReady;

    /// <summary>Forgets an earlier load.</summary>
    public void Reset() => _snapshot = new DashboardSnapshot();

    /// <summary>Starts every section at once.</summary>
    public Task LoadAsync(ClaimsPrincipal user, CancellationToken ct)
        => user.IsPartner() ? LoadPartnerAsync(user, ct) : LoadInternalAsync(user, ct);

    private async Task LoadInternalAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var snapshot = _snapshot = new DashboardSnapshot(_internalSections);
        var scope = ViewerScope.From(user);
        // shared personal counts
        var personal = Task.Run(() => dashboard.GetPersonalRequestCountsAsync(scope, ct));

        var metrics = Run(snapshot, DashboardSection.Metrics, async () =>
        {
            // page gate
            var share = authorization.AuthorizeAsync(user, Policies.HighestClassificationPage);
            var figures = dashboard.GetMetricsAsync(scope, personal, ct);
            await Settle(share, figures);
            ct.ThrowIfCancellationRequested();
            snapshot.MayShares = (await share).Succeeded;
            snapshot.Metrics = await figures;
        }, ct);
        var distributions = Run(snapshot, DashboardSection.Distributions,
            async () => snapshot.Distributions = await dashboard.GetDistributionsAsync(scope, personal, ct), ct);
        var chronicle = Run(snapshot, DashboardSection.Chronicle,
            async () => snapshot.Chronicle = await chronik.GetRecentAsync(ChronicleCount, user, ct), ct);
        var due = Run(snapshot, DashboardSection.DueFollowups,
            async () => snapshot.DueFollowups = await Leaf(() => followups.GetMineUntilAsync(user, FollowupPlanRules.EndOfToday(DateTime.UtcNow), ct), ct), ct);
        var updateNeed = Run(snapshot, DashboardSection.UpdateNeed,
            async () => snapshot.UpdateNeed = await dashboard.GetUpdateNeedAsync(scope, cancellationToken: ct), ct);
        var factions = Run(snapshot, DashboardSection.FactionHazards,
            async () => snapshot.FactionHazards = await dashboard.GetFactionsByHazardAsync(scope, ct), ct);
        var people = Run(snapshot, DashboardSection.PeopleHazards,
            async () => snapshot.PeopleHazards = await dashboard.GetPeopleByHazardAsync(scope, ct), ct);
        var inventory = Run(snapshot, DashboardSection.Inventory,
            async () => snapshot.Inventory = await dashboard.GetInventoryAsync(scope, ct), ct);
        var pulse = Run(snapshot, DashboardSection.Pulse,
            async () => snapshot.Pulse = await dashboard.GetPulseAsync(scope, ct), ct);
        var sparklines = Run(snapshot, DashboardSection.Sparklines, async () =>
        {
            // follow visible rows
            await Task.WhenAll(factions, people);
            ct.ThrowIfCancellationRequested();
            var factionRows = snapshot.FactionHazards;
            var peopleRows = snapshot.PeopleHazards;
            if (factionRows is null && peopleRows is null)
            {
                throw new InvalidOperationException("Hazard lists unavailable.");
            }
            // whichever list loaded
            var factionTrends = factionRows is null ? null
                : Leaf(() => trends.GetSparklinesAsync(nameof(Faction), factionRows.Select(f => f.Id).ToList(), cancellationToken: ct), ct);
            var peopleTrends = peopleRows is null ? null
                : Leaf(() => trends.GetSparklinesAsync(nameof(Person), peopleRows.Select(p => p.Id).ToList(), cancellationToken: ct), ct);
            await Task.WhenAll(new Task?[] { factionTrends, peopleTrends }.OfType<Task>());
            snapshot.FactionTrends = factionTrends is null ? null : await factionTrends;
            snapshot.PeopleTrends = peopleTrends is null ? null : await peopleTrends;
        }, ct);

        await Task.WhenAll(metrics, distributions, chronicle, due, updateNeed, factions, people, sparklines,
            inventory, pulse);
    }

    private async Task LoadPartnerAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var snapshot = _snapshot = new DashboardSnapshot(_partnerSections);

        var entries = Run(snapshot, DashboardSection.PartnerEntries, async () =>
        {
            var allowed = Leaf(() => partnerPolicy.GetAllowedTypesAsync(user, ct), ct);
            var features = Leaf(() => partnerProfiles.GetFeaturesAsync(user, ct), ct);
            await Task.WhenAll(allowed, features);
            snapshot.PartnerEntries = NavCatalog.PartnerRecordEntries(await allowed, await features);
        }, ct);
        var toSign = Run(snapshot, DashboardSection.ToSign,
            async () => snapshot.ToSign = await Leaf(() => warrants.GetToSignAsync(user, ct), ct), ct);
        var mine = Run(snapshot, DashboardSection.MyInvestigations, async () =>
            snapshot.MyInvestigations = (await Leaf(() => investigations.GetListAsync(user, cancellationToken: ct), ct))
                .Where(i => InvestigationDisplay.IsOpen(i.Status)).ToList(), ct);

        await Task.WhenAll(entries, toSign, mine);
    }

    // outcomes read afterwards
    private static async Task Settle(params Task[] tasks)
    {
        try
        {
            await Task.WhenAll(tasks);
        }
        catch { /* best effort */ }
    }

    // ungated services
    private Task<T> Leaf<T>(Func<Task<T>> query, CancellationToken ct) => _gate.RunAsync(query, ct);

    // never throws
    private Task Run(DashboardSnapshot snapshot, DashboardSection section, Func<Task> work, CancellationToken ct)
        => Task.Run(async () =>
        {
            try
            {
                await work();
                snapshot.Mark(section, failed: false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Dashboard section {Section} failed", section);
                snapshot.Mark(section, failed: true);
            }
            Raise(section);
        }, CancellationToken.None);

    private void Raise(DashboardSection section)
    {
        try
        {
            SectionReady?.Invoke(section);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Dashboard listener for {Section} failed", section);
        }
    }
}

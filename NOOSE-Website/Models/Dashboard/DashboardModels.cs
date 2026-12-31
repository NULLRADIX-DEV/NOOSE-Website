using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Models.Dashboard;

/// <summary>Record kind shown on the dashboard; drives icon, label and link.</summary>
public enum DashboardRecordType
{
    Person,
    Faction,
    PersonGroup,
    Party,
    Operation,
    Taskforce,
    Case,
    DrugRoute,
}

/// <summary>Dashboard metric tiles; counts are classification-filtered per calling agent.</summary>
public record DashboardMetrics(
    int People,
    int FactionsAndGroups,
    int Operations,
    int OpenCases,
    int OpenRequests,
    int Classified,
    int StaleRecords);

/// <summary>A record due for update; classification/trash-filtered per caller.</summary>
public record DashboardStaleRecord(
    DashboardRecordType Type,
    string Name,
    string CaseNumber,
    string Href,
    RecencyLevel Level,
    DateTime ReferenceUtc);

/// <summary>A faction with its hazard level; classification/trash-filtered, sorted by hazard desc.</summary>
/// <param name="Id">Record id, so a caller can ask for the score history of exactly these rows.</param>
/// <param name="Score">Threat score behind the level; null while unrated.</param>
public record DashboardFactionHazard(
    string Id,
    string Name,
    string CaseNumber,
    string Href,
    HazardLevel Level,
    int? Score = null);

/// <summary>The viewer's own open taskforce requests and promotions; always live.</summary>
public record PersonalRequestCounts(int Taskforces, int Promotions);

/// <summary>One segment of a dashboard distribution: a category and its count.</summary>
public record DistributionSegment(string Designation, int Count);

/// <summary>The four dashboard distribution charts; classification-filtered, deterministic segment order for stable colours.</summary>
public record DashboardDistributions(
    IReadOnlyList<DistributionSegment> CasesByClassification,
    IReadOnlyList<DistributionSegment> MeasureOutcomes,
    IReadOnlyList<DistributionSegment> FactionsByHazard,
    IReadOnlyList<DistributionSegment> OpenRequestsByKind);

/// <summary>How many visible records share one combination of traits.</summary>
/// <param name="Done">A completed or archived case; false for every other type.</param>
/// <param name="Classification">Null for taskforces.</param>
/// <param name="Hazard">Only people and factions have one.</param>
/// <param name="Restricted">Above FAP or under lock; null for a viewer without leadership rights.</param>
public sealed record InventoryCell(DashboardRecordType Type, bool Done, Classification? Classification, HazardLevel? Hazard,
    RecencyLevel Recency, bool? Restricted, int Count);

/// <summary>Changes per local day over the last thirty days.</summary>
/// <param name="OwnOnly">Counts only the viewer's own entries.</param>
/// <param name="Days">Thirty days, oldest first, zeros filled.</param>
public sealed record DashboardPulse(bool OwnOnly, IReadOnlyList<ChartDay> Days);

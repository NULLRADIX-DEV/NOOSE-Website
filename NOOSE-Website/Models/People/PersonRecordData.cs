using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Models.Abductions;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Informants;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Models.Warrants;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.People;

/// <summary>What a person page has loaded beside the record itself; null is still loading or never asked.</summary>
public sealed class PersonRecordData
{
    public IReadOnlyList<UrgentView>? Urgent { get; set; }
    public IReadOnlyList<RelationDisplay>? Relations { get; set; }
    public IReadOnlyList<LinkDisplay>? Links { get; set; }
    public IReadOnlyList<TimelineEntry>? Timeline { get; set; }

    /// <summary>False while <see cref="Timeline"/> holds only the newest entries.</summary>
    public bool TimelineComplete { get; set; }
    public IReadOnlyList<PersonDocDisplay>? Docs { get; set; }
    public IReadOnlyList<ObservationDisplay>? Observations { get; set; }
    public IReadOnlyList<Comment>? Comments { get; set; }
    public IReadOnlyList<EvidenceEntryDisplay>? Evidence { get; set; }
    public IReadOnlyList<WarrantView>? Warrants { get; set; }
    public IReadOnlyList<DrugRoute>? Routes { get; set; }
    // read for the counts and the search only
    public IReadOnlyList<AbductionDisplay>? Abductions { get; set; }
    public IReadOnlyList<TipHistoryRow>? Tips { get; set; }
    public IReadOnlyList<InvestigationListItem>? Investigations { get; set; }
    public IReadOnlyList<FollowupItem>? Followups { get; set; }
    public IReadOnlyList<Source>? Sources { get; set; }
    public PersonKeepers? Keepers { get; set; }
    public InformantPersonMarker? Informant { get; set; }
    public RecencyLevel? Recency { get; set; }

    /// <summary>Loads that did not work out, by their key.</summary>
    public HashSet<string> Failed { get; } = new(StringComparer.Ordinal);
}

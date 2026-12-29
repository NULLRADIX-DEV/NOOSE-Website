using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Organisations.Nr;

/// <summary>What one section of an organisation record gets from the frame.</summary>
public sealed record OrgSectionArgs<TRecord>(SectionLink Link, TRecord Record, OrgPicture Picture,
    IReadOnlyList<SectionLink> Links, OrgRecordData Data, ClaimsPrincipal User, bool IsPartner, bool MayInline,
    RenderFragment Notices)
{
    /// <summary>Reloads the record.</summary>
    public required Func<Task> Changed { get; init; }

    public required Func<Task> MembersChanged { get; init; }

    public required Func<string, Task> ListChanged { get; init; }

    public required Func<Task> LeadChanged { get; init; }

    /// <summary>Loads one part again; of two runs with one key the newest wins.</summary>
    public required Func<string, RecordPart, Task> RunLatest { get; init; }
}

/// <summary>What the record frame asks a faction, person group or party page.</summary>
public interface IOrgRecordKind<TRecord> where TRecord : class, IClassifiableRecord
{
    string EntityType { get; }

    /// <summary>"Fraktion", "Personengruppe" or "Partei".</summary>
    string Noun { get; }

    /// <summary>The noun as sentences use it.</summary>
    string ShortNoun { get; }

    string ListAddress { get; }

    IReadOnlyList<SectionDefinition<OrgSectionContext>> Sections { get; }

    /// <summary>Sections the search inside the record never reads.</summary>
    IReadOnlyList<string> NeverSearched { get; }

    /// <summary>Whether partners load the header state.</summary>
    bool HeaderForPartners { get; }

    /// <summary>Whether an abduction can compromise the record.</summary>
    bool Compromisable { get; }

    bool BodyLoaded { get; }

    OrgRecordData NewData();

    /// <summary>Forgets what belongs to the record shown before.</summary>
    void Reset();

    /// <summary>A reload of the same record starts.</summary>
    void Reloading();

    /// <summary>Loads only this record type has, the body among them.</summary>
    IEnumerable<RecordPart> Parts(string id, ViewerScope scope);

    IEnumerable<RecordPart> ReloadParts(string id, ViewerScope scope);

    /// <summary>Loads what must stand with the head; the result applies it.</summary>
    Task<Action> BeforeShownAsync(string id, bool partner, CancellationToken cancellationToken);

    Task<TRecord?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken);

    OrgHead Head(TRecord record);

    OrgPicture Picture(TRecord record, IReadOnlyList<SectionLink> links, OrgRecordData data, bool partner);

    OrgHeadFacts Facts(TRecord record, OrgPicture picture, OrgRecordData data, IReadOnlyList<NamedAgent> leads, bool partner);

    Dictionary<string, int> Counts(OrgPicture picture, OrgRecordData data, IReadOnlyList<ClassificationHistory>? history,
        IReadOnlyList<SectionLink> links);

    IReadOnlyList<SectionEntries> SearchSections(OrgPicture picture, OrgRecordData data,
        IReadOnlyList<ClassificationHistory>? history, IReadOnlyList<Data.Entities.Common.Tag> tags,
        IReadOnlyList<SectionLink> links);

    Task<List<OrgMember>> GetMembersAsync(string id, ViewerScope scope, CancellationToken cancellationToken);

    Task<List<OrgAgent>> GetAgentsAsync(string id, CancellationToken cancellationToken);

    /// <summary>The investigation leads.</summary>
    Task<List<NamedAgent>> GetLeadsAsync(string id, ViewerScope scope, CancellationToken cancellationToken);

    Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope,
        CancellationToken cancellationToken);

    Task ClassificationSetAsync(string id, Classification value, string? justification, ClaimsPrincipal actor);

    /// <summary>Asks for a new level and saves it; false when nothing changed.</summary>
    Task<bool> EditClearanceAsync(string id, DocumentClassification shown, ClaimsPrincipal actor);

    Task ArchiveAsync(string id, string? reason, ClaimsPrincipal actor);

    Task UnarchiveAsync(string id, ClaimsPrincipal actor);

    Task DeleteAsync(string id, string reason, ClaimsPrincipal actor);

    Task AgentAllocateAsync(string id, string agentId, bool asLead, ClaimsPrincipal actor);

    Task LeadSetAsync(string allocationId, bool lead, ClaimsPrincipal actor);

    Task AgentRemoveAsync(string allocationId, ClaimsPrincipal actor);

    /// <summary>Entity name of a photo, for the single partner release.</summary>
    string PhotoType { get; }

    long MaxPhotoBytes { get; }

    bool IsAllowedPhoto(string contentType);

    Task PhotoAddAsync(string id, Stream content, string name, string contentType, long size, ClaimsPrincipal actor);

    Task TitleSetAsync(string photoId, ClaimsPrincipal actor);

    Task PhotoRemoveAsync(string photoId, ClaimsPrincipal actor);

    Task RefreshPhotosAsync(TRecord record);

    /// <summary>Sentences above the shared ones.</summary>
    RenderFragment? OwnNotices(TRecord record);

    /// <summary>The section only this record type draws; null for a shared one.</summary>
    RenderFragment? Section(OrgSectionArgs<TRecord> args);
}

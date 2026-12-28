using NOOSE_Website.Components.Common.Nr;
using System.Security.Claims;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Organisations.Nr;

/// <summary>Where a person group or a party record comes from and goes to; the rest is the same for both.</summary>
public abstract class PlainOrgSource<TRecord, TField>
    where TRecord : class, IClassifiableRecord
    where TField : struct, Enum
{
    public abstract string EntityType { get; }

    public abstract string Noun { get; }

    public abstract string ShortNoun { get; }

    public abstract string ListAddress { get; }

    public abstract IReadOnlyList<SectionDefinition<OrgSectionContext>> Sections { get; }

    /// <summary>Whether partners load the header state.</summary>
    public abstract bool HeaderForPartners { get; }

    public abstract bool Compromisable { get; }

    public abstract string PhotoType { get; }

    public abstract long MaxPhotoBytes { get; }

    public abstract bool IsAllowedPhoto(string contentType);

    /// <summary>First part of the draft keys of the long texts.</summary>
    public abstract string DraftPrefix { get; }

    public abstract TField SecrecyField { get; }

    /// <summary>Catalog of member roles; null offers none.</summary>
    public virtual SuggestionType? Roles => null;

    /// <summary>Line under the role field of the member sheet.</summary>
    public abstract string RoleExample { get; }

    public abstract Task<TRecord?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken);

    public abstract OrgHead Head(TRecord record);

    public abstract DateTime CreatedAt(TRecord record);

    public abstract DateTime? ModifiedAt(TRecord record);

    public abstract Task<OrgTexts> GetTextsAsync(string id, ViewerScope scope, CancellationToken cancellationToken);

    public abstract OrgPicture Picture(TRecord record, OrgTexts? texts, IReadOnlyList<SectionLink> links, bool partner, int? listed);

    /// <summary>The short values of "Stammdaten".</summary>
    public abstract IReadOnlyList<DetailRow<TField>> Rows(TRecord record, OrgPicture picture, bool mayInline);

    public abstract IReadOnlyList<DetailText<TField>> Texts(OrgPicture picture);

    public abstract string FieldLabel(TField field);

    /// <summary>The stored value of a field in its canonical form.</summary>
    public abstract string? Of(TRecord record, OrgTexts? texts, TField field);

    public abstract Task<FieldPatchResult<TField>> PatchAsync(string id, FieldPatch<TField> patch, string? secrecyReason,
        ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds);

    public abstract Task<List<OrgMember>> GetMembersAsync(string id, ViewerScope scope, CancellationToken cancellationToken);

    public abstract Task MemberAddAsync(string id, OrgMemberInput input, ClaimsPrincipal actor);

    public abstract Task MemberChangeAsync(string memberId, string? role, bool lead, ClaimsPrincipal actor);

    public abstract Task MemberRemoveAsync(string memberId, ClaimsPrincipal actor);

    public abstract Task<List<OrgAgent>> GetAgentsAsync(string id, CancellationToken cancellationToken);

    public abstract Task<List<NamedAgent>> GetLeadsAsync(string id, ViewerScope scope, CancellationToken cancellationToken);

    public abstract Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope,
        CancellationToken cancellationToken);

    public abstract Task ClassificationSetAsync(string id, Classification value, string? justification, ClaimsPrincipal actor);

    public abstract Task ArchiveAsync(string id, string? reason, ClaimsPrincipal actor);

    public abstract Task UnarchiveAsync(string id, ClaimsPrincipal actor);

    public abstract Task DeleteAsync(string id, string reason, ClaimsPrincipal actor);

    public abstract Task AgentAllocateAsync(string id, string agentId, bool asLead, ClaimsPrincipal actor);

    public abstract Task LeadSetAsync(string allocationId, bool lead, ClaimsPrincipal actor);

    public abstract Task AgentRemoveAsync(string allocationId, ClaimsPrincipal actor);

    public abstract Task PhotoAddAsync(string id, Stream content, string name, string contentType, long size, ClaimsPrincipal actor);

    public abstract Task TitleSetAsync(string photoId, ClaimsPrincipal actor);

    public abstract Task PhotoRemoveAsync(string photoId, ClaimsPrincipal actor);

    public abstract Task RefreshPhotosAsync(TRecord record);
}

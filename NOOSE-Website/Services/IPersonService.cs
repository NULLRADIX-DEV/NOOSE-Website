using System.Security.Claims;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Services;

/// <summary>Business logic for person records: list/detail, CRUD with profile children, classification, photos, history.</summary>
public interface IPersonService
{
    Task<List<Person>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default);
    /// <summary>One page of the people list, filtered and sorted in the database.</summary>
    Task<ListPage<PersonListRow>> GetPageAsync(PersonListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Every row of the filtered people list in page order.</summary>
    Task<IReadOnlyList<PersonListRow>> GetExportAsync(PersonListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    Task<Person?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Light person head without long text and heavy lists; null if hidden.</summary>
    Task<Person?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Description, vehicles, weapons and locations; null if not visible.</summary>
    Task<PersonProfile?> GetProfileAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Threat breakdown JSON, redacted for partners; null if not visible.</summary>
    Task<string?> GetThreatDetailJsonAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Threat score and confidence; null if not visible.</summary>
    Task<PersonScore?> GetScoreAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    Task<List<Person>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Search people by name or case number for internal pickers (write path); classified-filtered.</summary>
    Task<List<Person>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default);

    /// <summary>Possible duplicates by alike name or alias (<see cref="PersonNameMatch"/>) or shared phone number, strongest first (classified-filtered).</summary>
    Task<List<DuplicateHit>> FindDuplicatesAsync(string name, IEnumerable<string> phoneNumbers, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>People whose name exactly matches (case-insensitive, trimmed) any of the given names, for bulk reconciliation; classified-filtered.</summary>
    Task<List<Person>> FindByNamesAsync(IEnumerable<string> names, ViewerScope scope, CancellationToken cancellationToken = default);

    Task<Person> CreateAsync(PersonInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RefreshAsync(string id, PersonInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Saves fields changed since load; refuses all if one changed meanwhile.</summary>
    Task<FieldPatchResult<PersonField>> RefreshAsync(string id, PersonInput input, PersonInput loaded, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default);

    /// <summary>Saves one field; reports the current value when someone else changed it.</summary>
    Task<FieldPatchResult<PersonField>> PatchFieldAsync(string id, FieldPatch<PersonField> patch, string? secrecyReason, ClaimsPrincipal actor,
        IReadOnlyList<string>? sapAgentIds = null, CancellationToken cancellationToken = default);

    /// <summary>Moves the record to the trash; the reason is required and lands on its timeline.</summary>
    Task DeleteAsync(string id, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Files the record away: out of listings, pickers and the default search, still fully readable.</summary>
    Task ArchiveAsync(string id, string? reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Brings the record back into the active stock.</summary>
    Task UnarchiveAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Set classification. "Secured state-threatening" requires Senior Special Agent+ or Admin; a downgrade requires a justification.</summary>
    Task ClassificationSetAsync(string id, Classification @new, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Flag/unflag the person for the wanted board; <paramref name="reason"/> is the wanted reason, or the required lift reason when unflagging.</summary>
    Task WantedSetAsync(string id, bool wanted, string? reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Append-only classification history of the person, newest first; visibility-filtered.</summary>
    Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Factions/person-groups the person currently belongs to (back-links); visibility-filtered.</summary>
    Task<List<PersonAffiliation>> GetAffiliationsAsync(string personId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Same as <see cref="GetAffiliationsAsync"/> for several people at once, grouped by person id; visibility-filtered.</summary>
    Task<Dictionary<string, List<PersonAffiliation>>> GetAffiliationsManyAsync(IReadOnlyList<string> personIds, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Former affiliations with join/leave dates, newest first; visibility-filtered, trashed parents hidden.</summary>
    Task<List<PersonAffiliation>> GetFormerAffiliationsAsync(string personId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Derived allies/enemies from allied/hostile orgs of the person's orgs (computed; visibility-filtered).</summary>
    Task<List<DerivedRelation>> GetDerivedRelationsAsync(string personId, ViewerScope scope, CancellationToken cancellationToken = default);

    Task<PersonPhoto> PhotoAddAsync(string personId, Stream content, string originalName, string contentType, long size, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task PhotoRemoveAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task PhotoSetFocalPointAsync(string photoId, int x, int y, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Loads a photo with its person for delivery, gated to the viewer (partner: child-release gated); null if not visible.</summary>
    Task<PersonPhoto?> GetPhotoWithPersonAsync(string photoId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Audit entries of the person and its docs (record history; visibility-filtered).</summary>
    Task<List<AuditLog>> GetHistoryAsync(string personId, ViewerScope scope, CancellationToken cancellationToken = default);
}

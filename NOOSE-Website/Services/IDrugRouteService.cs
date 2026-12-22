using System.Security.Claims;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.DrugRoutes;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Services;

/// <summary>Business logic for drug route records: CRUD, classification, stations, people, photos, history.</summary>
public interface IDrugRouteService
{
    Task<List<DrugRoute>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default);

    /// <summary>One page of the drug route list, filtered and sorted in the database.</summary>
    Task<ListPage<DrugRouteListRow>> GetPageAsync(DrugRouteListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Every row of the filtered drug route list in page order.</summary>
    Task<IReadOnlyList<DrugRouteListRow>> GetExportAsync(DrugRouteListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    Task<DrugRoute?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>The record head without long text; null if hidden.</summary>
    Task<DrugRoute?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>The long-text part of the record; null if hidden.</summary>
    Task<DrugRouteBody?> GetBodyAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);
    Task<List<DrugRoute>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default);
    Task<List<DrugRoute>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default);

    /// <summary>Visible routes run by a faction (active and archived, archived last).</summary>
    Task<List<DrugRoute>> GetForFactionAsync(string factionId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Visible routes a person is involved in.</summary>
    Task<List<DrugRoute>> GetForPersonAsync(string personId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Throws <see cref="DrugRouteDuplicateException"/> when an active route carries the designation.</summary>
    Task<DrugRoute> CreateAsync(DrugRouteInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RefreshAsync(string id, DrugRouteInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Saves fields changed since load; refuses all if one changed meanwhile.</summary>
    Task<FieldPatchResult<DrugRouteField>> RefreshAsync(string id, DrugRouteInput input, DrugRouteInput loaded, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default);

    /// <summary>Saves one field; reports the current value when someone else changed it.</summary>
    Task<FieldPatchResult<DrugRouteField>> PatchFieldAsync(string id, FieldPatch<DrugRouteField> patch, string? secrecyReason, ClaimsPrincipal actor,
        IReadOnlyList<string>? sapAgentIds = null, CancellationToken cancellationToken = default);
    /// <summary>Moves the record to the trash; the reason is required and lands on its timeline.</summary>
    Task DeleteAsync(string id, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Back from the trash; refused while another active route carries the designation.</summary>
    Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task ArchiveAsync(string id, string? reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Back into the stock; refused while another active route carries the designation.</summary>
    Task UnarchiveAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task ClassificationSetAsync(string id, Classification @new, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Stations in route order; partners only see released ones.</summary>
    Task<List<DrugRouteStation>> GetStationsAsync(string routeId, ViewerScope scope, CancellationToken cancellationToken = default);
    Task<DrugRouteStation> StationAddAsync(string routeId, DrugRouteStationInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task StationChangeAsync(string stationId, DrugRouteStationInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Removes the station; its photos stay on the route gallery.</summary>
    Task StationRemoveAsync(string stationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Swaps the station with its neighbour (-1 up, +1 down).</summary>
    Task StationMoveAsync(string stationId, int direction, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Sightings since the given UTC time, newest first; never for partners.</summary>
    Task<List<DrugRouteSightingRow>> GetSightingsAsync(string routeId, DateTime sinceUtc, ViewerScope scope, CancellationToken cancellationToken = default);
    Task<DrugRouteSighting> SightingAddAsync(string routeId, DrugRouteSightingInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Changes a sighting; only its author or leadership.</summary>
    Task SightingChangeAsync(string sightingId, DrugRouteSightingInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Removes a sighting; only its author or leadership.</summary>
    Task SightingRemoveAsync(string sightingId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Involved people incl. person; hidden people filtered by scope.</summary>
    Task<List<DrugRoutePerson>> GetPeopleAsync(string routeId, ViewerScope scope, CancellationToken cancellationToken = default);
    Task PersonAddAsync(string routeId, DrugRoutePersonInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task PersonChangeAsync(string entryId, string? role, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task PersonRemoveAsync(string entryId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Audit entries of the route and its children (record history; classified-filtered).</summary>
    Task<List<AuditLog>> GetHistoryAsync(string routeId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Photos of the route (title image first, then by capture time); partners only see released ones.</summary>
    Task<List<DrugRoutePhoto>> GetPhotosAsync(string routeId, ViewerScope scope, CancellationToken cancellationToken = default);
    /// <summary>Loads a photo with its route for the protected endpoint, gated to the viewer; null if not visible.</summary>
    Task<DrugRoutePhoto?> GetPhotoWithRouteAsync(string photoId, ViewerScope scope, CancellationToken cancellationToken = default);
    /// <summary>Adds a photo to the route or one of its stations; the first photo becomes the title image.</summary>
    Task<DrugRoutePhoto> PhotoAddAsync(string routeId, string? stationId, string? caption, Stream content, string originalName,
        string contentType, long size, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task PhotoCaptionSetAsync(string photoId, string? caption, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task PhotoRemoveAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task AsTitleImageSetAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}

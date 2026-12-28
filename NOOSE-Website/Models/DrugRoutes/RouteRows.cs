using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.DrugRoutes;

/// <summary>Draws the rows of the drug route list.</summary>
public static class RouteRows
{
    /// <param name="grouped">True where the rows stand under their ware.</param>
    public static RowView View(DrugRouteListRow row, FileRowExtras? extras, bool grouped)
    {
        var faction = row.FactionName ?? (row.FactionId is null ? "unbekannt" : "nicht einsehbar");
        var stations = row.StationCount == 1 ? "1 Station" : $"{row.StationCount} Stationen";
        var classification = row.Classification == Classification.Unknown
            ? null
            : new LevelView(ClassificationDisplay.Name(row.Classification), 0, 0);
        var status = row.IsArchived ? "Archiviert"
            : row.SecrecyLevel != DocumentClassification.None ? FilterChoices.LevelName(row.SecrecyLevel)
            : null;
        var preview = new PreviewView(extras?.Summary, extras?.Urgent,
        [
            ("Weg", stations),
            ("Einstufung", ClassificationDisplay.Name(row.Classification)),
            ("Zuletzt", row.Reference.ToLocalTime().ToString("dd.MM.yyyy HH:mm")),
        ]);
        var scene = RecordAvatar.Url(nameof(DrugRoute), extras?.PhotoId) is { } url
            ? Scenes.Scenes.Photo(url, row.Designation, row.Substance)
            : RouteScenes.Way(extras?.Stations ?? []);
        return new RowView(row.Id, $"/drogenrouten/{row.Id}", row.Designation, row.Substance, faction, classification, status,
            false, grouped ? row.Group : null, scene, preview);
    }
}

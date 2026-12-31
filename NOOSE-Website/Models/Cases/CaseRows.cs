using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Cases;

/// <summary>Draws the rows of the case list.</summary>
public static class CaseRows
{
    public static RowView View(CaseListRow row, FileRowExtras? extras, bool partner)
    {
        var status = row.IsArchived ? "Archiviert"
            : row.SecrecyLevel != DocumentClassification.None ? FilterChoices.LevelName(row.SecrecyLevel)
            : row.Level != RecencyLevel.Fresh ? RecencyLevelDisplay.Name(row.Level)
            : null;
        var classification = row.Classification == Classification.Unknown ? string.Empty : ClassificationDisplay.Name(row.Classification);
        var preview = new PreviewView(extras?.Summary, extras?.Urgent,
        [
            ("Vorgangsleitung", partner ? string.Empty : string.IsNullOrWhiteSpace(extras?.Lead) ? "Niemand" : extras.Lead),
            ("Einstufung", ClassificationDisplay.Name(row.Classification)),
            ("Zuletzt", row.Reference.ToLocalTime().ToString("dd.MM.yyyy HH:mm")),
        ]) { Agents = extras?.Leads ?? [] };
        var type = string.IsNullOrWhiteSpace(row.Type) ? null : row.Type;
        var scene = Scenes.Scenes.Figure(row.Status == CaseStatus.Completed ? "haken" : "klammer");
        return new RowView(row.Id, $"/vorgaenge/{row.Id}", row.Title, type, classification,
            new LevelView(CaseStatusDisplay.Name(row.Status), 0, 0), status, false, null, scene, preview);
    }
}

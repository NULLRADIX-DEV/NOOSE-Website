using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Organisations;

/// <summary>What a person group or party row is made of.</summary>
public sealed record OrgRowSource(string Id, string Href, string Name, string? Kind, int Members,
    Classification Classification, DocumentClassification Secrecy, RecencyLevel Level, DateTime Reference, bool Archived);

/// <summary>Draws the rows of the person group and party lists.</summary>
public static class OrgRows
{
    public static RowView View(OrgRowSource row, string entityType, OrgRowExtras? extras, bool partner)
    {
        var classification = row.Classification == Classification.Unknown
            ? null
            : new LevelView(ClassificationDisplay.Name(row.Classification), 0, 0);
        var preview = new PreviewView(extras?.Summary, extras?.Urgent,
        [
            // a partner may simply not know the leaders
            ("Leitung", extras?.Lead is { } lead ? lead.Length > 0 ? lead : partner ? string.Empty : "Niemand" : string.Empty),
            ("Einstufung", ClassificationDisplay.Name(row.Classification)),
            ("Zuletzt", row.Reference.ToLocalTime().ToString("dd.MM.yyyy HH:mm")),
        ]);
        var status = row.Archived ? "Archiviert"
            : row.Secrecy != DocumentClassification.None ? FilterChoices.LevelName(row.Secrecy)
            : row.Level != RecencyLevel.Fresh ? RecencyLevelDisplay.Name(row.Level)
            : null;
        // partners never learn the number
        var members = partner ? string.Empty : row.Members == 1 ? "1 Mitglied" : $"{row.Members} Mitglieder";
        var scene = RecordAvatar.Url(entityType, extras?.PhotoId) is { } url
            ? Scenes.Scenes.Photo(url, row.Name, row.Kind)
            : Scenes.Scenes.Group(partner ? null : row.Members);
        return new RowView(row.Id, row.Href, row.Name, row.Kind, members, classification, status, false, null, scene, preview);
    }
}

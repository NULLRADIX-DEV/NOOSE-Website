using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Components.Setup.Nr;

/// <summary>A text template in the settings.</summary>
/// <param name="Kind">Its kind or category.</param>
/// <param name="Html">The text itself, for the sheet on the stage.</param>
public sealed record TemplateRow(string Id, string Name, string? Description, string? Kind, bool Active, string? Html)
{
    private string? Words => RecordEntries.Plain(Html, 600);

    /// <summary>The line of the list; the template lies on the stage while it is pointed at.</summary>
    public EntryView Line(string address)
        => new(Name, Active ? Kind : "Inaktiv", string.IsNullOrWhiteSpace(Description) ? null : Description, Href: address, Scene: Sheet);

    public Scene Sheet => Scenes.Paper("Vorlage", Name, Kind, Words, false, null);
}

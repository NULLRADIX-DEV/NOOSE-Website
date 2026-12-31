using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Models.Evidence;

/// <summary>The pages and record sections of the evidence room, with their addresses.</summary>
public static class EvidenceRoomSections
{
    public const string Address = "/asservatenkammer";

    public const string StockTab = "bestand";
    public const string EntriesTab = "eintraege";
    public const string TrashTab = "papierkorb";

    public const string Lines = "gegenstaende";
    public const string Moves = "eintraege";
    public const string Notes = "kommentare";
    public const string History = "historie";

    public const string LedgerAddress = Address + "?tab=" + EntriesTab;

    private const string Group = "Akte";

    public static string EntryAddress(string id) => $"{Address}/eintrag/{Uri.EscapeDataString(id)}";

    public static string ItemAddress(string id) => $"{Address}/item/{Uri.EscapeDataString(id)}";

    /// <summary>The shapes of all items, for the drawing of the room.</summary>
    public const string ShapesAddress = "/dateien/asservate/formen";

    public static string ImageAddress(string itemId) => $"/dateien/asservate/{Uri.EscapeDataString(itemId)}";

    /// <summary>The sibling lists of the store.</summary>
    public static IReadOnlyList<SideLink> Pages(bool entries) =>
    [
        new("Bestand", Address, null, !entries),
        new("Ein- und Auslagerungen", LedgerAddress, null, entries),
    ];

    public static IReadOnlyList<SectionLink> ForEntry(string id)
    {
        var record = EntryAddress(id);
        return
        [
            new(OrgSections.List, "Alle Einträge", string.Empty, string.Empty, LedgerAddress),
            new(OrgSections.Overview, "Überblick", Group, "Was wurde gebucht?", record),
            new(Lines, "Gegenstände", Group, "Was ist dabei?", $"{record}?tab={Lines}"),
            new(Notes, "Notizen", Group, "Was sollten Kollegen wissen?", $"{record}?tab={Notes}"),
            new(History, "Zeitstrahl", Group, "Was ist der Reihe nach passiert?", $"{record}?tab={History}"),
        ];
    }

    public static IReadOnlyList<SectionLink> ForItem(string id)
    {
        var record = ItemAddress(id);
        return
        [
            new(OrgSections.List, "Ganzer Bestand", string.Empty, string.Empty, Address),
            new(OrgSections.Overview, "Überblick", Group, "Wie viel ist da?", record),
            new(Moves, "Bewegungen", Group, "Wohin ist es gegangen?", $"{record}?tab={Moves}"),
            new(Notes, "Notizen", Group, "Was sollten Kollegen wissen?", $"{record}?tab={Notes}"),
            new(History, "Zeitstrahl", Group, "Was ist der Reihe nach passiert?", $"{record}?tab={History}"),
        ];
    }

    /// <summary>The section of a <c>?tab=</c> value; missing or unknown ones give the overview.</summary>
    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List)
            ?? links.First(l => l.Slug == OrgSections.Overview);
}

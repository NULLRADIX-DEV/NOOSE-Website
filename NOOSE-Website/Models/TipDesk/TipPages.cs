using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Models.TipDesk;

/// <summary>The three trays of the tip desk and the sections of one tip.</summary>
public static class TipPages
{
    public const string Address = "/hinweise";

    public const string Inbox = "eingang";
    public const string Working = "bearbeitung";
    public const string Done = "erledigt";

    public const string Messages = "nachrichten";
    public const string Notes = "notizen";
    public const string Reporter = "melder";
    public const string Takeover = "akte";
    public const string Links = "verknuepfungen";
    public const string Duplicates = "dubletten";
    public const string Attachment = "anhang";

    private const string Group = "Hinweis";

    public static string Known(string? tab) => tab is Working or Done ? tab : Inbox;

    public static TipInboxScope ScopeOf(string tab) => tab switch
    {
        Working => TipInboxScope.Bearbeitung,
        Done => TipInboxScope.Erledigt,
        _ => TipInboxScope.Eingang,
    };

    public static string Of(string tab) => tab == Inbox ? Address : $"{Address}?tab={tab}";

    public static string Record(string id) => $"{Address}/{Uri.EscapeDataString(id)}";

    /// <summary>The sibling lists; numbers only once the service counted them.</summary>
    public static IReadOnlyList<SideLink> Pages(string current, TipInboxCounts? counts) =>
    [
        new("Eingang", Of(Inbox), counts?.New, current == Inbox),
        new("In Arbeit", Of(Working), counts?.InProgress, current == Working),
        new("Erledigt", Of(Done), counts?.Closed, current == Done),
    ];

    /// <summary>The sections of one tip in side-list order.</summary>
    public static IReadOnlyList<SectionLink> For(string id, bool mayWrite, bool duplicates, bool attachment)
    {
        var record = Record(id);
        List<SectionLink> links =
        [
            new(OrgSections.List, "Alle Hinweise", string.Empty, string.Empty, Address),
            new(OrgSections.Overview, "Hinweis", Group, "Was wurde gemeldet?", record),
            new(Messages, "Schriftwechsel", Group, "Was schreiben wir dem Melder?", $"{record}?tab={Messages}"),
            new(Notes, "Interne Notizen", Group, "Was sollten Kollegen wissen?", $"{record}?tab={Notes}"),
            new(Reporter, "Melder", Group, "Wer hat es gemeldet?", $"{record}?tab={Reporter}"),
        ];
        if (attachment)
        {
            links.Add(new(Attachment, "Anhang", Group, "Was liegt bei?", $"{record}?tab={Attachment}"));
        }
        if (mayWrite)
        {
            links.Add(new(Takeover, "In eine Akte", Group, "Was wird daraus?", $"{record}?tab={Takeover}"));
        }
        links.Add(new(Links, "Verknüpfungen", Group, "Womit hängt es zusammen?", $"{record}?tab={Links}"));
        if (duplicates)
        {
            links.Add(new(Duplicates, "Dubletten", Group, "Wer meldet dasselbe?", $"{record}?tab={Duplicates}"));
        }
        return links;
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List)
            ?? links.First(l => l.Slug == OrgSections.Overview);
}

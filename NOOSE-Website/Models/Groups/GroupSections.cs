using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;

namespace NOOSE_Website.Models.Groups;

/// <summary>All sections of the person group record; the slugs are the values of <c>?tab=</c>.</summary>
public static class GroupSections
{
    public const string ListAddress = "/personengruppen";

    public static IReadOnlyList<SectionDefinition<OrgSectionContext>> All { get; } =
        OrgSections.Plain("Alle Personengruppen", "Welche Gruppe suchst du?", "Gruppe", deployments: true);

    /// <summary>The sections this viewer gets.</summary>
    public static IReadOnlyList<SectionLink> For(OrgSectionContext context) => OrgSections.For(All, context, ListAddress);

    /// <summary>The section of a <c>?tab=</c> value.</summary>
    public static SectionLink Find(OrgSectionContext context, string? tab) => OrgSections.Find(All, context, tab, ListAddress);
}

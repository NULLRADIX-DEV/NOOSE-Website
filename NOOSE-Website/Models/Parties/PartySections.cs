using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;

namespace NOOSE_Website.Models.Parties;

/// <summary>All sections of the party record; the slugs are the values of <c>?tab=</c>.</summary>
public static class PartySections
{
    public const string ListAddress = "/parteien";

    public static IReadOnlyList<SectionDefinition<OrgSectionContext>> All { get; } =
        OrgSections.Plain("Alle Parteien", "Welche Partei suchst du?", "Partei", deployments: false);

    /// <summary>The sections this viewer gets.</summary>
    public static IReadOnlyList<SectionLink> For(OrgSectionContext context) => OrgSections.For(All, context, ListAddress);

    /// <summary>The section of a <c>?tab=</c> value.</summary>
    public static SectionLink Find(OrgSectionContext context, string? tab) => OrgSections.Find(All, context, tab, ListAddress);
}

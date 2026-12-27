using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Organisations;

/// <summary>What the record page of an organisation knows when it decides which sections to offer.</summary>
/// <param name="VisibleTabs">The partner's sections of this record; null means all a partner can get.</param>
public sealed record OrgSectionContext(string RecordId, string Name, bool IsPartner = false, bool MayWrite = false,
    IReadOnlySet<string>? VisibleTabs = null);

/// <summary>What the section lists of factions, person groups and parties share.</summary>
public static class OrgSections
{
    public const string List = "alle-akten";

    public const string Overview = "";

    public const string Search = "inhalt";

    public const string Edit = "bearbeiten";

    public static bool Internal(OrgSectionContext context) => !context.IsPartner;

    public static bool Released(OrgSectionContext context, string tab)
        => !context.IsPartner || context.VisibleTabs is null || context.VisibleTabs.Contains(tab);

    public static bool HasContent(OrgSectionContext context)
        => !context.IsPartner || context.VisibleTabs is null || context.VisibleTabs.Count > 0;

    /// <summary>The sections this viewer gets, with question and address.</summary>
    public static IReadOnlyList<SectionLink> For(IReadOnlyList<SectionDefinition<OrgSectionContext>> all,
        OrgSectionContext context, string listAddress)
        => all.Where(s => s.Visible(context)).Select(s => Link(s, context, listAddress)).ToList();

    /// <summary>The section of a <c>?tab=</c> value; missing, unknown or forbidden ones give the overview.</summary>
    public static SectionLink Find(IReadOnlyList<SectionDefinition<OrgSectionContext>> all, OrgSectionContext context,
        string? tab, string listAddress)
    {
        var match = all.FirstOrDefault(s => s.Slug == tab && s.Slug != List && s.Visible(context))
            ?? all.First(s => s.Slug == Overview);
        return Link(match, context, listAddress);
    }

    private static SectionLink Link(SectionDefinition<OrgSectionContext> section, OrgSectionContext context, string listAddress)
    {
        var record = $"{listAddress}/{Uri.EscapeDataString(context.RecordId)}";
        var href = section.Slug switch
        {
            List => listAddress,
            Overview => record,
            // the editor has its own page
            Edit => $"{record}/bearbeiten",
            _ => $"{record}?tab={section.Slug}",
        };
        return new SectionLink(section.Slug, section.Name, section.Group, section.Question(context), href);
    }
}

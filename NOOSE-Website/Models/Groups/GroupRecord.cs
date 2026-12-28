using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;

namespace NOOSE_Website.Models.Groups;

/// <summary>What facts, pictures and the search of a person group may be made of: only what the viewer's sections show.</summary>
public sealed class GroupPicture : OrgPicture
{
    private GroupPicture()
    {
    }

    public override string EntityType => nameof(PersonGroup);

    /// <summary>A partner learns neither the listed nor the estimated number in head and picture.</summary>
    public static GroupPicture For(PersonGroup group, OrgTexts? body, IReadOnlyList<SectionLink> links, bool partner,
        int? listed = null)
    {
        bool Shows(string slug) => links.Any(l => l.Slug == slug);
        var master = Shows(OrgSections.Master);
        var members = Shows(OrgSections.Members);
        return new GroupPicture
        {
            Name = group.Name,
            // the category stands in the head for everyone
            Kind = GroupsKindDisplay.Name(group.Kind),
            Classification = group.Classification,
            Master = master,
            Targets = master ? body?.Targets : null,
            Description = master ? body?.Description : null,
            Photos = Shows(OrgSections.Photos)
                ? group.Photos.OrderByDescending(p => p.IsTitleImage).ThenBy(p => p.CreatedAt)
                    .Select(p => new OrgPhoto(p.Id, p.OriginalName, p.CreatedAt, p.IsTitleImage)).ToList()
                : [],
            Members = members,
            Estimated = members && !partner ? group.EstimatedMemberCount : null,
            MemberCount = members && !partner ? listed : null,
        };
    }

    public override List<EntryView> MasterEntries()
    {
        var entries = new List<EntryView>();
        if (!Master)
        {
            return entries;
        }
        AddEntry(entries, "Kategorie", Kind);
        AddEntry(entries, "Ziele", RecordEntries.Plain(Targets));
        AddEntry(entries, "Beschreibung", RecordEntries.Plain(Description));
        return entries;
    }
}

/// <summary>Turns what a person group page has loaded into the shared shapes.</summary>
public static class GroupEntries
{
    public static List<OrgMember> Members(IEnumerable<PersonGroupMember> members)
        => members.Select(m => new OrgMember(m.Id, m.PersonId, m.Person?.Name ?? "?", m.Person?.CaseNumber ?? string.Empty,
                m.Role, m.IsLead, false, m.CreatedAt))
            .ToList();

    public static List<OrgAgent> Agents(IEnumerable<PersonGroupAgent> agents)
        => agents.Select(a => new OrgAgent(a.Id, a.AgentId, a.Agent?.Codename ?? "?", OrgEntries.RankName(a.Agent),
                a.IsInvestigationLead))
            .ToList();
}

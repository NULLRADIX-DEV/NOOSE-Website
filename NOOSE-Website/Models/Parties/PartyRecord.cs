using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;

namespace NOOSE_Website.Models.Parties;

/// <summary>What facts, pictures and the search of a party may be made of: only what the viewer's sections show.</summary>
public sealed class PartyPicture : OrgPicture
{
    private PartyPicture()
    {
    }

    public override string EntityType => nameof(Party);

    /// <summary>Internal remarks, apart from targets and description; set with the section "stammdaten".</summary>
    public string? Remarks { get; private init; }

    /// <summary>A partner does not learn the number of members in head and picture.</summary>
    public static PartyPicture For(Party party, OrgTexts? body, IReadOnlyList<SectionLink> links, bool partner,
        int? listed = null)
    {
        bool Shows(string slug) => links.Any(l => l.Slug == slug);
        var master = Shows(OrgSections.Master);
        var members = Shows(OrgSections.Members);
        return new PartyPicture
        {
            Name = party.Name,
            Classification = party.Classification,
            Master = master,
            Targets = master ? body?.Targets : null,
            Description = master ? body?.Description : null,
            Remarks = master ? body?.Remarks : null,
            Photos = Shows(OrgSections.Photos)
                ? party.Photos.OrderByDescending(p => p.IsTitleImage).ThenBy(p => p.CreatedAt)
                    .Select(p => new OrgPhoto(p.Id, p.OriginalName, p.CreatedAt, p.IsTitleImage)).ToList()
                : [],
            Members = members,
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
        AddEntry(entries, "Ziele", RecordEntries.Plain(Targets));
        AddEntry(entries, "Beschreibung", RecordEntries.Plain(Description));
        AddEntry(entries, "Bemerkungen", RecordEntries.Plain(Remarks));
        return entries;
    }
}

/// <summary>Turns what a party page has loaded into the shared shapes.</summary>
public static class PartyEntries
{
    public static List<OrgMember> Members(IEnumerable<PartyMember> members)
        => members.Select(m => new OrgMember(m.Id, m.PersonId, m.Person?.Name ?? "?", m.Person?.CaseNumber ?? string.Empty,
                m.Role, m.IsLead, false, m.CreatedAt))
            .ToList();

    public static List<OrgAgent> Agents(IEnumerable<PartyAgent> agents)
        => agents.Select(a => new OrgAgent(a.Id, a.AgentId, a.Agent?.Codename ?? "?", OrgEntries.RankName(a.Agent),
                a.IsInvestigationLead))
            .ToList();
}

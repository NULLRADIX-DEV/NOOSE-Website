using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;

namespace NOOSE_Website.Models.Factions;

/// <summary>What a faction page has loaded beside the record itself.</summary>
public sealed class FactionRecordData : OrgRecordData
{
    public IReadOnlyList<DrugRoute>? Routes { get; set; }
}

/// <summary>What facts, pictures and search of a faction may use: only the viewer's sections.</summary>
public sealed class FactionPicture : OrgPicture
{
    private FactionPicture()
    {
    }

    public override string EntityType => nameof(Faction);

    /// <summary>Set with the section "stammdaten".</summary>
    public string? Radio { get; private init; }

    public string? Darkchat { get; private init; }
    public string? IssuingTimes { get; private init; }
    public string? Estate { get; private init; }
    public IReadOnlyList<string> Ranks { get; private init; } = [];

    /// <summary>Set with the section "bestaende".</summary>
    public IReadOnlyList<OrgStock> Weapons { get; private init; } = [];

    public IReadOnlyList<OrgStock> Inventory { get; private init; } = [];

    /// <summary>Set with the section "gefaehrdung".</summary>
    public bool Hazard { get; private init; }

    public int? Score { get; private init; }
    public int? Confidence { get; private init; }

    public static FactionPicture For(Faction faction, FactionBody? body, IReadOnlyList<SectionLink> links, int? listed = null)
    {
        bool Shows(string slug) => links.Any(l => l.Slug == slug);
        var master = Shows(FactionSections.Master);
        var stock = Shows(FactionSections.Stock);
        var hazard = Shows(FactionSections.Hazard);
        var members = Shows(FactionSections.Members);
        return new FactionPicture
        {
            Name = faction.Name,
            Kind = faction.Kind,
            Colour = FactionFieldFormat.IsColour(faction.RecognitionColor) ? faction.RecognitionColor?.Trim() : null,
            Classification = faction.Classification,
            Master = master,
            Radio = master ? faction.Radio : null,
            Darkchat = master ? faction.Darkchat : null,
            IssuingTimes = master ? faction.IssuingTimes : null,
            Estate = master ? body?.Estate : null,
            Targets = master ? body?.Targets : null,
            Description = master ? body?.Description : null,
            Ranks = master ? (body?.Ranks ?? []).OrderBy(r => r.Order).Select(r => r.Designation).ToList() : [],
            Weapons = stock ? (body?.WeaponStock ?? []).Select(w => new OrgStock(w.Designation, w.Quantity)).ToList() : [],
            Inventory = stock ? (body?.Inventory ?? []).Select(i => new OrgStock(i.Designation, i.Quantity)).ToList() : [],
            Photos = Shows(FactionSections.Photos)
                ? faction.Photos.OrderByDescending(p => p.IsTitleImage).ThenBy(p => p.CreatedAt)
                    .Select(p => new OrgPhoto(p.Id, p.OriginalName, p.CreatedAt, p.IsTitleImage)).ToList()
                : [],
            Hazard = hazard,
            Score = hazard && !faction.IsStateFaction ? faction.ThreatScore : null,
            Confidence = hazard && !faction.IsStateFaction ? faction.ThreatConfidence : null,
            Members = members,
            Estimated = members ? faction.EstimatedMemberCount : null,
            MemberCount = members ? listed : null,
        };
    }

    public override List<EntryView> MasterEntries()
    {
        var entries = new List<EntryView>();
        if (!Master)
        {
            return entries;
        }
        AddEntry(entries, "Art", Kind);
        AddEntry(entries, "Funk", Radio);
        AddEntry(entries, "Darkchat", Darkchat);
        AddEntry(entries, "Aufstellungszeiten", IssuingTimes);
        AddEntry(entries, "Anwesen", RecordEntries.Plain(Estate));
        AddEntry(entries, "Ziele", RecordEntries.Plain(Targets));
        AddEntry(entries, "Beschreibung", RecordEntries.Plain(Description));
        if (Ranks.Count > 0)
        {
            entries.Add(new EntryView("Ränge", More: string.Join(", ", Ranks)));
        }
        return entries;
    }
}

/// <summary>Turns what a faction page has loaded into entries with their pictures; plain text only.</summary>
public static class FactionEntries
{
    public static List<OrgMember> Members(IEnumerable<FactionMember> members)
        => members.Select(m => new OrgMember(m.Id, m.PersonId, m.Person?.Name ?? "?", m.Person?.CaseNumber ?? string.Empty,
                m.Rank, m.IsLead, m.Status == FactionMemberStatus.Suspected, m.CreatedAt))
            .ToList();

    public static List<OrgAgent> Agents(IEnumerable<FactionAgent> agents)
        => agents.Select(a => new OrgAgent(a.Id, a.AgentId, a.Agent?.Codename ?? "?", OrgEntries.RankName(a.Agent),
                a.IsInvestigationLead))
            .ToList();

    /// <summary>The short values of "Stammdaten" as the viewer reads them.</summary>
    public static List<EntryView> Master(FactionPicture picture) => picture.MasterEntries();

    public static List<EntryView> Stock(FactionPicture picture, IReadOnlyList<DrugRoute>? routes)
    {
        var things = OrgEntries.Things(picture.Weapons, picture.Inventory);
        return
        [
            .. OrgEntries.Stock(picture.Weapons, "Waffe", things),
            .. OrgEntries.Stock(picture.Inventory, "Gegenstand", things, picture.Weapons.Count),
            .. OrgEntries.Routes(routes ?? []),
        ];
    }

    /// <summary>The shared numbers plus the stock.</summary>
    public static Dictionary<string, int> Counts(FactionPicture picture, FactionRecordData data,
        IReadOnlyList<ClassificationHistory>? history, IReadOnlyList<SectionLink> links)
    {
        var counts = OrgRecordEntries.Counts(picture, data, history, links);
        if (data.Routes is { } routes && links.Any(l => l.Slug == FactionSections.Stock))
        {
            counts[FactionSections.Stock] = picture.Weapons.Count + picture.Inventory.Count + routes.Count;
        }
        return counts;
    }

    /// <summary>The shared search sections plus the stock.</summary>
    public static IReadOnlyList<SectionEntries> BySection(FactionPicture picture, FactionRecordData data,
        IReadOnlyList<ClassificationHistory>? history, IReadOnlyList<Tag> tags, IReadOnlyList<SectionLink> links)
        => OrgRecordEntries.BySection(picture, data, history, tags, links,
            new Dictionary<string, List<EntryView>> { [FactionSections.Stock] = Stock(picture, data.Routes) });
}

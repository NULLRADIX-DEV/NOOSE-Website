namespace NOOSE_Website.Models.Organisations;

/// <summary>One of the three record types behind "Organisationen".</summary>
public sealed record OrgPage(string Slug, string Name, string Href);

/// <summary>The pages that share one bundle; the side list of each names all three.</summary>
public static class OrgPages
{
    public const string Factions = "fraktionen";

    public const string Groups = "personengruppen";

    public const string Parties = "parteien";

    /// <summary>Partners reach the types one by one, so they get no switch.</summary>
    public static IReadOnlyList<OrgPage> For(bool partner)
        => partner
            ? []
            :
            [
                new OrgPage(Factions, "Fraktionen", "/fraktionen"),
                new OrgPage(Groups, "Personengruppen", "/personengruppen"),
                new OrgPage(Parties, "Parteien", "/parteien"),
            ];
}

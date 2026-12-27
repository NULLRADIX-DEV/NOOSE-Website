namespace NOOSE_Website.Models.People;

/// <summary>The page of one dok opens only what the viewer's own list of this person holds.</summary>
public static class PersonDocPage
{
    public const string Gone = "Dieses Dok gibt es nicht mehr.";

    /// <summary>The dok behind <c>?dok=</c>; null when unknown, another person's or withheld from the viewer.</summary>
    public static PersonDocDisplay? Find(IReadOnlyList<PersonDocDisplay> visible, string personId, string? dokId)
        => visible.FirstOrDefault(d => d.Doc.Id == dokId && d.Doc.PersonId == personId);

    public static string Address(string personId, string dokId)
        => $"/personen/{Uri.EscapeDataString(personId)}?tab=doks&dok={Uri.EscapeDataString(dokId)}";

    /// <summary>The list of the person's doks.</summary>
    public static string List(string personId) => $"/personen/{Uri.EscapeDataString(personId)}?tab=doks";
}

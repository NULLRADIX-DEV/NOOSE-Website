using System.Globalization;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Organisations;

/// <summary>One membership as the pages of an organisation show it; <paramref name="Rank"/> is the role elsewhere.</summary>
public sealed record OrgMember(string Id, string PersonId, string Name, string CaseNumber, string? Rank, bool IsLead,
    bool Suspected, DateTime Since);

/// <summary>Narrowing, ordering and listing of memberships.</summary>
public static class MemberList
{
    /// <summary>Entries a list adds with each step.</summary>
    public const int Step = 50;

    /// <summary>Choice key of members without a rank.</summary>
    public const string NoRank = "\u0001";

    /// <summary>Members whose name or file number holds every word, with the chosen rank.</summary>
    public static List<OrgMember> Filter(IReadOnlyList<OrgMember> members, string? search, string? rank)
    {
        var words = (search ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var german = CultureInfo.GetCultureInfo("de-DE").CompareInfo;
        bool Holds(string text, string word) => german.IndexOf(text, word, CompareOptions.IgnoreCase) >= 0;

        return members
            .Where(m => string.IsNullOrEmpty(rank)
                || (rank == NoRank ? string.IsNullOrWhiteSpace(m.Rank) : string.Equals(m.Rank, rank, StringComparison.OrdinalIgnoreCase)))
            .Where(m => words.All(w => Holds(m.Name, w) || Holds(m.CaseNumber, w)))
            .ToList();
    }

    /// <summary>"Alle", the ranks or roles in the order they appear, then <paramref name="none"/> where someone has none.</summary>
    public static IReadOnlyList<(string Key, string Label)> Ranks(IReadOnlyList<OrgMember> members, string none = "Ohne Rang")
    {
        var choices = new List<(string Key, string Label)> { (string.Empty, "Alle") };
        choices.AddRange(members.Where(m => !string.IsNullOrWhiteSpace(m.Rank))
            .Select(m => m.Rank!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(r => (r, r)));
        if (choices.Count > 1 && members.Any(m => string.IsNullOrWhiteSpace(m.Rank)))
        {
            choices.Add((NoRank, none));
        }
        return choices;
    }

    /// <summary>Confirmed members before suspected ones, each in the order given.</summary>
    public static List<OrgMember> Ordered(IReadOnlyList<OrgMember> members)
        => members.Where(m => !m.Suspected).Concat(members.Where(m => m.Suspected)).ToList();

    public static IReadOnlyList<(string Name, string? Href)> Contacts(IReadOnlyList<OrgMember> members)
        => members.Select(m => (m.Name, (string?)Address(m))).ToList();

    public static string Address(OrgMember member) => $"/personen/{Uri.EscapeDataString(member.PersonId)}";

    /// <summary>One entry per member, each lighting its place in the web of the given list.</summary>
    public static List<EntryView> Entries(IReadOnlyList<OrgMember> members, int from = 0, int take = int.MaxValue)
    {
        var contacts = Contacts(members);
        return members.Skip(from).Take(take).Select((m, i) => new EntryView(m.Name,
                string.IsNullOrWhiteSpace(m.Rank) ? null : m.Rank,
                string.Join(", ", new[]
                {
                    m.IsLead ? "Leitung" : null,
                    m.Suspected ? "Verdacht" : null,
                    m.CaseNumber,
                    $"seit {RecordEntries.Date(m.Since)}",
                }.Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: Address(m), Scene: RecordEntries.Web(contacts, from + i)))
            .ToList();
    }
}

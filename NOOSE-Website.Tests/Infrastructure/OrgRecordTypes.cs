using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The organisation records place a panel once, for whichever type their page names; source scans ask here.</summary>
public static class OrgRecordTypes
{
    private static readonly string[] Shared = ["OrgRecordFrame.razor", "OrgSectionView.razor"];

    /// <summary>The CLR type names behind a panel of the shared record; empty when it places none.</summary>
    /// <param name="root">The web project.</param>
    public static IReadOnlyList<string> Placed(string root, string component)
    {
        var folder = Path.Combine(root, "Components", "Organisations", "Nr");
        var placement = new Regex($"<{component}\\b[^>]*EntityType=\"@Kind\\.EntityType\"");
        if (!Shared.Any(f => placement.IsMatch(File.ReadAllText(Path.Combine(folder, f)))))
        {
            return [];
        }

        string[] pages =
        [
            Path.Combine(root, "Components", "Pages", "Factions", "FactionDetail.razor"),
            Path.Combine(folder, "GroupRecordSource.cs"),
            Path.Combine(folder, "PartyRecordSource.cs"),
        ];
        return pages.Select(p => Regex.Match(File.ReadAllText(p), @"string EntityType => nameof\((\w+)\);").Groups[1].Value)
            .Where(t => t.Length > 0)
            .ToList();
    }
}

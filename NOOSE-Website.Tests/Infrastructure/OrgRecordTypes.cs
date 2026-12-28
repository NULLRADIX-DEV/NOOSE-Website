using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The shared records place a panel once, for whichever type their page names; source scans ask here.</summary>
public static class OrgRecordTypes
{
    /// <summary>The CLR type names behind a panel of a shared record; empty when none places it.</summary>
    /// <param name="root">The web project.</param>
    public static IReadOnlyList<string> Placed(string root, string component)
    {
        var components = Path.Combine(root, "Components");
        var organisations = Path.Combine(components, "Organisations", "Nr");
        var files = Path.Combine(components, "Records", "Nr");
        var frames = new (string[] Shared, string[] Pages)[]
        {
            ([Path.Combine(organisations, "OrgRecordFrame.razor"), Path.Combine(organisations, "OrgSectionView.razor")],
            [
                Path.Combine(components, "Pages", "Factions", "FactionDetail.razor"),
                Path.Combine(organisations, "GroupRecordSource.cs"),
                Path.Combine(organisations, "PartyRecordSource.cs"),
            ]),
            ([Path.Combine(files, "FileRecordFrame.razor"), Path.Combine(files, "FileSharedSection.razor")],
            [
                Path.Combine(components, "Pages", "Cases", "CaseDetail.razor"),
                Path.Combine(components, "Pages", "DrugRoutes", "DrugRouteDetail.razor"),
            ]),
            // no frame of its own, the shared sections and head actions all the same
            ([Path.Combine(files, "FileSharedSection.razor")],
            [
                Path.Combine(components, "Pages", "Taskforces", "TaskforceDetail.razor"),
            ]),
        };
        // the head actions are one block both frames place
        var actions = Regex.IsMatch(File.ReadAllText(Path.Combine(components, "Common", "Nr", "RecordActions.razor")),
            $"<{component}\\b[^>]*EntityType=\"@EntityType\"");
        var placement = new Regex($"<{component}\\b[^>]*EntityType=\"@(Kind\\.)?EntityType\"");

        return frames
            .Where(f => actions || f.Shared.Any(s => placement.IsMatch(File.ReadAllText(s))))
            .SelectMany(f => f.Pages)
            .Select(p => Regex.Match(File.ReadAllText(p), @"string EntityType => nameof\((\w+)\);").Groups[1].Value)
            .Where(t => t.Length > 0)
            .ToList();
    }
}

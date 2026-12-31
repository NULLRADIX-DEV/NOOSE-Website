using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>No page stays behind in the old look without being named.</summary>
public sealed class RebuiltPagesTests
{
    // paper keeps look
    private static readonly string[] KeptSheets =
    [
        "Components/Pages/Abductions/AbductionPrint.razor",
        "Components/Pages/Administration/DisciplinaryPrintPage.razor",
        "Components/Pages/Administration/ServiceReferencePrintPage.razor",
        "Components/Pages/Board/AnnouncementPrint.razor",
        "Components/Pages/Cases/CasePrint.razor",
        "Components/Pages/Decorations/DecorationCertificate.razor",
        "Components/Pages/Decorations/RankCertificate.razor",
        "Components/Pages/Documents/DocumentPrint.razor",
        "Components/Pages/DrugRoutes/DrugRoutePrint.razor",
        "Components/Pages/Evidence/EvidenceEntryPrint.razor",
        "Components/Pages/Factions/FactionPrint.razor",
        "Components/Pages/Groups/GroupPrint.razor",
        "Components/Pages/Investigations/InvestigationPrint.razor",
        "Components/Pages/Jobs/JobPrint.razor",
        "Components/Pages/Kasse/KassenBuchungPrint.razor",
        "Components/Pages/Laws/LawPrint.razor",
        "Components/Pages/Operations/OperationPrint.razor",
        "Components/Pages/Parties/PartyPrint.razor",
        "Components/Pages/People/PersonPrint.razor",
        "Components/Pages/Personnel/PersonnelFilePrint.razor",
        "Components/Pages/Personnel/ServiceIdPrint.razor",
        "Components/Pages/Portal/RewardReceipt.razor",
        "Components/Pages/Presentations/PresentationPrint.razor",
        "Components/Pages/Public/WantedPoster.razor",
        "Components/Pages/Regulation/RegulationPrint.razor",
        "Components/Pages/Statistics/SituationReportPrint.razor",
        "Components/Pages/Statistics/StatisticsPrint.razor",
        "Components/Pages/Taskforces/TaskforcePrint.razor",
        "Components/Pages/Warrants/WarrantPrint.razor",
    ];

    // nothing to draw
    private static readonly string[] Forwarders =
    [
        "Components/Common/Navigation/LegacyRouteRedirect.razor",
        "Components/Pages/UnmatchedRoute.razor",
    ];

    private static readonly Regex PageDirective = new(@"^\uFEFF?@page\s", RegexOptions.Multiline);

    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    [Fact]
    public void Every_page_is_rebuilt_or_a_named_exception()
    {
        var root = SourceRoot();
        var pages = Directory.EnumerateFiles(Path.Combine(root, "Components"), "*.razor", SearchOption.AllDirectories)
            .Where(f => PageDirective.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .ToList();
        Assert.NotEmpty(pages);
        var known = NrPages.Built.Concat(KeptSheets).Concat(Forwarders).ToHashSet(StringComparer.Ordinal);

        var unnamed = pages.Where(p => !known.Contains(p)).ToList();
        var missing = known.Where(p => !File.Exists(Path.Combine(root, p))).ToList();

        Assert.True(unnamed.Count == 0, "Seiten im alten Stil: " + string.Join(", ", unnamed));
        Assert.True(missing.Count == 0, "Gelistet, aber nicht vorhanden: " + string.Join(", ", missing));
    }
}

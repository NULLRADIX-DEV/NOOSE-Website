using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>"Mehr" on the other records keeps every action behind its check.</summary>
public sealed class RecordActionsScanTests
{
    private const string Shared = "Common/Nr/RecordActions.razor";
    private const string Operation = "Pages/Operations/OperationDetail.razor";

    private static string Source(string file, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..",
            "NOOSE-Website", "Components", file)));

    private static string Block(string source, string policy, string context)
    {
        var match = Regex.Match(source,
            $@"<AuthorizeView Policy=""@{Regex.Escape(policy)}"" Context=""{context}"">[\s\S]*?</AuthorizeView>");
        Assert.True(match.Success, $"{context}: no {policy} check");
        return match.Value;
    }

    [Theory]
    [InlineData(Shared, "Policies.WriteAccess", "haupt", "/bearbeiten")]
    [InlineData(Shared, "AgingPolicy", "alterung", "ToggleAging")]
    [InlineData(Shared, "Policies.WriteAccess", "freigabe", "<PartnerShareButton ")]
    [InlineData(Shared, "Policies.WriteAccess", "ablegen", "@onclick=\"Archive\"")]
    [InlineData(Shared, "DeletePolicy", "loeschen", "@onclick=\"Delete\"")]
    [InlineData(Operation, "Policies.WriteAccess", "bearbeiten", "/bearbeiten")]
    [InlineData(Operation, "Policies.Leadership", "alterung", "ToggleAgingAsync")]
    [InlineData(Operation, "Policies.WriteAccess", "freigabe", "<PartnerShareButton ")]
    [InlineData(Operation, "Policies.WriteAccess", "ablegen", "ArchiveAsync")]
    [InlineData(Operation, "Policies.Leadership", "loeschen", "DeleteAsync")]
    public void An_action_keeps_its_policy(string file, string policy, string context, string action)
        => Assert.Contains(action, Block(Source(file), policy, context), StringComparison.Ordinal);

    [Theory]
    [InlineData(Shared, "IsPartner")]
    [InlineData(Operation, "_isPartner")]
    public void Following_tasks_and_sharing_stay_internal(string file, string partner)
    {
        var source = Source(file);
        var internalOnly = string.Concat(Regex.Matches(source, $@"(?m)^(?<in> *)@if \(!{partner}\)\r?\n\k<in>\{{[\s\S]*?^\k<in>\}}")
            .Select(m => m.Value));

        Assert.All(new[] { "<FollowButton ", "<JobCreateButton ", "<ChannelShareButton " }, tag =>
        {
            Assert.Contains(tag, internalOnly, StringComparison.Ordinal);
            Assert.Equal(Regex.Matches(source, tag).Count, Regex.Matches(internalOnly, tag).Count);
        });
    }

    [Theory]
    [InlineData(Shared, @"@if \(!IsPartner && User\.MayWrite\(\) && Header is not null\)\s*\{[^}]*EditTags")]
    [InlineData(Operation, @"@if \(!_isPartner && _user\.MayWrite\(\) && _header is not null\)\s*\{[^}]*EditTagsAsync")]
    [InlineData(Shared, @"@if \(MayInline\)\s*\{[^}]*EditClearance")]
    [InlineData(Operation, @"@if \(_mayInline\)\s*\{[^}]*EditClearanceAsync")]
    [InlineData(Operation, @"_mayInline && _operation is not null \? [^;]*StatusMenu")]
    public void An_action_keeps_its_condition(string file, string pattern)
        => Assert.Matches(pattern, Source(file));

    [Theory]
    [InlineData("Records/Nr/FileRecordFrame.razor", "DeletePolicy=\"@Kind.DeletePolicy\"")]
    [InlineData("Records/Nr/FileRecordFrame.razor", "AgingPolicy=\"@Kind.AgingPolicy\"")]
    [InlineData("Records/Nr/FileRecordFrame.razor", "IsPartner=\"_isPartner\"")]
    [InlineData("Organisations/Nr/OrgRecordFrame.razor", "IsPartner=\"_isPartner\"")]
    [InlineData("Pages/Taskforces/TaskforceDetail.razor", "IsPartner=\"_isPartner\"")]
    [InlineData("Pages/DrugRoutes/DrugRouteDetail.razor", "string DeletePolicy => Policies.LeadershipWrite;")]
    [InlineData("Pages/DrugRoutes/DrugRouteDetail.razor", "string AgingPolicy => Policies.LeadershipWrite;")]
    [InlineData("Pages/Cases/CaseDetail.razor", "string DeletePolicy => Policies.Leadership;")]
    [InlineData("Pages/Cases/CaseDetail.razor", "string AgingPolicy => Policies.Leadership;")]
    public void A_host_passes_its_checks_on(string file, string passed)
        => Assert.Contains(passed, Source(file), StringComparison.Ordinal);

    [Theory]
    [InlineData("Genehmigen")]
    [InlineData("Ablehnen")]
    [InlineData("Auflösen")]
    public void A_taskforce_decision_stays_with_the_leadership(string label)
        => Assert.Contains($">{label}</button>",
            Block(Source("Pages/Taskforces/TaskforceDetail.razor"), "Policies.Leadership", "genehmigung"), StringComparison.Ordinal);
}

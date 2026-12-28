using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Components;

/// <summary>The pages of the Administration and the personal pages keep every action behind its check.</summary>
public sealed class OwnPagesScanTests
{
    private static string Web([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Read(string path) => File.ReadAllText(Path.Combine(Web(), path)).ReplaceLineEndings("\n");

    [Fact]
    public void Every_drawing_of_the_scenes_is_registered()
    {
        var stage = Read("wwwroot/nr/buehne.js");
        Assert.Contains("...VERWALTUNG,", stage, StringComparison.Ordinal);
        Assert.Contains("...EIGENES,", stage, StringComparison.Ordinal);

        Drawn("wwwroot/nr/verwaltung-bilder.js", WorkspaceScenes.Pigeonholes([1, 2]), WorkspaceScenes.Scale(DisciplinaryStatus.Open),
            WorkspaceScenes.Dome(DateTime.UtcNow, DateTime.UtcNow.AddDays(3), false, DateTime.UtcNow));
        Drawn("wwwroot/nr/eigenes-bilder.js", OwnScenes.Bell(3), OwnScenes.Word("7", "Punkte"));
    }

    private static void Drawn(string script, params Scene[] scenes)
    {
        var drawings = Read(script);
        Assert.All(scenes, scene => Assert.Contains($"export function {Regex.Match(scene.ToAttribute(), "\"bild\":\"([a-z]+)\"").Groups[1].Value}(", drawings, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Workspace/Nr/RelationshipList.razor", "_mayWrite = User.MayAdministrationWrite();")]
    [InlineData("Workspace/Nr/MemberList.razor", "_mayPlace = User.MayStaffingWrite();")]
    [InlineData("Workspace/Nr/WorkspaceInfo.razor", "_mayWrite = User.MayAdministrationWrite();")]
    [InlineData("Workspace/Nr/ReferenceList.razor", "ServiceReferenceRules.MayIssue(User, row.AgentId)")]
    [InlineData("Workspace/Nr/ProceedingList.razor", "!Closed && User.MayAdministrationWrite()")]
    [InlineData("Workspace/Nr/InquiryList.razor", "ParliamentRules.MayFile(User)")]
    [InlineData("Workspace/Nr/ProposalList.razor", "DecorationProposalRules.MayDecide(User, row.AgentId)")]
    [InlineData("Workspace/Nr/TransferList.razor", "TransferRules.MayDecide(User, row.AgentId)")]
    [InlineData("Workspace/Nr/TransferList.razor", "TransferRules.MayHear(User, row.AgentId)")]
    [InlineData("Own/Nr/ReportCase.razor", "private bool MayDecide => User.IsLeadership() && User.MayWrite();")]
    [InlineData("Own/Nr/ReportCase.razor", "private bool MayDelete => User.MayWrite() && (User.IsLeadership() || _row?.AgentId == User.GetAgentId());")]
    [InlineData("Own/Nr/ReportForm.razor", "@if (User.MayWrite())")]
    [InlineData("Pages/Account/MyProfil.razor", "ServiceIdRules.IsHolder(agent) && ServiceIdRules.MayPrint(_user, agent.Id)")]
    public void Actions_stay_behind_their_check(string file, string check)
        => Assert.Contains(check, Read(Path.Combine("Components", file)), StringComparison.Ordinal);

    [Fact]
    public void No_address_or_key_of_a_push_device_reaches_the_page()
    {
        // the fingerprint is only compared
        var panel = Read("Components/Pages/Account/Shared/PushDevicePanel.razor");
        var markup = panel[..panel.IndexOf("@code {", StringComparison.Ordinal)];

        Assert.DoesNotMatch(@"device\.(Endpoint\b|P256dh|Auth)", markup);
        Assert.DoesNotMatch(@">\s*@device\.EndpointHash", markup);
    }
}

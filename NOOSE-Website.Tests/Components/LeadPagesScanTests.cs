using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Components;

/// <summary>The leadership pages keep every action behind its check and nothing of the old frame.</summary>
public sealed class LeadPagesScanTests
{
    private const string Desk = "Components/LeadDesk/Nr/";

    private static string Web([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Read(string path) => File.ReadAllText(Path.Combine(Web(), path)).ReplaceLineEndings("\n");

    [Fact]
    public void No_page_of_the_area_uses_the_old_blocks()
    {
        string[] old = ["<MudTabs", "<MudPaper", "<MudTable", "<MudSimpleTable", "<MudDataGrid", "<MudAlert", "<StatTile", "<PageHeader", "<RecordHead", "<RecordSection", "<MudIcon", "<MudText ", "<MudButton"];
        var files = Directory.GetFiles(Path.Combine(Web(), Desk), "*.razor")
            .Concat(new[] { "Admin/Shares", "Admin/Agents", "Admin/Trash", "Followups/FollowupBacklogPage", "Tickets/TicketsInbox", "Tickets/TicketsDetail" }
                .Select(p => Path.Combine(Web(), $"Components/Pages/{p}.razor")))
            .ToList();

        Assert.True(files.Count >= 20, $"only {files.Count} files found");
        Assert.Empty(files.SelectMany(f => old.Where(File.ReadAllText(f).Contains).Select(o => $"{Path.GetFileName(f)}: {o}")));
    }

    [Theory]
    [InlineData("Components/Pages/Admin/Shares.razor", "@attribute [Authorize(Policy = Policies.HighestClassificationPage)]")]
    [InlineData("Components/Pages/Admin/Agents.razor", "@attribute [Authorize(Policy = Policies.LeadershipPage)]")]
    [InlineData("Components/Pages/Admin/Trash.razor", "@attribute [Authorize(Policy = Policies.LeadershipPage)]")]
    [InlineData("Components/Pages/Followups/FollowupBacklogPage.razor", "@attribute [Authorize(Policy = Policies.LeadershipPage)]")]
    [InlineData("Components/Pages/Tickets/TicketsInbox.razor", "@attribute [Authorize(Policy = Policies.InternalAgent)]")]
    [InlineData("Components/Pages/Tickets/TicketsDetail.razor", "@attribute [Authorize(Policy = Policies.InternalAgent)]")]
    public void A_page_keeps_its_policy(string page, string policy)
        => Assert.Contains(policy, Read(page), StringComparison.Ordinal);

    [Theory]
    [InlineData(Desk + "AccountPage.razor", "_rights.Unblock", "UnblockAsync(account)")]
    [InlineData(Desk + "AccountPage.razor", "_rights.Affiliation", "MoveAsync(account)")]
    [InlineData(Desk + "AccountPage.razor", "_rights.Block", "BlockAsync(account)")]
    [InlineData(Desk + "AccountPage.razor", "_rights.Delete", "DeleteAsync(account)")]
    [InlineData(Desk + "AccountPage.razor", "ClearanceGrantDialog.Offers(User, account)", "GrantAsync(account)")]
    [InlineData(Desk + "TicketList.razor", "User.MayWrite()", "OpenAsync")]
    [InlineData("Components/Pages/Tickets/TicketsDetail.razor", "_rights.Handle", "ToCaseAsync")]
    [InlineData("Components/Pages/Tickets/TicketsDetail.razor", "_rights.Handle", "DeleteAsync")]
    [InlineData("Components/Pages/Tickets/TicketsDetail.razor", "_rights.Handle", "AssignToAsync")]
    public void An_action_keeps_its_check(string page, string check, string action)
        => Assert.Matches($@"@?if \({Regex.Escape(check)}\)\n\s*\{{[^}}]*(\{{[^}}]*\}}[^}}]*)*{Regex.Escape(action)}", Read(page));

    [Fact]
    public void The_queue_answers_only_while_nothing_closes_it_and_reads_the_rest_for_the_leadership_only()
    {
        var page = Read("Components/Pages/Admin/Shares.razor");

        Assert.True(page.IndexOf("@if (item.Closed is { } closed)", StringComparison.Ordinal) < page.IndexOf("AnswerAsync(item, true)", StringComparison.Ordinal));
        var gate = page.IndexOf("if (_user.IsLeadership())", StringComparison.Ordinal);
        Assert.All(new[] { "GetPendingAsync()", "GetPendingNameChangesAsync", "GetPendingAvatarsAsync", "GetRequestedAsync", "GetPendingPartnerInquiriesAsync", "WarrantService.GetPendingAsync" },
            call => Assert.True(page.IndexOf(call, StringComparison.Ordinal) > gate, call));
        // this one would set a classification on the target of a wanted notice
        Assert.Single(Regex.Matches(page, @"RequestService\.DecideAsync\("));
    }

    [Fact]
    public void The_dangerous_steps_ask_as_before()
    {
        var account = Read(Desk + "AccountPage.razor");

        Assert.Contains("confirmPhrase: name", account, StringComparison.Ordinal);
        Assert.Contains("Der Account wird unwiderruflich gelöscht.", account, StringComparison.Ordinal);
        Assert.Contains("Die Sperre beendet alle laufenden Sitzungen des Agents sofort (Kill-Switch).", account, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(account, "EvaluationOverridePrompt.RunAsync|AgentService.RankChangeAsync").Count);
    }

    [Fact]
    public void The_citizen_never_gets_a_note_and_the_field_says_who_reads()
    {
        var thread = Read(Desk + "TicketThread.razor");

        Assert.Matches(@"if \(IsInternal\)\n\s*\{\n\s*await Tickets\.PostInternalNoteAsync", thread);
        Assert.True(thread.IndexOf("@_reader.Mark", StringComparison.Ordinal) < thread.IndexOf("<MentionInput @ref=\"_noteInput\"", StringComparison.Ordinal));
        var page = Read("Components/Pages/Tickets/TicketsDetail.razor");
        Assert.Matches(@"Audience=""TicketMessageAudience\.Buerger""[^/]*CanWrite=""@_rights\.Handle""", page);
        Assert.Matches(@"Audience=""TicketMessageAudience\.Intern"" CanWrite=""@_rights\.Note""", page);
    }

    [Fact]
    public void Every_drawing_of_the_scenes_is_registered()
    {
        var drawings = Read("wwwroot/nr/leitung-bilder.js");

        Assert.Contains("...LEITUNG,", Read("wwwroot/nr/buehne.js"), StringComparison.Ordinal);
        Assert.All(new[] { LeadScenes.Glass(TimeSpan.FromHours(3)), LeadScenes.Bin(4, 1), LeadScenes.Backlog([("Heute", 2)]), LeadScenes.Rest }, scene =>
            Assert.Contains($"export function {Regex.Match(scene.ToAttribute(), "\"bild\":\"([a-z]+)\"").Groups[1].Value}(", drawings, StringComparison.Ordinal));
    }

    [Fact]
    public void Only_a_writer_brings_something_back()
        => Assert.Contains("_mayRestore = User.MayWrite();", Read(Desk + "TrashList.razor"), StringComparison.Ordinal);
}

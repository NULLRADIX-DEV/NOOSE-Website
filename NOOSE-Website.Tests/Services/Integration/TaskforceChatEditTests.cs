using System.Security.Claims;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Taskforces;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Who may change a chat message, what is kept of it and who may look at that.</summary>
public sealed class TaskforceChatEditTests : IDisposable
{
    private static readonly DateTime Written = new(2026, 12, 27, 9, 0, 0, DateTimeKind.Utc);

    private readonly SqliteTestContext _ctx = new();
    private readonly TaskforceChatBroadcaster _broadcaster = new();
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly TaskforceChatService _chat;

    public TaskforceChatEditTests()
    {
        _chat = new TaskforceChatService(_ctx.Factory, _broadcaster, _notifications);
        using var db = _ctx.NewContext();
        db.Taskforces.Add(new Taskforce { Id = "tf", Name = "Hafen", CaseNumber = "FIB-TF-1", Scope = TaskforceScope.CrossAgency });
        db.TaskforcePartnerAgencies.Add(new TaskforcePartnerAgency { TaskforceId = "tf", Agency = PartnerAgency.LSPD });
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Taskforce), EntityId = "tf", Agency = PartnerAgency.LSPD });
        db.TaskforceAgents.AddRange(new TaskforceAgent { TaskforceId = "tf", AgentId = "author" }, new TaskforceAgent { TaskforceId = "tf", AgentId = "other" });
        db.TaskforceMessages.AddRange(Message("mine", "author", "Um zehn am Pier."), Message("theirs", "partner", "Wir kommen."), Message("nobody", null, "Alt."));
        db.SaveChanges();
    }

    public void Dispose() => _ctx.Dispose();

    private static TaskforceMessage Message(string id, string? by, string text)
        => new() { Id = id, TaskforceId = "tf", Text = text, AuthorName = "Falke", CreatedAt = Written, CreatedById = by };

    private static ClaimsPrincipal Agent(string id) => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).WithCodename("Falke").Build();

    private static ClaimsPrincipal Lead(string id = "lead") => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SectionChief).Build();

    // outranks leadership
    private static ClaimsPrincipal Supervision(string id = "watch") => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Director).AsTeamLead().Build();

    private static ClaimsPrincipal Partner(string id = "partner") => ClaimsPrincipalBuilder.Agent(id).AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build();

    private string TextOf(string id)
    {
        using var db = _ctx.NewContext();
        return db.TaskforceMessages.IgnoreQueryFilters().Single(m => m.Id == id).Text;
    }

    private async Task RefusedAsync(string id, ClaimsPrincipal actor)
    {
        var before = TextOf(id);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _chat.EditAsync(id, "Anders", actor));
        Assert.Equal(before, TextOf(id));
        await using var db = _ctx.NewContext();
        Assert.False(await db.TaskforceMessageVersions.AnyAsync());
    }

    [Fact]
    public async Task The_author_changes_the_message_and_the_wording_before_is_kept()
    {
        await _chat.EditAsync("mine", "  Um elf am Pier.  ", Agent("author"));
        await _chat.EditAsync("mine", "Um zwölf am Pier.", Agent("author"));

        Assert.Equal("Um zwölf am Pier.", TextOf("mine"));
        var versions = await _chat.GetVersionsAsync("mine", Lead());
        Assert.Equal(["Um zwölf am Pier.", "Um elf am Pier.", "Um zehn am Pier."], versions.Select(v => v.Text).ToArray());
        Assert.Null(versions[0].ReplacedAt);
        Assert.Equal(Written, versions[2].WrittenAt);
        Assert.Equal(versions[2].ReplacedAt, versions[1].WrittenAt);
        Assert.Equal(versions[1].ReplacedAt, versions[0].WrittenAt);
        Assert.NotNull((await _chat.GetMessageAsync("mine", ViewerScope.From(Agent("other"))))!.ModifiedAt);
    }

    [Fact]
    public Task Another_member_changes_nothing() => RefusedAsync("mine", Agent("other"));

    [Fact]
    public Task The_leadership_never_restates_a_foreign_message() => RefusedAsync("mine", Lead());

    [Fact]
    public Task The_read_only_supervision_changes_nothing_not_even_as_author() => RefusedAsync("mine", Supervision("author"));

    [Fact]
    public Task A_partner_changes_no_foreign_message() => RefusedAsync("mine", Partner());

    /// <summary>Through the write barrier, which knows a partner only by the rows it created.</summary>
    [Fact]
    public async Task A_partner_changes_the_own_message_and_still_retracts_none()
    {
        var chat = Guarded(new CurrentUserInfo("partner", "Ward", false, true, false));

        await chat.EditAsync("theirs", "Wir kommen zu zweit.", Partner());

        Assert.Equal("Wir kommen zu zweit.", TextOf("theirs"));
        Assert.Equal(["Wir kommen zu zweit.", "Wir kommen."], (await chat.GetVersionsAsync("theirs", Partner())).Select(v => v.Text).ToArray());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => chat.DeleteAsync("theirs", Partner()));
    }

    private TaskforceChatService Guarded(CurrentUserInfo user)
        => new(new TestDbContextFactory(AuditChain.Options(_ctx, new AuditChain.FixedUser(user))), _broadcaster, _notifications);

    [Fact]
    public Task The_demo_visitor_changes_nothing()
        => RefusedAsync("mine", ClaimsPrincipalBuilder.Agent("author").WithRank(Rank.Director).AsDemo().Build());

    [Fact]
    public Task A_message_without_an_author_belongs_to_nobody() => RefusedAsync("nobody", Lead());

    [Fact]
    public async Task Whoever_left_the_taskforce_no_longer_changes_the_own_message()
    {
        await using (var db = _ctx.NewContext())
        {
            db.TaskforceAgents.Remove(await db.TaskforceAgents.SingleAsync(a => a.AgentId == "author"));
            await db.SaveChangesAsync();
        }

        await RefusedAsync("mine", Agent("author"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task An_empty_text_is_refused(string? text)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _chat.EditAsync("mine", text!, Agent("author")));
        Assert.Equal("Um zehn am Pier.", TextOf("mine"));
    }

    [Fact]
    public async Task A_text_beyond_the_column_is_refused_in_words()
        => await Assert.ThrowsAsync<InvalidOperationException>(() => _chat.EditAsync("mine", new string('a', TaskforceChatRules.MaxLength + 1), Agent("author")));

    [Fact]
    public async Task The_same_text_leaves_no_trace()
    {
        var heard = new List<ChatChange>();
        _broadcaster.Changed += heard.Add;

        await _chat.EditAsync("mine", "Um zehn am Pier. ", Agent("author"));

        Assert.Empty(heard);
        Assert.Empty(await _chat.GetVersionsAsync("mine", Lead()));
    }

    [Fact]
    public async Task Everybody_hears_of_it_and_no_counter_moves()
    {
        var (changes, rooms) = (new List<ChatChange>(), new List<string>());
        _broadcaster.Changed += changes.Add;
        _broadcaster.Modified += rooms.Add;

        await _chat.EditAsync("mine", "Um elf am Pier.", Agent("author"));

        Assert.Equal([new ChatChange("tf", ChatChangeKind.Edited, "mine")], changes.ToArray());
        Assert.Empty(rooms);
        await _notifications.Received(1).NotifyMentionedDeltaAsync("Um zehn am Pier.", "Um elf am Pier.", Arg.Any<string>(), "/taskforces/tf",
            nameof(Taskforce), "tf", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>(), Arg.Any<string?>());
        await _notifications.DidNotReceiveWithAnyArgs().NotifyManyAsync(default!, default, default!, default, default, default);
    }

    [Fact]
    public async Task Only_the_author_and_the_leadership_see_what_stood_there_before()
    {
        await _chat.EditAsync("mine", "Um elf am Pier.", Agent("author"));

        foreach (var reader in new[] { Agent("other"), Supervision(), Partner() })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _chat.GetVersionsAsync("mine", reader));
        }
        Assert.Equal(2, (await _chat.GetVersionsAsync("mine", Lead())).Count);
        Assert.Equal(2, (await _chat.GetVersionsAsync("mine", Agent("author"))).Count);
    }

    [Fact]
    public async Task A_retracted_message_shows_no_history_and_takes_no_change()
    {
        await _chat.EditAsync("mine", "Um elf am Pier.", Agent("author"));
        await using (var db = _ctx.NewContext())
        {
            (await db.TaskforceMessages.SingleAsync(m => m.Id == "mine")).IsDeleted = true;
            await db.SaveChangesAsync();
        }

        Assert.Empty(await _chat.GetVersionsAsync("mine", Lead()));
        Assert.Null(await _chat.GetMessageAsync("mine", ViewerScope.From(Lead())));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _chat.EditAsync("mine", "Doch noch", Agent("author")));
    }

    [Fact]
    public async Task One_message_follows_the_visibility_of_its_taskforce()
    {
        Assert.NotNull(await _chat.GetMessageAsync("mine", ViewerScope.From(Agent("other"))));
        Assert.NotNull(await _chat.GetMessageAsync("mine", ViewerScope.From(Partner())));
        Assert.Null(await _chat.GetMessageAsync("mine", ViewerScope.From(Agent("stranger"))));
    }

    [Fact]
    public async Task The_protocol_records_the_change_but_no_wording()
    {
        var chat = Guarded(new CurrentUserInfo("author", "Falke", false, false, false));

        await chat.EditAsync("mine", "Um elf am Pier.", Agent("author"));

        await using var db = _ctx.NewContext();
        var row = await db.AuditLogs.SingleAsync(a => a.EntityType == nameof(TaskforceMessage));
        Assert.Equal(AuditAction.Modified, row.Action);
        Assert.DoesNotContain("Pier", row.ChangesJson ?? string.Empty);
        Assert.False(await db.AuditLogs.AnyAsync(a => a.EntityType == nameof(TaskforceMessageVersion)));
    }
}

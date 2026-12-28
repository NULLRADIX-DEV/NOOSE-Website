using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Taskforces;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>What the taskforce pages get for a partner, a stranger and a reader.</summary>
public sealed class TaskforceRecordAccessTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static ClaimsPrincipal Member()
        => ClaimsPrincipalBuilder.Agent("mem").WithRank(Rank.Trainee).Build();

    private static ClaimsPrincipal Stranger()
        => ClaimsPrincipalBuilder.Agent("stranger").WithRank(Rank.Trainee).Build();

    private static ClaimsPrincipal Reader()
        => ClaimsPrincipalBuilder.Agent("sup").WithRank(Rank.Trainee).AsTeamLead().Build();

    private static ClaimsPrincipal Partner()
        => ClaimsPrincipalBuilder.Agent("pa").AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build();

    // a cross-agency taskforce the partner's agency takes part in
    private static async Task SeedAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.Users.AddRange(Seed.Agent("mem", Rank.Trainee), Seed.Agent("stranger", Rank.Trainee));
        db.Taskforces.Add(new Taskforce
        {
            Id = "tf", Name = "Hafen", CaseNumber = "FIB-TF-1", Scope = TaskforceScope.CrossAgency,
        });
        db.TaskforcePartnerAgencies.Add(new TaskforcePartnerAgency { TaskforceId = "tf", Agency = PartnerAgency.LSPD });
        db.TaskforceAgents.Add(new TaskforceAgent { TaskforceId = "tf", AgentId = "mem", CreatedAt = Now.AddDays(-5) });
        db.TaskforceMessages.Add(new TaskforceMessage
        {
            TaskforceId = "tf", Text = "Lage", AuthorName = "Wolf", CreatedAt = Now.AddDays(-1), CreatedById = "stranger",
        });
        db.Jobs.Add(new Job
        {
            Id = "job", CaseNumber = "A-1", Title = "Bericht", Status = JobStatus.Open, DueDate = Now.AddDays(-3),
        });
        db.Links.Add(new Link { SourceType = nameof(Job), SourceId = "job", TargetType = nameof(Taskforce), TargetId = "tf" });
        await db.SaveChangesAsync();
    }

    private static RecordUrgencyService Urgency(SqliteTestContext ctx)
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var policy = new PartnerVisibilityPolicyService(ctx.Factory, new PartnerUnitService(ctx.Factory, cache), cache,
            new PartnerReleaseGeneration());
        return new RecordUrgencyService(ctx.Factory, policy, Substitute.For<IAccessLogService>(),
            Substitute.For<ITimelineService>(), Substitute.For<IPublicWantedService>());
    }

    private static TaskforceChatService Chat(SqliteTestContext ctx)
        => new(ctx.Factory, new TaskforceChatBroadcaster(), Substitute.For<INotificationService>());

    [Fact]
    public async Task A_member_gets_the_overdue_task_and_the_unread_count()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        var lines = await Urgency(ctx).GetWithNewsAsync(nameof(Taskforce), "tf", Member(), null);

        Assert.Equal("/aufgaben/job", Assert.Single(lines).Href);
        Assert.Equal(1, (await Chat(ctx).GetReadStateAsync("tf", Member())).Unread);
    }

    [Fact]
    public async Task An_agent_who_is_not_assigned_gets_nothing()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        Assert.Empty(await Urgency(ctx).GetWithNewsAsync(nameof(Taskforce), "tf", Stranger(), null));
        Assert.Empty(await Chat(ctx).GetMessagesAsync("tf", ViewerScope.From(Stranger())));
        Assert.Equal(TaskforceReadState.None, await Chat(ctx).GetReadStateAsync("tf", Stranger()));
    }

    [Fact]
    public async Task A_partner_of_a_participating_agency_gets_nothing_without_a_release()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        Assert.Empty(await Urgency(ctx).GetWithNewsAsync(nameof(Taskforce), "tf", Partner(), null));
        Assert.Empty(await Chat(ctx).GetMessagesAsync("tf", ViewerScope.From(Partner())));
        Assert.Empty(await Chat(ctx).GetUnreadAsync(Partner()));
    }

    [Fact]
    public async Task A_released_partner_reads_the_chat_but_no_task_and_no_counter()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        await using (var db = ctx.NewContext())
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Taskforce), EntityId = "tf", Agency = PartnerAgency.LSPD });
            await db.SaveChangesAsync();
        }

        var lines = await Urgency(ctx).GetWithNewsAsync(nameof(Taskforce), "tf", Partner(), null);

        Assert.DoesNotContain(lines, l => l.Href?.StartsWith("/aufgaben", StringComparison.Ordinal) == true);
        Assert.Single(await Chat(ctx).GetMessagesAsync("tf", ViewerScope.From(Partner())));
        Assert.Equal(TaskforceReadState.None, await Chat(ctx).GetReadStateAsync("tf", Partner()));
    }

    [Fact]
    public async Task Someone_who_only_reads_has_no_counter()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        Assert.Equal(TaskforceReadState.None, await Chat(ctx).GetReadStateAsync("tf", Reader()));
        Assert.Empty(await Chat(ctx).GetUnreadAsync(Reader()));
    }
}

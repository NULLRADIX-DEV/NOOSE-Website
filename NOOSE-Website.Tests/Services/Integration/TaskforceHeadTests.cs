using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for the taskforce head and part loaders over in-memory SQLite.</summary>
public sealed class TaskforceHeadTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private TaskforceService NewService()
        => new(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<INotificationService>());

    private void SeedFull(string id, Action<Taskforce>? configure = null)
    {
        using var db = _ctx.NewContext();
        var taskforce = new Taskforce
        {
            Id = id,
            CaseNumber = "FIB-TF-2026-" + id,
            Name = "Volle Taskforce",
            Purpose = "Zweck",
            Remarks = "Bemerkung",
            Scope = TaskforceScope.CrossAgency,
            Status = TaskforceStatus.Approved,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        taskforce.PartnerAgencies.Add(new TaskforcePartnerAgency { Id = id + "-pa", TaskforceId = id, Agency = PartnerAgency.LSPD, CreatedById = "creator", CreatedAt = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), ModifiedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc), ModifiedById = "modifier" });
        configure?.Invoke(taskforce);
        db.Taskforces.Add(taskforce);
        db.SaveChanges();
    }

    private void SeedMember(string id, string agentId, TaskforceRole role = TaskforceRole.Member)
    {
        using var db = _ctx.NewContext();
        if (!db.Users.Any(u => u.Id == agentId))
        {
            db.Users.Add(Seed.Agent(agentId));
        }
        db.TaskforceAgents.Add(new TaskforceAgent { TaskforceId = id, AgentId = agentId, Role = role });
        db.SaveChanges();
    }

    private TaskforceChatService NewChat()
        => new(_ctx.Factory, new TaskforceChatBroadcaster(), Substitute.For<INotificationService>());

    private void SeedUnreadChat(string id, string readerId)
    {
        using var db = _ctx.NewContext();
        if (!db.Users.Any(u => u.Id == readerId))
        {
            db.Users.Add(Seed.Agent(readerId));
        }
        db.TaskforceAgents.Add(new TaskforceAgent
        {
            TaskforceId = id, AgentId = readerId, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            LastReadAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
        });
        db.TaskforceMessages.Add(new TaskforceMessage
        {
            TaskforceId = id, Text = "ungelesen", AuthorName = "Wolf", CreatedById = "lead-1",
            CreatedAt = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc),
        });
        db.SaveChanges();
    }

    private void SeedShare(string id, PartnerAgency agency)
    {
        using var db = _ctx.NewContext();
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Taskforce), EntityId = id, Agency = agency });
        db.SaveChanges();
    }

    private static ViewerScope NonMember() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("r2").WithRank(Rank.Trainee).Build());
    private static ViewerScope Member() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("mem").WithRank(Rank.Trainee).Build());
    private static ViewerScope Leadership() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());
    private static ViewerScope Aufsicht() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("sup").AsTeamLead().WithRank(Rank.Trainee).Build());
    private static ViewerScope Partner() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("pa").AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build());

    public static TheoryData<string, string> Matrix()
    {
        var data = new TheoryData<string, string>();
        foreach (var viewer in new[] { "non-member", "member", "leadership", "aufsicht", "partner-released", "partner-unreleased" })
        {
            foreach (var kind in new[] { "visible", "classified", "deleted", "unknown" })
            {
                data.Add(viewer, kind);
            }
        }
        return data;
    }

    private (ViewerScope Scope, string Id) Arrange(string viewer, string kind)
    {
        SeedFull("t-visible");
        SeedFull("t-classified", x => x.IsClassified = true);
        SeedFull("t-deleted", x => x.IsDeleted = true);
        foreach (var id in new[] { "t-visible", "t-classified", "t-deleted" })
        {
            SeedMember(id, "mem");
        }
        SeedShare("t-visible", PartnerAgency.LSPD);
        var scope = viewer switch
        {
            "member" => Member(),
            "leadership" => Leadership(),
            "aufsicht" => Aufsicht(),
            "partner-unreleased" => ViewerScope.From(ClaimsPrincipalBuilder.Agent("pb").AsPartner(PartnerAgency.LSMD, PartnerRank.Member).Build()),
            "partner-released" => Partner(),
            _ => NonMember(),
        };
        return (scope, kind == "unknown" ? "t-missing" : "t-" + kind);
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Head_is_null_exactly_when_detail_is_null(string viewer, string kind)
    {
        var (scope, id) = Arrange(viewer, kind);
        var svc = NewService();

        var detail = await svc.GetDetailAsync(id, scope.MayAllTaskforces, scope.MeId,
            partnerAgency: scope.PartnerAgency, partnerAgentId: scope.MeId);
        var head = await svc.GetHeadAsync(id, scope);

        Assert.Equal(detail is null, head is null);
        if (head is not null)
        {
            Assert.Equal(detail!.Id, head.Id);
        }
    }

    [Theory]
    [InlineData("non-member")]
    [InlineData("deleted")]
    [InlineData("unknown")]
    [InlineData("partner-unreleased")]
    public async Task Hidden_record_yields_nothing_from_every_part(string kind)
    {
        SeedFull("t-closed");
        SeedFull("t-deleted", x => x.IsDeleted = true);
        SeedFull("t-open");
        foreach (var id in new[] { "t-closed", "t-deleted", "t-open" })
        {
            SeedMember(id, "lead-1", TaskforceRole.LeadInvestigator);
        }
        // the actor is a member with unread messages, so only the visibility gate can keep the chat part empty
        SeedUnreadChat("t-deleted", "lead");
        var (actor, id2) = kind switch
        {
            "non-member" => (ClaimsPrincipalBuilder.Agent("r2").WithRank(Rank.Trainee).Build(), "t-closed"),
            "deleted" => (ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build(), "t-deleted"),
            "unknown" => (ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build(), "t-missing"),
            _ => (ClaimsPrincipalBuilder.Agent("pa").AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build(), "t-open"),
        };
        var scope = ViewerScope.From(actor);
        var svc = NewService();

        Assert.Null(await svc.GetHeadAsync(id2, scope));
        Assert.Null(await svc.GetBodyAsync(id2, scope));
        Assert.Empty(await svc.GetLeadAsync(id2, scope));
        Assert.Equal(0, (await NewChat().GetReadStateAsync(id2, actor)).Unread);
    }

    [Fact]
    public async Task Visible_record_yields_every_part()
    {
        SeedFull("t-open");
        SeedMember("t-open", "lead-1", TaskforceRole.LeadInvestigator);
        SeedMember("t-open", "mem");
        var svc = NewService();

        Assert.Single(await svc.GetLeadAsync("t-open", Leadership()));
        Assert.Single(await svc.GetLeadAsync("t-open", Member()));
    }

    [Fact]
    public async Task Chat_read_state_counts_unread_for_a_member_of_a_visible_record()
    {
        // positive control for the hidden matrix: the same setup does yield an unread count when the record is visible
        SeedFull("t-open");
        SeedUnreadChat("t-open", "lead");
        var actor = ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

        Assert.Equal(1, (await NewChat().GetReadStateAsync("t-open", actor)).Unread);
    }

    [Fact]
    public async Task Head_carries_no_long_text()
    {
        SeedFull("t-open");

        var head = await NewService().GetHeadAsync("t-open", Leadership());

        Assert.NotNull(head);
        Assert.Null(head.Purpose);
        Assert.Null(head.Remarks);
        Assert.Equal("Volle Taskforce", head.Name);
        Assert.Single(head.PartnerAgencies);
    }

    [Fact]
    public async Task Head_plus_body_equals_detail()
    {
        SeedFull("t-open", x =>
        {
            x.IsArchived = true;
            x.ArchivedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
            x.ArchivedById = "arch";
            x.ArchiveReason = "Grund";
            x.ModifiedAt = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            x.ModifiedById = "mod";
            x.CreatedById = "cre";
            x.AgingDisabled = true;
            x.IsClassified = true;
        });
        var svc = NewService();
        var scope = Leadership();

        var detail = (await svc.GetDetailAsync("t-open", scope.MayAllTaskforces, scope.MeId))!;
        var head = (await svc.GetHeadAsync("t-open", scope))!;
        var body = (await svc.GetBodyAsync("t-open", scope))!;
        head.Purpose = body.Purpose;
        head.Remarks = body.Remarks;

        HeadAsserts.AllScalarsSeeded(detail, nameof(Taskforce.IsDeleted), nameof(Taskforce.DeletedAt), nameof(Taskforce.DeletedById));
        HeadAsserts.SameProperties(detail, head, nameof(Taskforce));
        Assert.NotNull(detail.Purpose);
    }

    [Fact]
    public async Task Taskforce_open_for_non_member_writes_no_row()
    {
        SeedFull("t-closed");
        SeedMember("t-closed", "mem");
        var svc = NewService();
        var scope = NonMember();

        var result = await OpenService("r2").OpenAsync(nameof(Taskforce), "t-closed", scope, c => svc.GetHeadAsync("t-closed", scope, c));

        Assert.Null(result.Head);
        using var check = _ctx.NewContext();
        Assert.Empty(await check.AccessLogs.ToListAsync());
    }

    [Theory]
    [InlineData("mem")]
    [InlineData("lead")]
    public async Task Taskforce_open_for_member_or_leadership_writes_one_row(string who)
    {
        SeedFull("t-closed");
        SeedMember("t-closed", "mem");
        var svc = NewService();
        var scope = who == "mem" ? Member() : Leadership();

        var result = await OpenService(who).OpenAsync(nameof(Taskforce), "t-closed", scope, c => svc.GetHeadAsync("t-closed", scope, c));

        Assert.NotNull(result.Head);
        using var check = _ctx.NewContext();
        var row = Assert.Single(await check.AccessLogs.ToListAsync());
        Assert.Equal(nameof(Taskforce), row.EntityType);
        Assert.Equal(who, row.AgentId);
    }

    private RecordOpenService OpenService(string agentId)
    {
        var user = Substitute.For<ICurrentUserService>();
        user.GetAsync().Returns(new CurrentUserInfo(agentId, agentId, false, false, false));
        return new RecordOpenService(new AccessLogService(_ctx.Factory, user), _ctx.Factory, new RecordOpenOptions(MaxConcurrency: 1));
    }
}

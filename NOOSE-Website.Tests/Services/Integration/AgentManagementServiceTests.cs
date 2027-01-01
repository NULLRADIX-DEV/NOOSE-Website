using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Agents;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;
using System.Threading.Channels;

namespace NOOSE_Website.Tests.Services.Integration;

public class AgentManagementServiceTests
{
    /// <summary>Remembers what the write paths queue for the role sync; can be told to fail.</summary>
    private sealed class RecordingQueue : IDiscordRoleSyncQueue
    {
        public List<DiscordRoleSyncJob> Jobs { get; } = [];

        public Exception? Fault { get; set; }

        public ChannelReader<DiscordRoleSyncJob> Reader => throw new NotSupportedException();

        public void Enqueue(string agentId) => Add(new AgentJob(agentId, DiscordRoleSyncReason.AgentChanged));

        public void EnqueueDeleted(string discordId, bool isTeamLead)
            => Add(new DeletedJob(discordId, isTeamLead, DiscordRoleSyncReason.AccountDeleted));

        public void EnqueueAll(string reason) => Add(new AllJob(reason));

        public void MarkFullRunStarted() { }

        private void Add(DiscordRoleSyncJob job)
        {
            if (Fault is not null)
            {
                throw Fault;
            }
            Jobs.Add(job);
        }
    }

    private sealed class Fixture : IDisposable
    {
        public required SqliteTestContext Ctx;
        public required AppDbContext Db;
        public required AgentManagementService Svc;
        public required INotificationService Notifications;
        public required IDiscordWebhookService Discord;
        public required RecordingQueue RoleSync;
        public required string AvatarPath;
        public required string Root;
        public void Dispose()
        {
            Db.Dispose();
            Ctx.Dispose();
            try { Directory.Delete(Root, recursive: true); }
            catch (IOException) { /* ignore */ }
            catch (UnauthorizedAccessException) { /* ignore */ }
        }
    }

    private static UserManager<Agent> BuildUserManager(AppDbContext db)
        => new(new UserStore<Agent>(db), Options.Create(new IdentityOptions()),
            new PasswordHasher<Agent>(), Array.Empty<IUserValidator<Agent>>(),
            Array.Empty<IPasswordValidator<Agent>>(), new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), null!, NullLogger<UserManager<Agent>>.Instance);

    private static Fixture Make(string? bootstrapDiscordId = null)
    {
        var ctx = new SqliteTestContext();
        var db = ctx.NewContext();
        var notifications = Substitute.For<INotificationService>();
        var discord = Substitute.For<IDiscordWebhookService>();
        var builder = new ConfigurationBuilder();
        if (bootstrapDiscordId is not null)
        {
            builder.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Bootstrap:AdminDiscordId"] = bootstrapDiscordId,
            });
        }
        // real files on disk: the service deletes superseded pictures, and that is worth asserting
        var root = Path.Combine(Path.GetTempPath(), "noose-avatar-tests", Guid.NewGuid().ToString("N"));
        var env = Substitute.For<IWebHostEnvironment>();
        env.ContentRootPath.Returns(root);
        var uploadOptions = new FileUploadOptions();
        var avatars = new AgentAvatarStorageService(env, Options.Create(uploadOptions), Substitute.For<NOOSE_Website.Services.Images.IImageVariantService>());

        var roleSync = new RecordingQueue();
        var svc = new AgentManagementService(BuildUserManager(db), db, ctx.Factory, notifications,
            discord, builder.Build(), avatars, Substitute.For<IPublicLeadershipPhotoStorageService>(), roleSync);
        return new Fixture
        {
            Ctx = ctx, Db = db, Svc = svc, Notifications = notifications, Discord = discord, RoleSync = roleSync,
            Root = root, AvatarPath = Path.Combine(root, uploadOptions.AvatarsPath),
        };
    }

    private static MemoryStream Image(int bytes = 32) => new(new byte[bytes]);

    private static void Persist(SqliteTestContext ctx, params Agent[] agents)
    {
        using var db = ctx.NewContext();
        db.Users.AddRange(agents);
        // promotions need it
        db.AgentEvaluations.AddRange(agents.Where(a => a.Rank is not null).Select(a => Evaluation(a.Id, 0, EvaluationGrade.Good)));
        db.SaveChanges();
    }

    private static NOOSE_Website.Data.Entities.Personnel.AgentEvaluation Evaluation(string agentId, int daysAgo, EvaluationGrade grade)
        => new() { AgentId = agentId, Title = "Beurteilung", Text = "x", Grade = grade, EntryDate = DateTime.Now.AddDays(-daysAgo) };

    private static void Evaluate(Fixture f, string agentId, params (int DaysAgo, EvaluationGrade Grade)[] rows)
    {
        using var db = f.Ctx.NewContext();
        db.AgentEvaluations.IgnoreQueryFilters().Where(e => e.AgentId == agentId).ExecuteDelete();
        db.AgentEvaluations.AddRange(rows.Select(r => Evaluation(agentId, r.DaysAgo, r.Grade)));
        db.SaveChanges();
    }

    private static Agent NewAgent(string id, AgentStatus status = AgentStatus.Pending,
        Rank? rank = null, Action<Agent>? cfg = null)
        => Seed.Agent(id, rank ?? Rank.Trainee, status, a =>
        {
            a.Rank = rank;
            a.SecurityStamp = System.Guid.NewGuid().ToString();
            a.ConcurrencyStamp = System.Guid.NewGuid().ToString();
            cfg?.Invoke(a);
        });

    private static ClaimsPrincipal Admin(string id = "admin")
        => ClaimsPrincipalBuilder.Agent(id).AsAdmin().WithRank(Rank.Director).WithCodename("Chief").Build();

    private static ClaimsPrincipal Leader(string id = "lead")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SectionChief).WithCodename("Lead").Build();

    private static ClaimsPrincipal Junior(string id = "jr")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Trainee).Build();

    private static ClaimsPrincipal OnlyReader(string id = "ro")
        => ClaimsPrincipalBuilder.Agent(id).AsTeamLead().WithRank(Rank.Director).Build();

    private Agent Reload(Fixture f, string id)
    {
        using var db = f.Ctx.NewContext();
        return db.Users.Single(a => a.Id == id);
    }

    // ---- read methods ----

    [Fact]
    public async Task GetPendingAsync_ReturnsOnlyPending_OrderedByRegistered()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("p1", AgentStatus.Pending, cfg: a => a.RegisteredAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)),
            NewAgent("p2", AgentStatus.Pending, cfg: a => a.RegisteredAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)),
            NewAgent("a1", AgentStatus.Active));

        var pending = await f.Svc.GetPendingAsync();

        Assert.Equal(new[] { "p2", "p1" }, pending.Select(a => a.Id));
    }

    [Fact]
    public async Task GetAllAsync_ExcludesApplicants_PendingFirst()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("act", AgentStatus.Active, cfg: a => a.Codename = "Bravo"),
            NewAgent("pen", AgentStatus.Pending, cfg: a => a.Codename = "Alpha"),
            NewAgent("app", AgentStatus.Applicant));

        var all = await f.Svc.GetAllAsync();

        Assert.DoesNotContain(all, a => a.Id == "app");
        Assert.Equal("pen", all.First().Id);
    }

    [Fact]
    public async Task GetSelectableAsync_OnlyActiveInternalNonTeamLead()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("ok", AgentStatus.Active),
            NewAgent("tl", AgentStatus.Active, cfg: a => a.IsTeamLead = true),
            // not even with the admin flag on top
            NewAgent("tl-adm", AgentStatus.Active, cfg: a => { a.IsTeamLead = true; a.IsAdmin = true; }),
            NewAgent("partner", AgentStatus.Active, cfg: a => a.PartnerAgency = PartnerAgency.LSPD),
            NewAgent("pen", AgentStatus.Pending));

        var sel = await f.Svc.GetSelectableAsync();

        Assert.Single(sel);
        Assert.Equal("ok", sel[0].Id);
    }

    [Fact]
    public async Task FindAsync_ReturnsAgent_OrNull()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("x"));

        Assert.Equal("x", (await f.Svc.FindAsync("x"))!.Id);
        Assert.Null(await f.Svc.FindAsync("nope"));
    }

    [Fact]
    public async Task GetAvailableBadgeNumbersAsync_ExcludesAssignedAndPending_AndKeepsOwnLegacyValue()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("target", AgentStatus.Active, cfg: a => { a.BadgeNumber = "legacy"; a.PendingBadgeNumber = " 4 "; }),
            NewAgent("assigned", AgentStatus.Active, cfg: a => a.BadgeNumber = " 2 "),
            NewAgent("pending", AgentStatus.Active, cfg: a => a.PendingBadgeNumber = "05"));

        var options = await f.Svc.GetAvailableBadgeNumbersAsync("target");

        Assert.DoesNotContain("02", options);
        Assert.DoesNotContain("05", options);
        Assert.Contains("04", options);
        Assert.DoesNotContain(" 4 ", options);
        Assert.Contains("legacy", options);
        Assert.Contains("01", options);
        Assert.Equal(97, options.Count(x => BadgeNumbers.All.Contains(x, StringComparer.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task Terminated_agents_badge_number_is_free_again()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("t", AgentStatus.Active),
            NewAgent("leaver", AgentStatus.Active, cfg: a => { a.BadgeNumber = "02"; a.PendingBadgeNumber = "03"; }));

        Assert.DoesNotContain("02", await f.Svc.GetAvailableBadgeNumbersAsync("t"));
        await f.Svc.TerminateAsync("leaver", "weg", createNote: false, postDiscord: false, Admin());

        var options = await f.Svc.GetAvailableBadgeNumbersAsync("t");
        Assert.Contains("02", options);
        Assert.Contains("03", options);
        await f.Svc.MasterDataChangeAsync("t", null, "Neu", "2", Admin());
        Assert.Equal("02", Reload(f, "t").BadgeNumber);
        // the file keeps the old number for the record
        Assert.Equal("02", Reload(f, "leaver").BadgeNumber);
    }

    [Fact]
    public async Task TerminationRevokeAsync_DropsBadgeNumberTakenMeanwhile()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("gone", AgentStatus.Terminated, Rank.SpecialAgent, a => a.BadgeNumber = "02"),
            NewAgent("new", AgentStatus.Active, Rank.SpecialAgent, a => a.BadgeNumber = "02"));

        await f.Svc.TerminationRevokeAsync("gone", Admin());

        Assert.Null(Reload(f, "gone").BadgeNumber);
        Assert.Equal("02", Reload(f, "new").BadgeNumber);
        using var db = f.Ctx.NewContext();
        Assert.True(db.AuditLogs.Any(l => l.EntityId == "gone" && l.ChangesJson!.Contains("Dienstnummer 02")));
    }

    [Fact]
    public async Task TerminationRevokeAsync_KeepsBadgeNumberStillFree()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("gone", AgentStatus.Terminated, Rank.SpecialAgent, a => a.BadgeNumber = "02"));

        await f.Svc.TerminationRevokeAsync("gone", Admin());

        Assert.Equal("02", Reload(f, "gone").BadgeNumber);
    }

    // ---- release / reject ----

    [Fact]
    public async Task ReleaseAsync_ActivatesAndSetsRank_WritesHistoryAndNotifies()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t", Rank.SpecialAgent, Division.Hrt, isHRB: false, confirmOverLimit: false, Admin(), department: Department.Ciu);

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.Equal(Rank.SpecialAgent, a.Rank);
        Assert.Equal(Division.Hrt, a.Division);
        Assert.True(a.IsTRU);
        using var db = f.Ctx.NewContext();
        Assert.True(db.AgentRankHistories.Any(h => h.AgentId == "t"));
        await f.Notifications.Received().NotifyAsync("t", NotificationType.Account, Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ReleaseAsync_OpensTheOnboardingPlanAndNotifiesTheMentor()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending), NewAgent("m", AgentStatus.Active, Rank.SeniorSpecialAgent));

        await f.Svc.ReleaseAsync("t", Rank.Trainee, Division.Id, isHRB: false, confirmOverLimit: false, Admin(), mentorId: "m");

        using var db = f.Ctx.NewContext();
        var plan = db.AgentProbations.Single(p => p.AgentId == "t");
        Assert.Equal("m", plan.MentorAgentId);
        Assert.Null(plan.ClosedAt);
        Assert.Equal(ProbationRules.DefaultDays, (plan.EndsAt - plan.StartedAt).TotalDays, precision: 3);
        await f.Notifications.Received().NotifyAsync("m", NotificationType.Account, Arg.Any<string>(), ProbationRules.Route("t"));
    }

    [Fact]
    public async Task ReleaseAsync_WithAnInactiveMentor_IsRefusedBeforeAnythingChanges()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending), NewAgent("gone", AgentStatus.Terminated, Rank.SpecialAgent));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.ReleaseAsync("t", Rank.Trainee, Division.Id, false, false, Admin(), mentorId: "gone"));

        Assert.Equal(AgentStatus.Pending, Reload(f, "t").Status);
        using var db = f.Ctx.NewContext();
        Assert.False(db.AgentProbations.Any());
    }

    [Fact]
    public async Task PromoteApplicantToAgentAsync_OpensTheOnboardingPlan()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Applicant));

        await f.Svc.PromoteApplicantToAgentAsync("t", Rank.Trainee, Division.Id, false, false, Admin());

        using var db = f.Ctx.NewContext();
        Assert.True(db.AgentProbations.Any(p => p.AgentId == "t" && p.MentorAgentId == null));
    }

    [Fact]
    public async Task ReleaseAsPartnerAsync_RequiresLeadership()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.ReleaseAsPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Member), false, Junior()));
    }

    [Fact]
    public async Task ReleaseAsPartnerAsync_SetsPartnerClearsInternal()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending, rank: Rank.Director, cfg: a => a.IsAdmin = true));

        await f.Svc.ReleaseAsPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Member), false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.Equal(PartnerAgency.LSPD, a.PartnerAgency);
        Assert.Null(a.Rank);
        Assert.False(a.IsAdmin);
    }

    [Fact]
    public async Task RejectAsync_BlocksWithReason()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t"));

        await f.Svc.RejectAsync("t", "  ", Admin());

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Blocked, a.Status);
        Assert.False(string.IsNullOrWhiteSpace(a.BlockedReason));
    }

    [Fact]
    public async Task PromoteApplicantToAgentAsync_RejectsNonApplicant()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.PromoteApplicantToAgentAsync("t", Rank.SpecialAgent, Division.Id, false, false, Admin(), department: Department.Ciu));
    }

    [Fact]
    public async Task PromoteApplicantToAgentAsync_ActivatesApplicant()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Applicant));

        await f.Svc.PromoteApplicantToAgentAsync("t", Rank.SpecialAgent, Division.Id, true, false, Admin(), department: Department.Ciu);

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.True(a.IsHRB);
    }

    private static void PersistPartner(SqliteTestContext ctx, string id = "t")
        => Persist(ctx, NewAgent(id, AgentStatus.Active, cfg: a =>
        {
            a.PartnerAgency = PartnerAgency.DoJ;
            a.PartnerRank = PartnerRank.Member;
        }));

    private static void PersistApplication(SqliteTestContext ctx, string applicantUserId)
    {
        using var db = ctx.NewContext();
        db.Bewerbungen.Add(new NOOSE_Website.Data.Entities.Recruiting.Bewerbung
        {
            CaseNumber = "FIB-B-2026-0001", ApplicantUserId = applicantUserId, Name = "Trevor Ward",
        });
        db.SaveChanges();
    }

    [Fact]
    public async Task PromoteApplicantToAgentAsync_HiresAPartnerAndEndsThePartnerRole()
    {
        // a partner applied without ever leaving status Active, so it reaches the hire panel from there
        using var f = Make();
        PersistPartner(f.Ctx);
        PersistApplication(f.Ctx, "t");

        await f.Svc.PromoteApplicantToAgentAsync("t", Rank.SpecialAgent, Division.Id, false, false, Admin(), department: Department.Ciu);

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.Equal(Rank.SpecialAgent, a.Rank);
        Assert.Null(a.PartnerAgency);
        Assert.Null(a.PartnerRank);
    }

    [Fact]
    public async Task PromoteApplicantToAgentAsync_RejectsAPartnerThatNeverApplied()
    {
        // status Applicant is the applicant's proof of having gone through recruiting; a partner needs the row
        using var f = Make();
        PersistPartner(f.Ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.PromoteApplicantToAgentAsync("t", Rank.SpecialAgent, Division.Id, false, false, Admin(), department: Department.Ciu));

        var a = Reload(f, "t");
        Assert.Equal(PartnerAgency.DoJ, a.PartnerAgency);
    }

    // ---- citizen starts an application ----

    private static Agent NewCitizen(string id = "c")
        => NewAgent(id, AgentStatus.Civilian, cfg: a =>
        {
            // citizens carry no codename; the audit row has to name them by their Discord handle
            a.Codename = string.Empty;
            a.DiscordUsername = "buerger-" + id;
        });

    [Fact]
    public async Task StartApplicationAsync_PromotesCitizenAndRotatesStamp()
    {
        using var f = Make();
        Persist(f.Ctx, NewCitizen());
        var before = Reload(f, "c").SecurityStamp;

        var returned = await f.Svc.StartApplicationAsync("c");

        Assert.Equal(AgentStatus.Applicant, returned.Status);
        var a = Reload(f, "c");
        Assert.Equal(AgentStatus.Applicant, a.Status);
        Assert.NotEqual(before, a.SecurityStamp);
    }

    [Fact]
    public async Task StartApplicationAsync_WritesAnAuditRowTheViewerCanRender()
    {
        using var f = Make();
        Persist(f.Ctx, NewCitizen());

        await f.Svc.StartApplicationAsync("c");

        using var db = f.Ctx.NewContext();
        var row = Assert.Single(db.AuditLogs.Where(l => l.EntityType == nameof(Agent) && l.EntityId == "c"));
        Assert.Equal("c", row.AgentId);
        Assert.Equal("buerger-c", row.AgentName);
        // the free-text shape the other agent rows use renders as an em dash
        var change = Assert.Single(AuditDisplay.Parse(row.ChangesJson));
        Assert.Equal("Status", change.Field);
        Assert.Equal("Bürger", change.Alt);
        Assert.Equal("Bewerber", change.New);
    }

    [Theory]
    [InlineData(AgentStatus.Active)]
    [InlineData(AgentStatus.Pending)]
    [InlineData(AgentStatus.Blocked)]
    [InlineData(AgentStatus.Terminated)]
    [InlineData(AgentStatus.Applicant)]
    public async Task StartApplicationAsync_RejectsEveryStatusButCitizen(AgentStatus status)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", status));

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.StartApplicationAsync("t"));

        Assert.Equal(status, Reload(f, "t").Status);
    }

    [Fact]
    public async Task StartApplicationAsync_KeepsTheAccountOutOfPickers()
    {
        using var f = Make();
        Persist(f.Ctx, NewCitizen());

        await f.Svc.StartApplicationAsync("c");

        Assert.DoesNotContain(await f.Svc.GetSelectableAsync(), a => a.Id == "c");
        Assert.DoesNotContain(await f.Svc.GetAllAsync(), a => a.Id == "c");
    }

    // ---- master data / name change ----

    [Fact]
    public async Task MasterDataChangeAsync_EmptyCodenameThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.MasterDataChangeAsync("t", "Real", "  ", "42", Admin()));
    }

    [Fact]
    public async Task MasterDataChangeAsync_OnlyReaderDenied()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.MasterDataChangeAsync("t", "Real", "Cool", "42", OnlyReader()));
    }

    [Fact]
    public async Task MasterDataChangeAsync_UpdatesFields()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await f.Svc.MasterDataChangeAsync("t", "  John  ", "  Ghost  ", "  9  ", Admin());

        var a = Reload(f, "t");
        Assert.Equal("Ghost", a.Codename);
        Assert.Equal("John", a.RealName);
        Assert.Equal("09", a.BadgeNumber);
    }

    [Fact]
    public async Task MasterDataChangeAsync_RejectsInvalidOrAssignedBadgeNumber()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("target", AgentStatus.Active),
            NewAgent("assigned", AgentStatus.Active, cfg: a => a.BadgeNumber = " 4 "),
            NewAgent("pending", AgentStatus.Active, cfg: a => a.PendingBadgeNumber = "05"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            f.Svc.MasterDataChangeAsync("target", null, "Target", "100", Admin()));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            f.Svc.MasterDataChangeAsync("target", null, "Target", "4", Admin()));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            f.Svc.MasterDataChangeAsync("target", null, "Target", "5", Admin()));
    }

    [Fact]
    public async Task MasterDataChangeAsync_AllowsUnchangedLegacyBadgeNumber()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("target", AgentStatus.Active, cfg: a => a.BadgeNumber = "legacy"));

        await f.Svc.MasterDataChangeAsync("target", "Real", "Target", "legacy", Admin());

        Assert.Equal("legacy", Reload(f, "target").BadgeNumber);
    }

    [Fact]
    public async Task MasterDataChangeAsync_KeepsADuplicateLegacyBadgeNumberOfItsOwnAgent()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("a", AgentStatus.Active, cfg: x => x.BadgeNumber = "05"),
            NewAgent("b", AgentStatus.Active, cfg: x => x.BadgeNumber = "05"));

        await f.Svc.MasterDataChangeAsync("a", "Real", "Changed", "5", Admin());

        var a = Reload(f, "a");
        Assert.Equal("Changed", a.Codename);
        Assert.Equal("05", a.BadgeNumber);
    }

    [Fact]
    public async Task MasterDataChangeAsync_StillRejectsAForeignBadgeNumber()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("a", AgentStatus.Active, cfg: x => x.BadgeNumber = "05"),
            NewAgent("b", AgentStatus.Active, cfg: x => x.BadgeNumber = "09"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.MasterDataChangeAsync("a", null, "A", "9", Admin()));
    }

    [Fact]
    public async Task NameChangeRequest_Then_Approve_Flow()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, cfg: a => a.Codename = "Old"));

        await f.Svc.NameChangeRequestAsync("t", "New Real", "NewCode", "7", Admin());
        var pendings = await f.Svc.GetPendingNameChangesAsync();
        Assert.Contains(pendings, a => a.Id == "t");

        await f.Svc.NameChangeApproveAsync("t", Admin());
        var a = Reload(f, "t");
        Assert.Equal("NewCode", a.Codename);
        Assert.Null(a.NameChangeRequestedAt);
    }

    [Fact]
    public async Task NameChangeApproveAsync_NoRequestThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.NameChangeApproveAsync("t", Admin()));
    }

    [Fact]
    public async Task NameChangeRejectAsync_ClearsPending()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active,
            cfg: a => { a.PendingCodename = "Want"; a.NameChangeRequestedAt = DateTime.UtcNow; }));

        await f.Svc.NameChangeRejectAsync("t", "no", Admin());

        var a = Reload(f, "t");
        Assert.Null(a.NameChangeRequestedAt);
        Assert.Null(a.PendingCodename);
    }

    // ---- rank / flags ----

    [Fact]
    public async Task RankChangeAsync_RequiresLeadership()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, Junior()));
    }

    [Fact]
    public async Task RankChangeAsync_SetsRank_WritesHistory()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.Trainee));

        await f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, Admin(), department: Department.Ciu);

        Assert.Equal(Rank.SeniorSpecialAgent, Reload(f, "t").Rank);
    }

    [Fact]
    public async Task SetPartnerUnitAsync_NonPartnerThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.SetPartnerUnitAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Special), false, Admin()));
    }

    [Fact]
    public async Task SetPartnerUnitAsync_UpdatesUnitLeadAndOldTier()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active,
            cfg: a => { a.PartnerAgency = PartnerAgency.LSPD; a.PartnerRank = PartnerRank.Member; }));

        await f.Svc.SetPartnerUnitAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Special), true, Admin());

        var a = Reload(f, "t");
        Assert.Equal(PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Special), a.PartnerUnitId);
        Assert.True(a.IsPartnerUnitLead);
        // the old tier follows the unit for an older build
        Assert.Equal(PartnerRank.Special, a.PartnerRank);
    }

    [Fact]
    public async Task ConvertToPartnerAsync_InactiveThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.ConvertToPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Member), false, Admin()));
    }

    [Fact]
    public async Task ConvertToPartnerAsync_LastAdminBlocked()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("only", AgentStatus.Active, rank: Rank.Director, cfg: a => a.IsAdmin = true));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.ConvertToPartnerAsync("only", PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Member), false, Admin("other")));
    }

    [Fact]
    public async Task ConvertToPartnerAsync_Succeeds()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        await f.Svc.ConvertToPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSMD, PartnerRank.Member), false, Admin("keepadmin"));

        var a = Reload(f, "t");
        Assert.Equal(PartnerAgency.LSMD, a.PartnerAgency);
        Assert.Null(a.Rank);
    }

    [Fact]
    public async Task ConvertToInternalAsync_AlreadyInternalThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.ConvertToInternalAsync("t", Rank.SpecialAgent, false, Admin(), department: Department.Ciu));
    }

    [Fact]
    public async Task ConvertToInternalAsync_Succeeds()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active,
            cfg: a => { a.PartnerAgency = PartnerAgency.LSPD; a.PartnerRank = PartnerRank.Member; }));

        await f.Svc.ConvertToInternalAsync("t", Rank.SpecialAgent, false, Admin(), department: Department.Ciu);

        var a = Reload(f, "t");
        Assert.Null(a.PartnerAgency);
        Assert.Equal(Rank.SpecialAgent, a.Rank);
    }

    // ---- promotion decision ----

    [Fact]
    public async Task PromotionDecideAsync_ApprovesAndSetsRank()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.Trainee));
        using (var db = f.Ctx.NewContext())
        {
            db.AgentPromotionRequests.Add(new NOOSE_Website.Data.Entities.Personnel.AgentPromotionRequest
            {
                Id = "req1", AgentId = "t", TargetRank = Rank.SpecialAgent, Status = PromotionStatus.Requested,
            });
            db.SaveChanges();
        }

        await f.Svc.PromotionDecideAsync("req1", approved: true, note: "ok", false, Admin(), department: Department.Ciu);

        Assert.Equal(Rank.SpecialAgent, Reload(f, "t").Rank);
    }

    private static void PromotionRequest(Fixture f, string agentId, Rank target)
    {
        using var db = f.Ctx.NewContext();
        db.AgentPromotionRequests.Add(new NOOSE_Website.Data.Entities.Personnel.AgentPromotionRequest
        {
            Id = "req1", AgentId = agentId, TargetRank = target, Status = PromotionStatus.Requested,
        });
        db.SaveChanges();
    }

    [Fact]
    public async Task PromotionDecideAsync_KeepsTheReasonAndAnnouncesTheRise()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent));
        PromotionRequest(f, "t", Rank.SeniorSpecialAgent);

        await f.Svc.PromotionDecideAsync("req1", approved: true, note: "  Starke Einsätze  ", false, Admin());

        using (var db = f.Ctx.NewContext())
        {
            Assert.Equal("Starke Einsätze", db.AgentPromotionRequests.Single(r => r.Id == "req1").DecisionNote);
        }
        await f.Notifications.Received(1).NotifyManyInAppAsync(
            Arg.Is<IReadOnlyCollection<string>>(ids => ids.Single() == "t"), NotificationType.AgentPromoted,
            Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await f.Discord.Received(1).PushPromotionAsync("t", Arg.Any<string>(), Rank.SpecialAgent, Rank.SeniorSpecialAgent,
            Arg.Any<DateTime>(), "Starke Einsätze", Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PromotionDecideAsync_DoesNotAnnounceALoweredRank()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SeniorSpecialAgent));
        PromotionRequest(f, "t", Rank.SpecialAgent);

        await f.Svc.PromotionDecideAsync("req1", approved: true, note: "Korrektur", false, Admin());

        Assert.Equal(Rank.SpecialAgent, Reload(f, "t").Rank);
        await f.Discord.DidNotReceiveWithAnyArgs().PushPromotionAsync(default!, default!, default, default,
            default, default, default, default);
    }

    [Theory]
    [InlineData(Rank.SeniorSpecialAgent, Rank.SpecialAgent, "Degradierung")]
    [InlineData(Rank.SpecialAgent, Rank.SeniorSpecialAgent, "Beförderung")]
    public async Task PromotionDecideAsync_LabelsTheHistoryByDirection(Rank from, Rank to, string label)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: from));
        PromotionRequest(f, "t", to);

        await f.Svc.PromotionDecideAsync("req1", approved: true, note: "Grund", false, Admin());

        using var db = f.Ctx.NewContext();
        Assert.Equal(label, db.AgentRankHistories.Single(h => h.AgentId == "t").Reason);
    }

    [Fact]
    public async Task PromotionDecideAsync_RefusesAReasonLongerThanTheColumn()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.Trainee));
        PromotionRequest(f, "t", Rank.SpecialAgent);

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.PromotionDecideAsync("req1", true,
            new string('x', PromotionRules.MaxDecisionNoteLength + 1), false, Admin()));

        Assert.Equal(Rank.Trainee, Reload(f, "t").Rank);
    }

    [Fact]
    public async Task PromotionDecideAsync_NotFoundThrows()
    {
        using var f = Make();
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.PromotionDecideAsync("nope", true, null, false, Admin()));
    }

    [Fact]
    public async Task DivisionSet_HrbSet_WriteDivisionAndFlag()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent));

        await f.Svc.DivisionSetAsync("t", Division.Hrt, confirmOverLimit: false, Admin());
        await f.Svc.HrbSetAsync("t", true, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Division.Hrt, a.Division);
        Assert.True(a.IsTRU);
        Assert.True(a.IsHRB);
    }

    // ---- units ----

    [Theory]
    [InlineData(null)]
    [InlineData(Rank.Trainee)]
    public async Task DivisionSetAsync_HrtBelowSpecialAgent_Throws(Rank? rank)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: rank));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.DivisionSetAsync("t", Division.Hrt, confirmOverLimit: false, Admin()));
        var a = Reload(f, "t");
        Assert.Null(a.Division);
        Assert.False(a.IsTRU);
    }

    [Fact]
    public async Task HrbSetAsync_WithoutRank_Throws()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: null));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.HrbSetAsync("t", true, Admin()));
        Assert.False(Reload(f, "t").IsHRB);
    }

    [Fact]
    public async Task HrbSetAsync_TraineeMayJoin()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.Trainee));

        await f.Svc.HrbSetAsync("t", true, Admin());

        Assert.True(Reload(f, "t").IsHRB);
    }

    /// <summary>A legacy flag on a rankless account has to stay removable, or the account is stuck with it.</summary>
    [Fact]
    public async Task HrbSetAsync_ClearingIsAllowedWithoutRank()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: null, cfg: a => a.IsHRB = true));

        await f.Svc.HrbSetAsync("t", false, Admin());

        Assert.False(Reload(f, "t").IsHRB);
    }

    [Fact]
    public async Task HrbSetAsync_OnlyReaderDenied()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.HrbSetAsync("t", true, OnlyReader()));
    }

    [Fact]
    public async Task ReleaseAsync_TraineeIntoTheAdministration()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t", Rank.Trainee, Division.Id, isHRB: true, confirmOverLimit: false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.True(a.IsHRB);
    }

    [Fact]
    public async Task ReleaseAsync_TraineeIntoTheHrt_Throws()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.ReleaseAsync("t", Rank.Trainee, Division.Hrt, isHRB: false, confirmOverLimit: false, Admin()));
        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Pending, a.Status);
        Assert.Null(a.Division);
    }

    [Fact]
    public async Task ReleaseAsync_SpecialAgentIntoTheHrtWithAdministration_Succeeds()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t", Rank.SpecialAgent, Division.Hrt, isHRB: true, confirmOverLimit: false, Admin(), department: Department.Ciu);

        var a = Reload(f, "t");
        Assert.Equal(Division.Hrt, a.Division);
        Assert.True(a.IsTRU);
        Assert.True(a.IsHRB);
    }

    /// <summary>A demotion below Special Agent takes the HRT with it; the Administration Division stays.</summary>
    [Fact]
    public async Task RankChangeAsync_DemotionToTrainee_LeavesTheHrtKeepsTheAdministration()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SeniorSpecialAgent,
            cfg: a => { a.Division = Division.Hrt; a.IsTRU = true; a.IsHRB = true; }));

        await f.Svc.RankChangeAsync("t", Rank.Trainee, false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Rank.Trainee, a.Rank);
        Assert.Equal(Division.Id, a.Division);
        Assert.False(a.IsTRU);
        Assert.True(a.IsHRB);
    }

    [Fact]
    public async Task RankChangeAsync_StayingAboveThreshold_KeepsTheUnits()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SeniorSpecialAgent,
            cfg: a => { a.Division = Division.Hrt; a.IsTRU = true; a.IsHRB = true; }));

        await f.Svc.RankChangeAsync("t", Rank.SpecialAgent, false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Division.Hrt, a.Division);
        Assert.True(a.IsTRU);
        Assert.True(a.IsHRB);
    }

    /// <summary>A row written before the division column has no division; the TRU flag still says where the agent belongs.</summary>
    [Fact]
    public async Task RankChangeAsync_LegacyTruFlagWithoutDivision_BecomesTheHrt()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SeniorSpecialAgent, cfg: a => a.IsTRU = true));

        await f.Svc.RankChangeAsync("t", Rank.SpecialAgent, false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Division.Hrt, a.Division);
        Assert.True(a.IsTRU);
    }

    [Fact]
    public async Task RankChangeAsync_RowOfTheDissolvedCtd_MovesIntoTheId()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SeniorSpecialAgent, cfg: a => a.Division = Division.Ctd));

        await f.Svc.RankChangeAsync("t", Rank.Trainee, false, Admin());

        Assert.Equal(Division.Id, Reload(f, "t").Division);
    }

    /// <summary>The Board keeps the home division but never counts as TRU; the way back restores the flag.</summary>
    [Fact]
    public async Task RankChangeAsync_IntoAndOutOfTheBoard_KeepsTheHomeAndSwitchesTru()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SeniorSpecialAgent,
            cfg: a => { a.Division = Division.Hrt; a.IsTRU = true; }));

        await f.Svc.RankChangeAsync("t", Rank.Director, false, Admin());
        var inBoard = Reload(f, "t");
        Assert.Equal(Division.Hrt, inBoard.Division);
        Assert.False(inBoard.IsTRU);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, Admin()));
        await f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, Admin(), Department.Doa);
        var back = Reload(f, "t");
        Assert.Equal(Division.Hrt, back.Division);
        Assert.True(back.IsTRU);
        Assert.Equal(Department.Doa, back.Department);
    }

    // ---- division set ----

    private static ClaimsPrincipal Board(string id = "board")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.DeputyDirector).WithCodename("Board").Build();

    private static ClaimsPrincipal AdminWithoutBoardRank(string id = "adm")
        => ClaimsPrincipalBuilder.Agent(id).AsAdmin().WithRank(Rank.SpecialAgent).WithCodename("Adm").Build();

    [Fact]
    public async Task DivisionSetAsync_BoardMemberMovesAnAgent_WritesTruAndRotatesTheStamp()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent));
        var before = Reload(f, "t").SecurityStamp;

        await f.Svc.DivisionSetAsync("t", Division.Hrt, confirmOverLimit: false, Board());

        var a = Reload(f, "t");
        Assert.Equal(Division.Hrt, a.Division);
        Assert.True(a.IsTRU);
        Assert.NotEqual(before, a.SecurityStamp);
        using var db = f.Ctx.NewContext();
        Assert.Contains(db.AuditLogs.Where(l => l.EntityId == "t").AsEnumerable(), l => l.ChangesJson!.Contains("Abteilung"));
    }

    [Fact]
    public async Task DivisionSetAsync_AdminWithoutABoardRankMayMove()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.Trainee));

        await f.Svc.DivisionSetAsync("t", Division.Id, confirmOverLimit: false, AdminWithoutBoardRank());

        Assert.Equal(Division.Id, Reload(f, "t").Division);
    }

    [Fact]
    public async Task DivisionSetAsync_LeavingTheHrtClearsTru()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent,
            cfg: a => { a.Division = Division.Hrt; a.IsTRU = true; }));

        await f.Svc.DivisionSetAsync("t", Division.Id, confirmOverLimit: false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Division.Id, a.Division);
        Assert.False(a.IsTRU);
    }

    [Fact]
    public async Task DivisionSetAsync_BoardMemberIntoTheHrt_KeepsTheTruFlagOff()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.Director));

        await f.Svc.DivisionSetAsync("t", Division.Hrt, confirmOverLimit: false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Division.Hrt, a.Division);
        Assert.False(a.IsTRU);
    }

    [Fact]
    public async Task DivisionSetAsync_SpecialAgentInChargeIsRefused()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.DivisionSetAsync("t", Division.Id, confirmOverLimit: false, Leader()));
        Assert.Null(Reload(f, "t").Division);
    }

    [Fact]
    public async Task DivisionSetAsync_OnlyReaderDenied()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.DivisionSetAsync("t", Division.Hrt, confirmOverLimit: false, OnlyReader()));
        Assert.Null(Reload(f, "t").Division);
    }

    /// <summary>The write guard comes first: a demo visitor carries Director and would otherwise pass the Board check.</summary>
    [Fact]
    public async Task DivisionSetAsync_DemoVisitorDenied()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent));
        var demo = ClaimsPrincipalBuilder.Agent("demo").WithRank(Rank.Director).AsDemo().Build();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.DivisionSetAsync("t", Division.Hrt, confirmOverLimit: false, demo));
    }

    [Fact]
    public async Task DivisionSetAsync_TheDissolvedCtdIsRefused()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.DivisionSetAsync("t", Division.Ctd, confirmOverLimit: false, Admin()));
        Assert.Null(Reload(f, "t").Division);
    }

    [Fact]
    public async Task ReleaseAsync_TheDissolvedCtdIsRefused()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.ReleaseAsync("t", Rank.SpecialAgent, Division.Ctd, isHRB: false, confirmOverLimit: false, Admin(), department: Department.Ciu));
        Assert.Equal(AgentStatus.Pending, Reload(f, "t").Status);
    }

    [Fact]
    public async Task DivisionSetAsync_PartnerAccountThrows()
    {
        using var f = Make();
        PersistPartner(f.Ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.DivisionSetAsync("t", Division.Id, confirmOverLimit: false, Admin()));
    }

    private static Agent[] Seats(Division division, int count, string prefix, Action<Agent>? cfg = null)
        => Enumerable.Range(0, count)
            .Select(i => NewAgent($"{prefix}{i}", AgentStatus.Active, Rank.SpecialAgent, a =>
            {
                a.Division = division;
                a.IsTRU = division == Division.Hrt;
                cfg?.Invoke(a);
            }))
            .ToArray();

    [Fact]
    public async Task DivisionSetAsync_FullDivisionWithoutConfirmation_IsRefused()
    {
        using var f = Make();
        Persist(f.Ctx, Seats(Division.Hrt, DivisionDisplay.Limit(Division.Hrt), "hrt"));
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent));

        var ex = await Assert.ThrowsAsync<DivisionLimitExceededException>(
            () => f.Svc.DivisionSetAsync("t", Division.Hrt, confirmOverLimit: false, Admin()));

        Assert.Contains("9 von 9", ex.Message, StringComparison.Ordinal);
        Assert.Null(Reload(f, "t").Division);
    }

    [Fact]
    public async Task DivisionSetAsync_FullDivisionWithConfirmation_Succeeds()
    {
        using var f = Make();
        Persist(f.Ctx, Seats(Division.Hrt, DivisionDisplay.Limit(Division.Hrt), "hrt"));
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent));

        await f.Svc.DivisionSetAsync("t", Division.Hrt, confirmOverLimit: true, Admin());

        Assert.Equal(Division.Hrt, Reload(f, "t").Division);
    }

    /// <summary>Counted over the selectable roster: a blocked account, a team lead and a partner hold no seat.</summary>
    [Fact]
    public async Task DivisionSetAsync_LimitCountsOnlySelectableAgents()
    {
        using var f = Make();
        Persist(f.Ctx, Seats(Division.Hrt, DivisionDisplay.Limit(Division.Hrt) - 1, "hrt"));
        Persist(f.Ctx,
            NewAgent("blocked", AgentStatus.Blocked, Rank.SpecialAgent, a => a.Division = Division.Hrt),
            NewAgent("tl", AgentStatus.Active, Rank.SpecialAgent, a => { a.Division = Division.Hrt; a.IsTeamLead = true; }),
            NewAgent("ex", AgentStatus.Terminated, Rank.SpecialAgent, a => a.Division = Division.Hrt),
            NewAgent("t", AgentStatus.Active, Rank.SpecialAgent));

        await f.Svc.DivisionSetAsync("t", Division.Hrt, confirmOverLimit: false, Admin());

        Assert.Equal(Division.Hrt, Reload(f, "t").Division);
    }

    /// <summary>An agent already seated in a full division takes no new seat by being set to it again.</summary>
    [Fact]
    public async Task DivisionSetAsync_SameDivisionNeedsNoSeat()
    {
        using var f = Make();
        Persist(f.Ctx, Seats(Division.Hrt, DivisionDisplay.Limit(Division.Hrt) + 1, "hrt"));

        await f.Svc.DivisionSetAsync("hrt0", Division.Hrt, confirmOverLimit: false, Admin());

        Assert.Equal(Division.Hrt, Reload(f, "hrt0").Division);
    }

    /// <summary>The Board is no division seat: a Board member counts against the Board, not against the home division.</summary>
    [Fact]
    public async Task DivisionSetAsync_BoardMemberDoesNotCountAgainstTheDivision()
    {
        using var f = Make();
        Persist(f.Ctx, Seats(Division.Hrt, DivisionDisplay.Limit(Division.Hrt) - 1, "hrt"));
        Persist(f.Ctx,
            NewAgent("director", AgentStatus.Active, Rank.Director, a => a.Division = Division.Hrt),
            NewAgent("t", AgentStatus.Active, Rank.SpecialAgent));

        await f.Svc.DivisionSetAsync("t", Division.Hrt, confirmOverLimit: false, Admin());

        Assert.Equal(Division.Hrt, Reload(f, "t").Division);
    }

    [Fact]
    public async Task ReleaseAsync_FullDivisionNeedsConfirmation()
    {
        using var f = Make();
        Persist(f.Ctx, Seats(Division.Hrt, DivisionDisplay.Limit(Division.Hrt), "hrt"));
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await Assert.ThrowsAsync<DivisionLimitExceededException>(
            () => f.Svc.ReleaseAsync("t", Rank.SpecialAgent, Division.Hrt, isHRB: false, confirmOverLimit: false, Admin(), department: Department.Ciu));
        Assert.Equal(AgentStatus.Pending, Reload(f, "t").Status);

        await f.Svc.ReleaseAsync("t", Rank.SpecialAgent, Division.Hrt, isHRB: false, confirmOverLimit: true, Admin(), department: Department.Ciu);
        Assert.Equal(Division.Hrt, Reload(f, "t").Division);
    }

    [Fact]
    public async Task PromoteApplicantToAgentAsync_FullDivisionNeedsConfirmation()
    {
        using var f = Make();
        Persist(f.Ctx, Seats(Division.Hrt, DivisionDisplay.Limit(Division.Hrt), "hrt"));
        Persist(f.Ctx, NewAgent("t", AgentStatus.Applicant));

        await Assert.ThrowsAsync<DivisionLimitExceededException>(
            () => f.Svc.PromoteApplicantToAgentAsync("t", Rank.SpecialAgent, Division.Hrt, false, confirmOverLimit: false, Admin(), department: Department.Ciu));
        Assert.Equal(AgentStatus.Applicant, Reload(f, "t").Status);

        await f.Svc.PromoteApplicantToAgentAsync("t", Rank.SpecialAgent, Division.Hrt, false, confirmOverLimit: true, Admin(), department: Department.Ciu);
        var a = Reload(f, "t");
        Assert.Equal(Division.Hrt, a.Division);
        Assert.True(a.IsTRU);
    }

    // ---- who may hand out which rank: the fine gate (PromotionRules) on every path that writes a rank ----

    private static ClaimsPrincipal Holder(string id, Rank rank)
        => ClaimsPrincipalBuilder.Agent(id).WithRank(rank).WithCodename(id).Build();

    /// <summary>The row of an actor: the guard reads rank and home from here, never from the claims.</summary>
    private static void PersistHolder(Fixture f, string id, Rank rank, Division? home = null)
        => Persist(f.Ctx, NewAgent(id, AgentStatus.Active, rank, a =>
        {
            a.Division = home;
            a.IsTRU = home == Division.Hrt && !DivisionRules.IsBoard(rank);
        }));

    private static void PersistRequest(SqliteTestContext ctx, string agentId, Rank target, string id = "req")
    {
        using var db = ctx.NewContext();
        db.AgentPromotionRequests.Add(new NOOSE_Website.Data.Entities.Personnel.AgentPromotionRequest
        {
            Id = id, AgentId = agentId, TargetRank = target, Status = PromotionStatus.Requested,
        });
        db.SaveChanges();
    }

    private static PromotionStatus RequestStatus(Fixture f, string id = "req")
    {
        using var db = f.Ctx.NewContext();
        return db.AgentPromotionRequests.Single(r => r.Id == id).Status;
    }

    // -- ReleaseAsync --

    [Fact]
    public async Task ReleaseAsync_BoardReleasesAnyRankIntoAnyDivision()
    {
        using var f = Make();
        PersistHolder(f, "board", Rank.AssistantDirector);
        Persist(f.Ctx, NewAgent("t1", AgentStatus.Pending), NewAgent("t2", AgentStatus.Pending),
            NewAgent("t3", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t1", Rank.SpecialAgent, Division.Hrt, false, false, Holder("board", Rank.AssistantDirector), department: Department.Ciu);
        await f.Svc.ReleaseAsync("t2", Rank.SectionChief, Division.Id, false, false, Holder("board", Rank.AssistantDirector), department: Department.Ciu);
        await f.Svc.ReleaseAsync("t3", Rank.Director, Division.Hrt, false, false, Holder("board", Rank.AssistantDirector), department: Department.Ciu);

        Assert.Equal((Rank.SpecialAgent, Division.Hrt), (Reload(f, "t1").Rank!.Value, Reload(f, "t1").Division!.Value));
        Assert.Equal((Rank.SectionChief, Division.Id), (Reload(f, "t2").Rank!.Value, Reload(f, "t2").Division!.Value));
        Assert.Equal((Rank.Director, Division.Hrt), (Reload(f, "t3").Rank!.Value, Reload(f, "t3").Division!.Value));
    }

    [Theory]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.SpecialAgent)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public async Task ReleaseAsync_SectionChiefReleasesBelowSectionChiefIntoTheOwnDivision(Rank rank)
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t", rank, Division.Id, false, false, Holder("sc", Rank.SectionChief));

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.Equal(rank, a.Rank);
        Assert.Equal(Division.Id, a.Division);
        // left for Administration
        Assert.Null(a.Department);
    }

    [Fact]
    public async Task ReleaseAsync_SectionChiefOfTheHrtReleasesIntoTheHrt()
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Hrt);
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t", Rank.SpecialAgent, Division.Hrt, false, false, Holder("sc", Rank.SectionChief));

        var a = Reload(f, "t");
        Assert.Equal(Division.Hrt, a.Division);
        Assert.True(a.IsTRU);
    }

    [Theory]
    [InlineData(Rank.SpecialAgent, Division.Hrt)]
    [InlineData(Rank.DeputySectionChief, Division.Id)]    // too high
    [InlineData(Rank.SectionChief, Division.Id)]
    [InlineData(Rank.AssistantDirector, Division.Id)]
    [InlineData(Rank.Director, Division.Id)]
    public async Task ReleaseAsync_SectionChiefIsRefusedOutsideTheOwnDivisionAndFromDeputySectionChiefUp(Rank rank, Division division)
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.ReleaseAsync("t", rank, division, false, false, Holder("sc", Rank.SectionChief)));

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Pending, a.Status);
        Assert.Null(a.Rank);
    }

    [Theory]
    [InlineData(Rank.Trainee, Division.Id)]
    [InlineData(Rank.SpecialAgent, Division.Id)]
    [InlineData(Rank.SpecialAgentInCharge, Division.Id)]
    [InlineData(Rank.Director, Division.Id)]
    [InlineData(Rank.SpecialAgent, Division.Hrt)]
    public async Task ReleaseAsync_SpecialAgentInChargeReleasesNobody(Rank rank, Division division)
    {
        using var f = Make();
        PersistHolder(f, "sac", Rank.SpecialAgentInCharge);
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.ReleaseAsync("t", rank, division, false, false, Holder("sac", Rank.SpecialAgentInCharge)));

        Assert.Equal(AgentStatus.Pending, Reload(f, "t").Status);
    }

    [Theory]
    [InlineData(Rank.Trainee, Division.Id)]
    [InlineData(Rank.SpecialAgentInCharge, Division.Id)]
    [InlineData(Rank.Director, Division.Id)]
    [InlineData(Rank.SpecialAgent, Division.Hrt)]
    public async Task ReleaseAsync_AssistantSpecialAgentInChargeReleasesNobody(Rank rank, Division division)
    {
        using var f = Make();
        PersistHolder(f, "asac", Rank.AssistantSpecialAgentInCharge);
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.ReleaseAsync("t", rank, division, false, false, Holder("asac", Rank.AssistantSpecialAgentInCharge)));

        Assert.Equal(AgentStatus.Pending, Reload(f, "t").Status);
    }

    [Theory]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public async Task ReleaseAsync_DeputySectionChiefReleasesBelowTheirOwnRankIntoTheOwnDivision(Rank rank)
    {
        using var f = Make();
        PersistHolder(f, "dsc", Rank.DeputySectionChief, Division.Id);
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t", rank, Division.Id, false, false, Holder("dsc", Rank.DeputySectionChief));

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.Equal(rank, a.Rank);
        Assert.Equal(Division.Id, a.Division);
    }

    [Theory]
    [InlineData(Rank.SpecialAgent, Division.Hrt)]          // a foreign division
    [InlineData(Rank.DeputySectionChief, Division.Id)]    // too high
    [InlineData(Rank.SectionChief, Division.Id)]
    [InlineData(Rank.AssistantDirector, Division.Id)]
    public async Task ReleaseAsync_DeputySectionChiefIsRefusedLikeASectionChief(Rank rank, Division division)
    {
        using var f = Make();
        PersistHolder(f, "dsc", Rank.DeputySectionChief, Division.Id);
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.ReleaseAsync("t", rank, division, false, false, Holder("dsc", Rank.DeputySectionChief)));

        Assert.Equal(AgentStatus.Pending, Reload(f, "t").Status);
    }

    [Fact]
    public async Task ReleaseAsync_ReadsTheActorFromTheRowAndFailsClosed()
    {
        using var f = Make();
        // the claim says Board; the row says an agent who was demoted, one who left, and one nobody knows
        Persist(f.Ctx,
            NewAgent("demoted", AgentStatus.Active, Rank.SeniorSpecialAgent),
            NewAgent("left", AgentStatus.Terminated, Rank.Director),
            NewAgent("t", AgentStatus.Pending));

        foreach (var id in new[] { "demoted", "left", "ghost" })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => f.Svc.ReleaseAsync("t", Rank.Trainee, Division.Id, false, false, Holder(id, Rank.Director)));
        }
        Assert.Equal(AgentStatus.Pending, Reload(f, "t").Status);
    }

    // -- PromoteApplicantToAgentAsync --

    [Fact]
    public async Task PromoteApplicantToAgentAsync_BoardAssignsAnyRankIntoAnyDivision()
    {
        using var f = Make();
        PersistHolder(f, "board", Rank.DeputyDirector);
        Persist(f.Ctx, NewAgent("t", AgentStatus.Applicant));

        await f.Svc.PromoteApplicantToAgentAsync("t", Rank.SectionChief, Division.Hrt, false, false, Holder("board", Rank.DeputyDirector), department: Department.Ciu);

        var a = Reload(f, "t");
        Assert.Equal(Rank.SectionChief, a.Rank);
        Assert.Equal(Division.Hrt, a.Division);
    }

    [Theory]
    [InlineData(Rank.SpecialAgent, Division.Id, true)]
    [InlineData(Rank.SpecialAgent, Division.Hrt, false)]
    [InlineData(Rank.SectionChief, Division.Id, false)]
    public async Task PromoteApplicantToAgentAsync_SectionChiefOnlyIntoTheOwnDivisionBelowSectionChief(
        Rank rank, Division division, bool allowed)
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, NewAgent("t", AgentStatus.Applicant));

        var call = () => f.Svc.PromoteApplicantToAgentAsync("t", rank, division, false, false, Holder("sc", Rank.SectionChief));

        if (allowed)
        {
            await call();
            Assert.Equal(AgentStatus.Active, Reload(f, "t").Status);
        }
        else
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(call);
            Assert.Equal(AgentStatus.Applicant, Reload(f, "t").Status);
        }
    }

    [Theory]
    [InlineData(Rank.Trainee, false)]
    [InlineData(Rank.SpecialAgent, false)]
    public async Task PromoteApplicantToAgentAsync_SpecialAgentInChargeTakesNoApplicantOver(Rank rank, bool allowed)
    {
        using var f = Make();
        PersistHolder(f, "sac", Rank.SpecialAgentInCharge);
        Persist(f.Ctx, NewAgent("t", AgentStatus.Applicant));

        var call = () => f.Svc.PromoteApplicantToAgentAsync("t", rank, Division.Id, false, false, Holder("sac", Rank.SpecialAgentInCharge));

        if (allowed)
        {
            await call();
            Assert.Equal(rank, Reload(f, "t").Rank);
        }
        else
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(call);
            Assert.Equal(AgentStatus.Applicant, Reload(f, "t").Status);
        }
    }

    // -- ConvertToInternalAsync --

    [Fact]
    public async Task ConvertToInternalAsync_BoardAssignsAnyRank()
    {
        using var f = Make();
        PersistHolder(f, "board", Rank.Director);
        PersistPartner(f.Ctx);

        await f.Svc.ConvertToInternalAsync("t", Rank.SectionChief, false, Holder("board", Rank.Director), department: Department.Ciu);

        Assert.Equal(Rank.SectionChief, Reload(f, "t").Rank);
    }

    [Theory]
    [InlineData(Division.Id, Rank.SpecialAgent, true)]
    [InlineData(Division.Id, Rank.SectionChief, false)]
    // the former partner joins the Section Chief's own division
    [InlineData(Division.Hrt, Rank.SpecialAgent, true)]
    public async Task ConvertToInternalAsync_SectionChiefOnlyIntoTheirOwnDivisionBelowSectionChief(
        Division home, Rank rank, bool allowed)
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, home);
        PersistPartner(f.Ctx);

        var call = () => f.Svc.ConvertToInternalAsync("t", rank, false, Holder("sc", Rank.SectionChief));

        if (allowed)
        {
            await call();
            Assert.Equal(rank, Reload(f, "t").Rank);
        }
        else
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(call);
            Assert.NotNull(Reload(f, "t").PartnerAgency);
            Assert.Null(Reload(f, "t").Rank);
        }
    }

    [Theory]
    [InlineData(Rank.Trainee, false)]
    [InlineData(Rank.SpecialAgent, false)]
    public async Task ConvertToInternalAsync_SpecialAgentInChargeConvertsNobody(Rank rank, bool allowed)
    {
        using var f = Make();
        PersistHolder(f, "sac", Rank.SpecialAgentInCharge);
        PersistPartner(f.Ctx);

        var call = () => f.Svc.ConvertToInternalAsync("t", rank, false, Holder("sac", Rank.SpecialAgentInCharge));

        if (allowed)
        {
            await call();
            Assert.Equal(rank, Reload(f, "t").Rank);
        }
        else
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(call);
            Assert.NotNull(Reload(f, "t").PartnerAgency);
        }
    }

    [Fact]
    public async Task ConvertToInternalAsync_StopsAtTheWriteGuardForTheDemoVisitor()
    {
        using var f = Make();
        PersistPartner(f.Ctx);
        var demo = ClaimsPrincipalBuilder.Agent("demo").WithRank(Rank.Director).AsDemo().Build();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Svc.ConvertToInternalAsync("t", Rank.Trainee, false, demo));
        Assert.NotNull(Reload(f, "t").PartnerAgency);
    }

    // -- RankChangeAsync --

    private static Agent Member(string id, Rank rank, Division? home) => NewAgent(id, AgentStatus.Active, rank, a => a.Division = home);

    [Theory]
    [InlineData(Rank.SeniorSpecialAgent)]
    [InlineData(Rank.SectionChief)]
    [InlineData(Rank.Director)]
    public async Task RankChangeAsync_BoardSetsAnyRank(Rank target)
    {
        using var f = Make();
        PersistHolder(f, "board", Rank.AssistantDirector);
        Persist(f.Ctx, Member("t", Rank.SpecialAgent, Division.Hrt));

        await f.Svc.RankChangeAsync("t", target, false, Holder("board", Rank.AssistantDirector));

        Assert.Equal(target, Reload(f, "t").Rank);
    }

    [Theory]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.SeniorSpecialAgent)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public async Task RankChangeAsync_SectionChiefSetsRanksBelowSectionChiefInTheOwnDivision(Rank target)
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.SpecialAgent, Division.Id));

        await f.Svc.RankChangeAsync("t", target, false, Holder("sc", Rank.SectionChief));

        Assert.Equal(target, Reload(f, "t").Rank);
    }

    [Theory]
    // an agent of a foreign division, a rank at Section Chief or above, a peer, a Board member
    [InlineData(Rank.SpecialAgent, Division.Hrt, Rank.SeniorSpecialAgent)]
    [InlineData(Rank.SpecialAgent, Division.Id, Rank.DeputySectionChief)]
    [InlineData(Rank.SpecialAgent, Division.Id, Rank.SectionChief)]
    [InlineData(Rank.SpecialAgent, Division.Id, Rank.Director)]
    [InlineData(Rank.DeputySectionChief, Division.Id, Rank.SpecialAgentInCharge)]
    [InlineData(Rank.SectionChief, Division.Id, Rank.SpecialAgentInCharge)]
    [InlineData(Rank.AssistantDirector, Division.Id, Rank.Trainee)]
    public async Task RankChangeAsync_SectionChiefIsRefusedForeignDivisionsPeersAndTheBoard(Rank current, Division home, Rank target)
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, Member("t", current, home));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.RankChangeAsync("t", target, false, Holder("sc", Rank.SectionChief)));

        Assert.Equal(current, Reload(f, "t").Rank);
    }

    [Theory]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public async Task RankChangeAsync_DeputySectionChiefSetsRanksBelowTheirOwnRankInTheOwnDivision(Rank target)
    {
        using var f = Make();
        PersistHolder(f, "dsc", Rank.DeputySectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.SpecialAgent, Division.Id));

        await f.Svc.RankChangeAsync("t", target, false, Holder("dsc", Rank.DeputySectionChief));

        Assert.Equal(target, Reload(f, "t").Rank);
    }

    /// <summary>A Special Agent in Charge is leadership but has lost the direct rank change.</summary>
    [Theory]
    [InlineData(Rank.SeniorSpecialAgent)]
    [InlineData(Rank.Trainee)]
    public async Task RankChangeAsync_SpecialAgentInChargeIsRefused(Rank target)
    {
        using var f = Make();
        PersistHolder(f, "sac", Rank.SpecialAgentInCharge);
        Persist(f.Ctx, Member("t", Rank.SpecialAgent, Division.Id));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.RankChangeAsync("t", target, false, Holder("sac", Rank.SpecialAgentInCharge)));

        Assert.Equal(Rank.SpecialAgent, Reload(f, "t").Rank);
    }

    [Fact]
    public async Task RankChangeAsync_ReadsTheSectionChiefsDivisionFromTheRow()
    {
        using var f = Make();
        // stale claim
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.SpecialAgent, Division.Hrt));
        var stale = ClaimsPrincipalBuilder.Agent("sc").WithRank(Rank.SectionChief).AsDivision(Division.Hrt).AsTru().Build();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, stale));

        Assert.Equal(Rank.SpecialAgent, Reload(f, "t").Rank);
    }

    // -- PromotionDecideAsync --

    [Fact]
    public async Task PromotionDecideAsync_SectionChiefDecidesARequestOfTheOwnDivision()
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.SpecialAgent, Division.Id));
        PersistRequest(f.Ctx, "t", Rank.SeniorSpecialAgent);

        await f.Svc.PromotionDecideAsync("req", approved: true, note: null, false, Holder("sc", Rank.SectionChief));

        Assert.Equal(Rank.SeniorSpecialAgent, Reload(f, "t").Rank);
        Assert.Equal(PromotionStatus.Approved, RequestStatus(f));
    }

    [Fact]
    public async Task PromotionDecideAsync_SectionChiefMayAlsoRejectARequestOfTheOwnDivision()
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.SpecialAgent, Division.Id));
        PersistRequest(f.Ctx, "t", Rank.SeniorSpecialAgent);

        await f.Svc.PromotionDecideAsync("req", approved: false, note: "noch nicht", false, Holder("sc", Rank.SectionChief));

        Assert.Equal(Rank.SpecialAgent, Reload(f, "t").Rank);
        Assert.Equal(PromotionStatus.Rejected, RequestStatus(f));
    }

    [Fact]
    public async Task PromotionDecideAsync_DeputySectionChiefDecidesARequestOfTheOwnDivision()
    {
        using var f = Make();
        PersistHolder(f, "dsc", Rank.DeputySectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.SpecialAgent, Division.Id));
        PersistRequest(f.Ctx, "t", Rank.SeniorSpecialAgent);

        await f.Svc.PromotionDecideAsync("req", approved: true, note: null, false, Holder("dsc", Rank.DeputySectionChief));

        Assert.Equal(Rank.SeniorSpecialAgent, Reload(f, "t").Rank);
        Assert.Equal(PromotionStatus.Approved, RequestStatus(f));
    }

    [Fact]
    public async Task PromotionDecideAsync_DeputySectionChiefIsRefusedARequestForDeputySectionChief()
    {
        using var f = Make();
        PersistHolder(f, "dsc", Rank.DeputySectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.SpecialAgentInCharge, Division.Id));
        PersistRequest(f.Ctx, "t", Rank.DeputySectionChief);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.PromotionDecideAsync("req", true, null, false, Holder("dsc", Rank.DeputySectionChief)));

        Assert.Equal(Rank.SpecialAgentInCharge, Reload(f, "t").Rank);
        Assert.Equal(PromotionStatus.Requested, RequestStatus(f));
    }

    [Fact]
    public async Task PromotionDecideAsync_AssistantSpecialAgentInChargeStopsAtTheCoarseGate()
    {
        using var f = Make();
        PersistHolder(f, "asac", Rank.AssistantSpecialAgentInCharge);
        Persist(f.Ctx, Member("t", Rank.Trainee, Division.Id));
        PersistRequest(f.Ctx, "t", Rank.Trainee);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.PromotionDecideAsync("req", true, null, false, Holder("asac", Rank.AssistantSpecialAgentInCharge)));

        Assert.Equal(PromotionStatus.Requested, RequestStatus(f));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PromotionDecideAsync_SectionChiefIsRefusedARequestOfAForeignDivision(bool approved)
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.SpecialAgent, Division.Hrt));
        PersistRequest(f.Ctx, "t", Rank.SeniorSpecialAgent);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.PromotionDecideAsync("req", approved, null, false, Holder("sc", Rank.SectionChief)));

        Assert.Equal(Rank.SpecialAgent, Reload(f, "t").Rank);
        Assert.Equal(PromotionStatus.Requested, RequestStatus(f));
    }

    [Theory]
    [InlineData(Rank.SectionChief)]
    [InlineData(Rank.AssistantDirector)]
    public async Task PromotionDecideAsync_SectionChiefIsRefusedARequestForSectionChiefOrAbove(Rank target)
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.SpecialAgentInCharge, Division.Id));
        PersistRequest(f.Ctx, "t", target);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.PromotionDecideAsync("req", true, null, false, Holder("sc", Rank.SectionChief)));

        Assert.Equal(Rank.SpecialAgentInCharge, Reload(f, "t").Rank);
        Assert.Equal(PromotionStatus.Requested, RequestStatus(f));
    }

    [Fact]
    public async Task PromotionDecideAsync_BoardDecidesEveryRequest()
    {
        using var f = Make();
        PersistHolder(f, "board", Rank.AssistantDirector);
        Persist(f.Ctx, Member("t", Rank.SpecialAgentInCharge, Division.Hrt));
        PersistRequest(f.Ctx, "t", Rank.SectionChief);

        await f.Svc.PromotionDecideAsync("req", true, null, false, Holder("board", Rank.AssistantDirector));

        Assert.Equal(Rank.SectionChief, Reload(f, "t").Rank);
    }

    [Fact]
    public async Task PromotionDecideAsync_SpecialAgentInChargeStopsAtTheCoarseGate()
    {
        using var f = Make();
        PersistHolder(f, "sac", Rank.SpecialAgentInCharge);
        Persist(f.Ctx, Member("t", Rank.Trainee, Division.Id));
        PersistRequest(f.Ctx, "t", Rank.Trainee);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.PromotionDecideAsync("req", true, null, false, Holder("sac", Rank.SpecialAgentInCharge)));

        Assert.Equal(PromotionStatus.Requested, RequestStatus(f));
    }

    [Fact]
    public async Task PromotionDecideAsync_ReadsTheActorFromTheRow()
    {
        using var f = Make();
        // the cookie says Board, the row says a Special Agent in Charge
        PersistHolder(f, "demoted", Rank.SpecialAgentInCharge);
        Persist(f.Ctx, Member("t", Rank.SpecialAgent, Division.Id));
        PersistRequest(f.Ctx, "t", Rank.SeniorSpecialAgent);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.PromotionDecideAsync("req", true, null, false, Holder("demoted", Rank.Director)));

        Assert.Equal(PromotionStatus.Requested, RequestStatus(f));
    }

    // ---- every path that writes a rank leaves division and TRU flag consistent ----

    private static void AssertConsistent(Agent a)
    {
        Assert.NotNull(a.Rank);
        Assert.NotNull(a.Division);
        var division = a.Division.GetValueOrDefault();
        Assert.True(DivisionRules.MayHold(division, a.Rank));
        Assert.Equal(division == Division.Hrt && !DivisionRules.IsBoard(a.Rank), a.IsTRU);
    }

    [Theory]
    [InlineData(Rank.Trainee, Division.Id)]
    [InlineData(Rank.SpecialAgent, Division.Hrt)]
    [InlineData(Rank.Director, Division.Hrt)]
    public async Task ReleaseAsync_LeavesDivisionAndTruConsistent(Rank rank, Division division)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t", rank, division, isHRB: false, confirmOverLimit: false, Admin(), department: Department.Ciu);

        var a = Reload(f, "t");
        AssertConsistent(a);
        Assert.Equal(division, a.Division);
    }

    [Theory]
    [InlineData(Rank.Trainee, Division.Id)]
    [InlineData(Rank.SpecialAgent, Division.Hrt)]
    [InlineData(Rank.Director, Division.Hrt)]
    public async Task PromoteApplicantToAgentAsync_LeavesDivisionAndTruConsistent(Rank rank, Division division)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Applicant));

        await f.Svc.PromoteApplicantToAgentAsync("t", rank, division, false, confirmOverLimit: false, Admin(), department: Department.Ciu);

        AssertConsistent(Reload(f, "t"));
    }

    [Fact]
    public async Task ConvertToInternalAsync_StartsInTheId()
    {
        using var f = Make();
        PersistPartner(f.Ctx);

        await f.Svc.ConvertToInternalAsync("t", Rank.SpecialAgent, false, Admin(), department: Department.Ciu);

        var a = Reload(f, "t");
        AssertConsistent(a);
        Assert.Equal(Division.Id, a.Division);
    }

    [Fact]
    public async Task ConvertToInternalAsync_OnlyReaderDenied()
    {
        using var f = Make();
        PersistPartner(f.Ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.ConvertToInternalAsync("t", Rank.SpecialAgent, false, OnlyReader()));
        Assert.NotNull(Reload(f, "t").PartnerAgency);
    }

    [Theory]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.SpecialAgent)]
    [InlineData(Rank.Director)]
    public async Task RankChangeAsync_LeavesDivisionAndTruConsistent(Rank target)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SeniorSpecialAgent,
            cfg: a => { a.Division = Division.Hrt; a.IsTRU = true; }));

        await f.Svc.RankChangeAsync("t", target, false, Admin());

        AssertConsistent(Reload(f, "t"));
    }

    [Theory]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.Director)]
    public async Task PromotionDecideAsync_LeavesDivisionAndTruConsistent(Rank target)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SeniorSpecialAgent,
            cfg: a => { a.Division = Division.Hrt; a.IsTRU = true; }));
        using (var db = f.Ctx.NewContext())
        {
            db.AgentPromotionRequests.Add(new NOOSE_Website.Data.Entities.Personnel.AgentPromotionRequest
            {
                Id = "req-c", AgentId = "t", TargetRank = target, Status = PromotionStatus.Requested,
            });
            db.SaveChanges();
        }

        await f.Svc.PromotionDecideAsync("req-c", approved: true, note: null, false, Admin());

        var a = Reload(f, "t");
        AssertConsistent(a);
        Assert.Equal(target == Rank.Trainee ? Division.Id : Division.Hrt, a.Division);
    }

    [Fact]
    public async Task ReleaseAsPartnerAsync_ClearsDivisionAndTru()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending, rank: Rank.SpecialAgent,
            cfg: a => { a.Division = Division.Hrt; a.IsTRU = true; }));

        await f.Svc.ReleaseAsPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Member), false, Admin());

        var a = Reload(f, "t");
        Assert.Null(a.Division);
        Assert.False(a.IsTRU);
    }

    [Fact]
    public async Task ConvertToPartnerAsync_ClearsDivisionAndTru()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent, cfg: a => { a.Division = Division.Hrt; a.IsTRU = true; }),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        await f.Svc.ConvertToPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSMD, PartnerRank.Member), false, Admin("keepadmin"));

        var a = Reload(f, "t");
        Assert.Null(a.Division);
        Assert.False(a.IsTRU);
    }

    [Fact]
    public async Task PromotionDecideAsync_DemotionToTrainee_KeepsTheAdministration()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, rank: Rank.SpecialAgent,
            cfg: a => a.IsHRB = true));
        using (var db = f.Ctx.NewContext())
        {
            db.AgentPromotionRequests.Add(new NOOSE_Website.Data.Entities.Personnel.AgentPromotionRequest
            {
                Id = "req-down", AgentId = "t", TargetRank = Rank.Trainee, Status = PromotionStatus.Requested,
            });
            db.SaveChanges();
        }

        await f.Svc.PromotionDecideAsync("req-down", approved: true, note: null, false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Rank.Trainee, a.Rank);
        Assert.True(a.IsHRB);
    }

    [Fact]
    public async Task TeamLeadSetAsync_OnlyReaderDenied()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.TeamLeadSetAsync("t", true, OnlyReader()));
    }

    [Fact]
    public async Task AdminSetAsync_RequiresAdmin()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.AdminSetAsync("t", true, Leader()));
    }

    [Fact]
    public async Task AdminSetAsync_SelfStripBlocked()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("me", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.AdminSetAsync("me", false, Admin("me")));
    }

    [Fact]
    public async Task AdminSetAsync_LastAdminBlocked()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("only", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.AdminSetAsync("only", false, Admin("other")));
    }

    [Fact]
    public async Task AdminSetAsync_GrantsAdmin()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await f.Svc.AdminSetAsync("t", true, Admin());

        Assert.True(Reload(f, "t").IsAdmin);
    }

    // ---- block / unblock / delete ----

    [Fact]
    public async Task BlockAsync_SelfThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("me", AgentStatus.Active));

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.BlockAsync("me", "x", Admin("me")));
    }

    [Fact]
    public async Task Block_Then_Unblock()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await f.Svc.BlockAsync("t", "spy", Admin());
        Assert.Equal(AgentStatus.Blocked, Reload(f, "t").Status);

        await f.Svc.UnblockAsync("t", Admin());
        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.Null(a.BlockedReason);
    }

    [Fact]
    public async Task Becoming_selectable_again_restarts_the_inactivity_count()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("blocked", AgentStatus.Blocked, Rank.SpecialAgent),
            NewAgent("gone", AgentStatus.Terminated, Rank.SpecialAgent),
            NewAgent("partner", AgentStatus.Active,
                cfg: a => { a.PartnerAgency = PartnerAgency.LSPD; a.PartnerRank = PartnerRank.Member; }),
            NewAgent("tl", AgentStatus.Active, Rank.SpecialAgent, a => a.IsTeamLead = true),
            NewAgent("plain", AgentStatus.Active, Rank.SpecialAgent));
        var before = DateTime.UtcNow.AddSeconds(-1);

        await f.Svc.UnblockAsync("blocked", Admin());
        await f.Svc.TerminationRevokeAsync("gone", Admin());
        await f.Svc.ConvertToInternalAsync("partner", Rank.SpecialAgent, false, Admin(), department: Department.Ciu);
        await f.Svc.TeamLeadSetAsync("tl", false, Admin());
        // becoming oversight is no return to the roster, and clearing a flag that was never set is none either
        await f.Svc.TeamLeadSetAsync("plain", false, Admin());
        Assert.Null(Reload(f, "plain").ActiveSinceAt);
        await f.Svc.TeamLeadSetAsync("plain", true, Admin());

        foreach (var id in new[] { "blocked", "gone", "partner", "tl" })
        {
            Assert.True(Reload(f, id).ActiveSinceAt > before, id);
        }
        Assert.Null(Reload(f, "plain").ActiveSinceAt);
    }

    [Fact]
    public async Task DeleteAccountAsync_SelfThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("me", AgentStatus.Active));

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.DeleteAccountAsync("me", Admin("me")));
    }

    [Fact]
    public async Task DeleteAccountAsync_ReadOnlySupervisionIsRefusedByTheWriteGuard()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));
        var supervision = ClaimsPrincipalBuilder.Agent("aufsicht").WithRank(Rank.Director).AsTeamLead().Build();

        var refusal = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.DeleteAccountAsync("t", supervision));

        Assert.Contains("Nur-Lese", refusal.Message);
        using var db = f.Ctx.NewContext();
        Assert.True(db.Users.Any(u => u.Id == "t"));
    }

    [Fact]
    public async Task DeleteAccountAsync_RemovesUser_WritesAudit()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("t", AgentStatus.Active, cfg: a => a.Codename = "Gone"),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        await f.Svc.DeleteAccountAsync("t", Admin("keepadmin"));

        using var db = f.Ctx.NewContext();
        Assert.False(db.Users.Any(u => u.Id == "t"));
        Assert.True(db.AuditLogs.Any(l => l.EntityId == "t" && l.Action == AuditAction.Deleted));
    }

    [Fact]
    public async Task DeleteAccountAsync_LeavesNoSapRecordWithoutAMemberAndLogsTheName()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("t", AgentStatus.Active, cfg: a => a.Codename = "Gone"),
            NewAgent("stays", AgentStatus.Active, Rank.SpecialAgent),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));
        using (var seed = f.Ctx.NewContext())
        {
            seed.People.AddRange(
                Seed.Person("alone", configure: p => p.SecrecyLevel = DocumentClassification.Sap),
                Seed.Person("shared", configure: p => p.SecrecyLevel = DocumentClassification.Sap));
            seed.SapGrants.AddRange(
                new SapGrant { EntityType = "Person", EntityId = "alone", AgentId = "t" },
                new SapGrant { EntityType = "Person", EntityId = "shared", AgentId = "t" },
                new SapGrant { EntityType = "Person", EntityId = "shared", AgentId = "stays" });
            seed.SaveChanges();
        }

        await f.Svc.DeleteAccountAsync("t", Admin("keepadmin"));

        using var db = f.Ctx.NewContext();
        // Board, before, after
        Assert.Equal(DocumentClassification.Leadership, db.People.Single(p => p.Id == "alone").SecrecyLevel);
        Assert.Equal(DocumentClassification.Sap, db.People.Single(p => p.Id == "shared").SecrecyLevel);
        Assert.Equal("stays", db.SapGrants.Single().AgentId);
        var lists = db.AuditLogs.Where(l => l.EntityType == nameof(SapGrant)).ToList();
        Assert.Equal(["alone", "shared"], lists.Select(l => l.EntityId).Order());
        Assert.All(lists, l => Assert.Equal("Gone",
            Assert.Single(AuditDisplay.Parse(l.ChangesJson), c => c.Field == SapGrantService.RemovedField).Alt));
        var level = Assert.Single(db.AuditLogs.Where(l => l.EntityType == "Person").ToList());
        Assert.Equal("alone", level.EntityId);
        Assert.Equal(DocumentClassificationDisplay.Label(DocumentClassification.Leadership),
            Assert.Single(AuditDisplay.Parse(level.ChangesJson, entityType: "Person")).New);
    }

    [Fact]
    public async Task DeleteAccountAsync_TerminatedWithoutBlacklistIsDeleted()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("t", AgentStatus.Terminated),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        Assert.Empty(await f.Svc.GetBlacklistedAgentIdsAsync(Admin("keepadmin")));
        await f.Svc.DeleteAccountAsync("t", Admin("keepadmin"));

        using var db = f.Ctx.NewContext();
        Assert.False(db.Users.Any(u => u.Id == "t"));
    }

    [Fact]
    public async Task DeleteAccountAsync_BlacklistedThrows()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("t", AgentStatus.Active),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));
        SeedBlacklist(f, "t");

        Assert.Equal(["t"], await f.Svc.GetBlacklistedAgentIdsAsync(Admin("keepadmin")));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.DeleteAccountAsync("t", Admin("keepadmin")));

        using var db = f.Ctx.NewContext();
        Assert.True(db.Users.Any(u => u.Id == "t"));
    }

    [Fact]
    public async Task DeleteAccountAsync_LastAdminThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("only", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.DeleteAccountAsync("only", Admin("other")));
    }

    // ---- end partner access ----

    private static Agent NewPartner(string id = "p")
        => NewAgent(id, AgentStatus.Active, cfg: a =>
        {
            a.PartnerAgency = PartnerAgency.LSPD;
            a.PartnerRank = PartnerRank.Member;
            a.PartnerUnitId = PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Member);
            a.IsPartnerUnitLead = true;
        });

    [Fact]
    public async Task EndPartnerAccessAsync_MakesACitizenAndClearsThePartnerFields()
    {
        using var f = Make();
        Persist(f.Ctx, NewPartner());
        var before = Reload(f, "p").SecurityStamp;

        await f.Svc.EndPartnerAccessAsync("p", "  Ausscheiden aus dem Parlament  ", Admin());

        var a = Reload(f, "p");
        Assert.Equal(AgentStatus.Civilian, a.Status);
        Assert.Null(a.PartnerAgency);
        Assert.Null(a.PartnerRank);
        Assert.Null(a.PartnerUnitId);
        Assert.False(a.IsPartnerUnitLead);
        Assert.Null(a.TerminatedAt);
        Assert.NotEqual(before, a.SecurityStamp);
        Assert.True(AgentStatusRules.MayHoldSession(a.Status));
        using var db = f.Ctx.NewContext();
        Assert.True(db.AuditLogs.Any(l => l.EntityId == "p" && l.ChangesJson!.Contains("Ausscheiden aus dem Parlament")));
    }

    [Fact]
    public async Task EndPartnerAccessAsync_AdministrationMayEndIt()
    {
        using var f = Make();
        Persist(f.Ctx, NewPartner(), NewAgent("ad", AgentStatus.Active));

        await f.Svc.EndPartnerAccessAsync("p", "weg", Administration());

        Assert.Equal(AgentStatus.Civilian, Reload(f, "p").Status);
    }

    [Fact]
    public async Task EndPartnerAccessAsync_InternalAgentThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, Rank.SpecialAgent));

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.EndPartnerAccessAsync("t", "weg", Admin()));
        Assert.Equal(AgentStatus.Active, Reload(f, "t").Status);
    }

    [Fact]
    public async Task EndPartnerAccessAsync_TerminatedPartnerThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewPartner());
        await f.Svc.TerminateAsync("p", "weg", createNote: false, postDiscord: false, Admin());

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.EndPartnerAccessAsync("p", "weg", Admin()));
    }

    [Fact]
    public async Task EndPartnerAccessAsync_NeedsAReason()
    {
        using var f = Make();
        Persist(f.Ctx, NewPartner());

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.EndPartnerAccessAsync("p", "  ", Admin()));
        Assert.Equal(AgentStatus.Active, Reload(f, "p").Status);
    }

    [Fact]
    public async Task EndPartnerAccessAsync_ReadOnlyActorThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewPartner());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Svc.EndPartnerAccessAsync("p", "weg", OnlyReader()));
        Assert.Equal(AgentStatus.Active, Reload(f, "p").Status);
    }

    [Fact]
    public async Task EndPartnerAccessAsync_SelfThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewPartner("admin"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.EndPartnerAccessAsync("admin", "weg", Admin()));
    }

    // ---- terminate ----

    [Fact]
    public async Task TerminateAsync_SetsStatusAndFields()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, Rank.SpecialAgent, a => a.Codename = "Falcon"));
        var before = Reload(f, "t").SecurityStamp;

        await f.Svc.TerminateAsync("t", "  Dienstvergehen  ", createNote: false, postDiscord: false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Terminated, a.Status);
        Assert.NotNull(a.TerminatedAt);
        Assert.Equal("admin", a.TerminatedById);
        Assert.Equal("Chief", a.TerminatedByName);
        Assert.Equal("Dienstvergehen", a.TerminationReason);
        Assert.Equal(Rank.SpecialAgent, a.Rank); // last rank is kept for the roster column
        Assert.NotEqual(before, a.SecurityStamp);
    }

    private static void SeedGrants(Fixture f, string agentId)
    {
        using var db = f.Ctx.NewContext();
        db.AgentClearanceGrants.AddRange(
            new AgentClearanceGrant { Id = "open", AgentId = agentId, Program = ClearanceProgram.Rap, GrantedAt = DateTime.UtcNow },
            new AgentClearanceGrant { Id = "dated", AgentId = agentId, Program = ClearanceProgram.Aap, GrantedAt = DateTime.UtcNow, ValidUntil = DateTime.UtcNow.AddDays(3) },
            new AgentClearanceGrant { Id = "ended", AgentId = agentId, Program = ClearanceProgram.Aap, GrantedAt = DateTime.UtcNow.AddDays(-9), ValidUntil = DateTime.UtcNow.AddDays(-1) });
        db.SaveChanges();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Leaving_the_house_ends_the_running_clearance_grants_for_good(bool terminated)
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("t", AgentStatus.Active, Rank.SpecialAgent, a => a.Codename = "Falcon"),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));
        SeedGrants(f, "t");

        if (terminated)
        {
            await f.Svc.TerminateAsync("t", "Dienstvergehen", createNote: false, postDiscord: false, Admin("keepadmin"));
            await f.Svc.TerminationRevokeAsync("t", Admin("keepadmin"));
        }
        else
        {
            await f.Svc.ConvertToPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSMD, PartnerRank.Member), false, Admin("keepadmin"));
            await f.Svc.ConvertToInternalAsync("t", Rank.SpecialAgent, false, Admin("keepadmin"), department: Department.Ciu);
        }

        using var db = f.Ctx.NewContext();
        Assert.Equal(AgentStatus.Active, Reload(f, "t").Status);
        // history stays
        Assert.Equal("ended", Assert.Single(db.AgentClearanceGrants.ToList()).Id);
        var log = db.AuditLogs.Where(l => l.EntityType == nameof(AgentClearanceGrant)).ToList();
        Assert.Equal(["dated", "open"], log.Select(l => l.EntityId).Order());
        Assert.All(log, l => Assert.Equal(AuditAction.Deleted, l.Action));
    }

    [Theory]
    [InlineData("release")]
    [InlineData("partner")]
    [InlineData("applicant")]
    public async Task A_new_account_starts_without_an_old_clearance_grant(string way)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", way == "applicant" ? AgentStatus.Applicant : AgentStatus.Pending));
        SeedGrants(f, "t");

        await (way switch
        {
            "release" => f.Svc.ReleaseAsync("t", Rank.SpecialAgent, Division.Id, false, false, Admin(), department: Department.Ciu),
            "partner" => f.Svc.ReleaseAsPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSMD, PartnerRank.Member), false, Admin()),
            _ => f.Svc.PromoteApplicantToAgentAsync("t", Rank.SpecialAgent, Division.Id, false, false, Admin(), department: Department.Ciu),
        });

        using var db = f.Ctx.NewContext();
        Assert.Equal(AgentStatus.Active, Reload(f, "t").Status);
        Assert.Equal("ended", Assert.Single(db.AgentClearanceGrants.ToList()).Id);
        Assert.Equal(2, db.AuditLogs.Count(l => l.EntityType == nameof(AgentClearanceGrant) && l.Action == AuditAction.Deleted));
    }

    [Fact]
    public async Task A_block_keeps_clearance_grants_like_rank_and_flags()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, Rank.SpecialAgent));
        SeedGrants(f, "t");

        await f.Svc.BlockAsync("t", "Prüfung", Admin());

        using var db = f.Ctx.NewContext();
        Assert.Equal(3, db.AgentClearanceGrants.Count());
    }

    [Fact]
    public async Task TerminateAsync_DropsAdminRights()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("t", AgentStatus.Active, cfg: a => a.IsAdmin = true),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        await f.Svc.TerminateAsync("t", "weg", createNote: false, postDiscord: false, Admin("keepadmin"));

        Assert.False(Reload(f, "t").IsAdmin);
    }

    [Fact]
    public async Task TerminateAsync_LeavesNoRecruitmentBan()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, cfg: a =>
        {
            a.Codename = "Falcon";
            a.RealName = "John Doe";
            a.DiscordId = "999";
        }));

        await f.Svc.TerminateAsync("t", "Verrat", createNote: false, postDiscord: false, Admin());

        using var db = f.Ctx.NewContext();
        Assert.Empty(db.Bewerbungssperren.Where(s => s.AgentId == "t"));
    }

    [Fact]
    public async Task TerminateAsync_KeepsTemporaryBan()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));
        using (var seed = f.Ctx.NewContext())
        {
            seed.Bewerbungssperren.Add(new Bewerbungssperre
            {
                AgentId = "t",
                IsBlacklist = false,
                BannedUntil = DateTime.UtcNow.AddDays(7),
            });
            seed.SaveChanges();
        }

        await f.Svc.TerminateAsync("t", "weg", createNote: false, postDiscord: false, Admin());

        using var db = f.Ctx.NewContext();
        var sperre = Assert.Single(db.Bewerbungssperren.Where(s => s.AgentId == "t"));
        Assert.False(sperre.IsBlacklist);
    }

    [Fact]
    public async Task TerminateAsync_CreateNoteFlagControlsPersonnelEntry()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("with", AgentStatus.Active), NewAgent("without", AgentStatus.Active));

        await f.Svc.TerminateAsync("with", "Grund A", createNote: true, postDiscord: false, Admin());
        await f.Svc.TerminateAsync("without", "Grund B", createNote: false, postDiscord: false, Admin());

        using var db = f.Ctx.NewContext();
        var note = Assert.Single(db.AgentNotes.Where(n => n.AgentId == "with"));
        Assert.Equal(AgentNoteKind.Termination, note.Kind);
        Assert.Contains("Grund A", note.Text);
        Assert.Empty(db.AgentNotes.Where(n => n.AgentId == "without"));
    }

    [Fact]
    public async Task TerminateAsync_NoteEscapesReasonHtml()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await f.Svc.TerminateAsync("t", "<script>alert(1)</script>", createNote: true, postDiscord: false, Admin());

        using var db = f.Ctx.NewContext();
        var note = Assert.Single(db.AgentNotes.Where(n => n.AgentId == "t"));
        Assert.DoesNotContain("<script>", note.Text);
    }

    [Fact]
    public async Task TerminateAsync_PostDiscordFlagControlsWebhook()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await f.Svc.TerminateAsync("t", "weg", createNote: false, postDiscord: false, Admin());

        await f.Discord.DidNotReceiveWithAnyArgs().PushTerminationAsync(
            default!, default!, default, default, default, default!, default);
    }

    [Fact]
    public async Task TerminateAsync_PostsToTheTerminationChannelNotThePersonnelOne()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, cfg: a => a.RealName = "David Kowalski"));

        await f.Svc.TerminateAsync("t", "Eigenwunsch", createNote: false, postDiscord: true, Admin());

        await f.Discord.Received(1).PushTerminationAsync(
            "t",
            Arg.Is<string>(s => s.Contains("David Kowalski")),
            "admin",
            "Chief",
            Arg.Any<DateTime>(),
            "Eigenwunsch",
            "/personal/t",
            Arg.Any<CancellationToken>());
        // the generic personnel embed stays for the other note kinds
        await f.Discord.DidNotReceiveWithAnyArgs().PushPersonnelEntryAsync(
            default!, default!, default!, default, default!, default!, default);
    }

    [Fact]
    public async Task TerminateAsync_SelfThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("me", AgentStatus.Active));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.TerminateAsync("me", "weg", false, false, Admin("me")));
    }

    [Fact]
    public async Task TerminateAsync_EmptyReasonThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.TerminateAsync("t", "   ", false, false, Admin()));
    }

    [Fact]
    public async Task TerminateAsync_AlreadyTerminatedThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Terminated));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.TerminateAsync("t", "weg", false, false, Admin()));
    }

    [Fact]
    public async Task TerminateAsync_ApplicantThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Applicant));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.TerminateAsync("t", "weg", false, false, Admin()));
    }

    [Fact]
    public async Task TerminateAsync_LastAdminThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("only", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.TerminateAsync("only", "weg", false, false, Admin("other")));
    }

    [Fact]
    public async Task TerminateAsync_BootstrapAdminThrows()
    {
        using var f = Make(bootstrapDiscordId: "4711");
        Persist(f.Ctx, NewAgent("boot", AgentStatus.Active, cfg: a => a.DiscordId = "4711"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.TerminateAsync("boot", "weg", false, false, Admin()));
    }

    [Fact]
    public async Task TerminateAsync_JuniorDenied()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.TerminateAsync("t", "weg", false, false, Junior()));
    }

    // The read-only barrier interceptor is absent under SQLite, so this proves the explicit guard carries it.
    [Fact]
    public async Task TerminateAsync_OnlyReaderDenied()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.TerminateAsync("t", "weg", false, false, OnlyReader()));
    }

    private static ClaimsPrincipal Administration(string id = "ad")
        => ClaimsPrincipalBuilder.Agent(id).AsHrb().WithRank(Rank.SpecialAgent).WithCodename("Ad").Build();

    [Fact]
    public async Task TerminateAsync_AdministrationTerminatesAnAgent()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, Rank.SpecialAgent), NewAgent("ad", AgentStatus.Active));

        await f.Svc.TerminateAsync("t", "weg", false, false, Administration());

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Terminated, a.Status);
        Assert.Equal("ad", a.TerminatedById);
    }

    [Theory]
    [InlineData("lead")]
    [InlineData("admin")]
    [InlineData("member")]
    public async Task TerminateAsync_AdministrationSparesLeadershipAdminsAndOwnMembers(string target)
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("lead", AgentStatus.Active, Rank.SectionChief),
            NewAgent("admin", AgentStatus.Active, Rank.SpecialAgent, a => a.IsAdmin = true),
            NewAgent("member", AgentStatus.Active, Rank.SpecialAgent, a => a.IsHRB = true),
            NewAgent("ad", AgentStatus.Active));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.TerminateAsync(target, "weg", false, false, Administration()));
        Assert.NotEqual(AgentStatus.Terminated, Reload(f, target).Status);
    }

    [Fact]
    public async Task TerminateAsync_LeadershipStillTerminatesAnAdministrationMember()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("member", AgentStatus.Active, Rank.SpecialAgent, a => a.IsHRB = true));

        await f.Svc.TerminateAsync("member", "weg", false, false, Leader());

        Assert.Equal(AgentStatus.Terminated, Reload(f, "member").Status);
    }

    [Fact]
    public async Task TerminateAsync_RelatedActorDenied()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active), NewAgent("lead", AgentStatus.Active, Rank.SectionChief));
        using (var seed = f.Ctx.NewContext())
        {
            var (a, b) = NOOSE_Website.Services.Administration.PersonalRelationRules.Pair("t", "lead");
            seed.AgentRelationships.Add(new NOOSE_Website.Data.Entities.Administration.AgentRelationship
            {
                AgentAId = a,
                AgentBId = b,
                Kind = AgentRelationshipKind.Marriage,
            });
            seed.SaveChanges();
        }

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.TerminateAsync("t", "weg", false, false, Leader()));
    }

    [Fact]
    public async Task TerminationRevokeAsync_AdministrationRevokes()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Terminated, Rank.SpecialAgent), NewAgent("ad", AgentStatus.Active));

        await f.Svc.TerminationRevokeAsync("t", Administration());

        Assert.Equal(AgentStatus.Active, Reload(f, "t").Status);
    }

    [Fact]
    public async Task TerminateAsync_WritesAuditLog()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await f.Svc.TerminateAsync("t", "Verrat", false, false, Admin());

        using var db = f.Ctx.NewContext();
        Assert.Contains(db.AuditLogs.Where(l => l.EntityId == "t" && l.Action == AuditAction.Modified),
            l => l.ChangesJson != null && l.ChangesJson.Contains("Gek"));
    }

    [Fact]
    public async Task UnblockAsync_TerminatedThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Terminated));

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.UnblockAsync("t", Admin()));
    }

    [Fact]
    public async Task TerminationRevokeAsync_RestoresAgent()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, Rank.SpecialAgent));
        await f.Svc.TerminateAsync("t", "Irrtum", createNote: true, postDiscord: false, Admin());

        await f.Svc.TerminationRevokeAsync("t", Admin());

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.Null(a.TerminatedAt);
        Assert.Null(a.TerminatedById);
        Assert.Null(a.TerminatedByName);
        Assert.Null(a.TerminationReason);
        Assert.Equal(Rank.SpecialAgent, a.Rank);

        using var db = f.Ctx.NewContext();
        Assert.Empty(db.Bewerbungssperren.Where(s => s.AgentId == "t"));
        // the personnel-file entry survives as the historical record
        Assert.Single(db.AgentNotes.Where(n => n.AgentId == "t"));
    }

    [Fact]
    public async Task TerminationRevokeAsync_KeepsHandSetBlacklist()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));
        await f.Svc.TerminateAsync("t", "Irrtum", createNote: false, postDiscord: false, Admin());
        SeedBlacklist(f, "t");

        await f.Svc.TerminationRevokeAsync("t", Admin());

        using var db = f.Ctx.NewContext();
        Assert.True(Assert.Single(db.Bewerbungssperren.Where(s => s.AgentId == "t")).IsBlacklist);
    }

    private static void SeedBlacklist(Fixture f, string agentId)
    {
        using var seed = f.Ctx.NewContext();
        seed.Bewerbungssperren.Add(new Bewerbungssperre { AgentId = agentId, IsBlacklist = true, Reason = "von Hand" });
        seed.SaveChanges();
    }

    [Fact]
    public async Task TerminationRevokeAsync_NotTerminatedThrows()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active));

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.TerminationRevokeAsync("t", Admin()));
    }

    [Fact]
    public async Task TerminationRevokeAsync_OnlyReaderDenied()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Terminated));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.TerminationRevokeAsync("t", OnlyReader()));
    }

    [Fact]
    public async Task GetSelectableAsync_ExcludesTerminated()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("live", AgentStatus.Active), NewAgent("gone", AgentStatus.Terminated));

        var result = await f.Svc.GetSelectableAsync();

        Assert.Contains(result, a => a.Id == "live");
        Assert.DoesNotContain(result, a => a.Id == "gone");
    }

    [Fact]
    public async Task GetAllAsync_IncludesTerminated()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("gone", AgentStatus.Terminated));

        Assert.Contains(await f.Svc.GetAllAsync(), a => a.Id == "gone");
    }

    // ---- profile picture ----

    [Fact]
    public async Task AvatarSetAsync_BelowLeadership_StagesForRelease()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));

        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));

        var agent = Reload(f, "jr");
        Assert.Null(agent.AvatarFileName);
        Assert.NotNull(agent.PendingAvatarFileName);
        Assert.Equal("image/png", agent.PendingAvatarContentType);
        Assert.NotNull(agent.AvatarRequestedAt);
        Assert.True(File.Exists(Path.Combine(f.AvatarPath, agent.PendingAvatarFileName!)));
    }

    [Fact]
    public async Task AvatarSetAsync_Leadership_AppliesInstantly()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("lead", AgentStatus.Active, Rank.SpecialAgentInCharge));

        await f.Svc.AvatarSetAsync("lead", Image(), "image/jpeg", 32, Leader("lead"));

        var agent = Reload(f, "lead");
        Assert.NotNull(agent.AvatarFileName);
        Assert.Equal("image/jpeg", agent.AvatarContentType);
        Assert.Null(agent.PendingAvatarFileName);
        Assert.Null(agent.AvatarRequestedAt);
    }

    [Fact]
    public async Task AvatarSetAsync_SecondUpload_ReplacesStagedFile()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));

        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));
        var first = Reload(f, "jr").PendingAvatarFileName!;
        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));
        var second = Reload(f, "jr").PendingAvatarFileName!;

        Assert.NotEqual(first, second);
        Assert.False(File.Exists(Path.Combine(f.AvatarPath, first)));
        Assert.True(File.Exists(Path.Combine(f.AvatarPath, second)));
    }

    [Theory]
    [InlineData("application/pdf")]
    [InlineData("text/plain")]
    [InlineData("")]
    public async Task AvatarSetAsync_Throws_OnDisallowedType(string contentType)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.AvatarSetAsync("jr", Image(), contentType, 32, Junior("jr")));

        Assert.Null(Reload(f, "jr").PendingAvatarFileName);
    }

    [Fact]
    public async Task AvatarSetAsync_Throws_WhenTooLarge()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));
        var tooBig = new FileUploadOptions().AvatarMaxBytes + 1;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.AvatarSetAsync("jr", Image(), "image/png", tooBig, Junior("jr")));

        Assert.Null(Reload(f, "jr").PendingAvatarFileName);
    }

    [Fact]
    public async Task AvatarSetAsync_Throws_ForForeignAccount_EvenAsLeadership()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));

        // leadership moderates by removing, it never uploads on someone else's behalf
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Leader()));
    }

    [Fact]
    public async Task AvatarSetAsync_Throws_ForOnlyReader()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("ro", AgentStatus.Active, Rank.Director, a => a.IsTeamLead = true));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.AvatarSetAsync("ro", Image(), "image/png", 32, OnlyReader("ro")));
    }

    [Fact]
    public async Task AvatarSetAsync_Throws_ForPartner()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("pa", AgentStatus.Active, Rank.Trainee, a => a.PartnerAgency = PartnerAgency.LSPD));
        var partner = ClaimsPrincipalBuilder.Agent("pa").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.AvatarSetAsync("pa", Image(), "image/png", 32, partner));
    }

    [Fact]
    public async Task AvatarApproveAsync_MovesStagedToActive_AndNotifies()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));
        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));
        var staged = Reload(f, "jr").PendingAvatarFileName!;

        await f.Svc.AvatarApproveAsync("jr", Leader());

        var agent = Reload(f, "jr");
        Assert.Equal(staged, agent.AvatarFileName);
        Assert.Equal("image/png", agent.AvatarContentType);
        Assert.Null(agent.PendingAvatarFileName);
        Assert.Null(agent.AvatarRequestedAt);
        Assert.True(File.Exists(Path.Combine(f.AvatarPath, staged)));
        await f.Notifications.Received(1).NotifyAsync("jr", NotificationType.Account,
            Arg.Any<string>(), "/profil", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AvatarApproveAsync_DeletesThePreviousPicture()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));

        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));
        await f.Svc.AvatarApproveAsync("jr", Leader());
        var first = Reload(f, "jr").AvatarFileName!;

        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));
        await f.Svc.AvatarApproveAsync("jr", Leader());
        var second = Reload(f, "jr").AvatarFileName!;

        Assert.NotEqual(first, second);
        Assert.False(File.Exists(Path.Combine(f.AvatarPath, first)));
        Assert.True(File.Exists(Path.Combine(f.AvatarPath, second)));
    }

    [Fact]
    public async Task AvatarApproveAsync_Throws_WithoutStagedPicture()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.AvatarApproveAsync("jr", Leader()));
    }

    [Fact]
    public async Task AvatarApproveAsync_Throws_ForNonLeadership()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));
        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Svc.AvatarApproveAsync("jr", Junior("other")));
    }

    [Fact]
    public async Task AvatarRejectAsync_DropsStaged_KeepsActive()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee,
            a => { a.AvatarFileName = "alt.png"; a.AvatarContentType = "image/png"; }));
        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));
        var staged = Reload(f, "jr").PendingAvatarFileName!;

        await f.Svc.AvatarRejectAsync("jr", "unpassend", Leader());

        var agent = Reload(f, "jr");
        Assert.Equal("alt.png", agent.AvatarFileName);
        Assert.Null(agent.PendingAvatarFileName);
        Assert.Null(agent.AvatarRequestedAt);
        Assert.False(File.Exists(Path.Combine(f.AvatarPath, staged)));
    }

    [Fact]
    public async Task AvatarRejectAsync_Throws_ForNonLeadership()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));
        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Svc.AvatarRejectAsync("jr", "nein", Junior("other")));
    }

    [Fact]
    public async Task LookSetAsync_StoresAndClearsTheLook()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));
        var look = new PersonLook { Hair = HairStyle.Long };

        await f.Svc.LookSetAsync("jr", look, Junior("jr"));
        Assert.Equal(PersonLook.Stored(look), Reload(f, "jr").Look);

        await f.Svc.LookSetAsync("jr", null, Leader());
        Assert.Null(Reload(f, "jr").Look);
    }

    [Fact]
    public async Task LookSetAsync_ForeignAccount_NeedsThePersonnelOffice()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));
        var look = new PersonLook { Hair = HairStyle.Long };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Svc.LookSetAsync("jr", look, Junior("other")));
        Assert.Null(Reload(f, "jr").Look);

        await f.Svc.LookSetAsync("jr", look, HrbMember());
        Assert.NotNull(Reload(f, "jr").Look);
    }

    [Fact]
    public async Task AvatarRemoveAsync_OwnAccount_ClearsBothAndDeletesFiles()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee));
        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));
        await f.Svc.AvatarApproveAsync("jr", Leader());
        var active = Reload(f, "jr").AvatarFileName!;
        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));
        var staged = Reload(f, "jr").PendingAvatarFileName!;

        await f.Svc.AvatarRemoveAsync("jr", Junior("jr"));

        var agent = Reload(f, "jr");
        Assert.Null(agent.AvatarFileName);
        Assert.Null(agent.AvatarContentType);
        Assert.Null(agent.PendingAvatarFileName);
        Assert.Null(agent.AvatarRequestedAt);
        Assert.False(File.Exists(Path.Combine(f.AvatarPath, active)));
        Assert.False(File.Exists(Path.Combine(f.AvatarPath, staged)));
    }

    [Fact]
    public async Task AvatarRemoveAsync_ForeignAccount_LeadershipOnly()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee,
            a => { a.AvatarFileName = "alt.png"; a.AvatarContentType = "image/png"; }));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Svc.AvatarRemoveAsync("jr", Junior("other")));
        Assert.Equal("alt.png", Reload(f, "jr").AvatarFileName);

        await f.Svc.AvatarRemoveAsync("jr", Leader());
        Assert.Null(Reload(f, "jr").AvatarFileName);
    }

    [Fact]
    public async Task GetPendingAvatarsAsync_ListsOnlyStaged_OrderedByRequest()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("a", AgentStatus.Active, Rank.Trainee),
            NewAgent("b", AgentStatus.Active, Rank.Trainee),
            NewAgent("c", AgentStatus.Active, Rank.Trainee,
                a => { a.AvatarFileName = "aktiv.png"; a.AvatarContentType = "image/png"; }));
        await f.Svc.AvatarSetAsync("b", Image(), "image/png", 32, Junior("b"));
        await f.Svc.AvatarSetAsync("a", Image(), "image/png", 32, Junior("a"));

        var pending = await f.Svc.GetPendingAvatarsAsync();

        Assert.Equal(new[] { "b", "a" }, pending.Select(x => x.Id));
    }

    [Fact]
    public async Task FindByAvatarFileAsync_MatchesActiveAndStaged()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("act", AgentStatus.Active, Rank.Trainee,
                a => { a.AvatarFileName = "aktiv.png"; a.AvatarContentType = "image/png"; }),
            NewAgent("jr", AgentStatus.Active, Rank.Trainee));
        await f.Svc.AvatarSetAsync("jr", Image(), "image/png", 32, Junior("jr"));
        var staged = Reload(f, "jr").PendingAvatarFileName!;

        Assert.Equal("act", (await f.Svc.FindByAvatarFileAsync("aktiv.png"))?.Id);
        Assert.Equal("jr", (await f.Svc.FindByAvatarFileAsync(staged))?.Id);
        Assert.Null(await f.Svc.FindByAvatarFileAsync("unbekannt.png"));
        Assert.Null(await f.Svc.FindByAvatarFileAsync(""));
    }

    // ---- turning an agent into a partner strips the rank: the fine gate ----

    [Theory]
    [InlineData(Rank.Director)]
    [InlineData(Rank.SpecialAgent)]
    public async Task ConvertToPartnerAsync_BoardMayConvertAnybody(Rank target)
    {
        using var f = Make();
        PersistHolder(f, "board", Rank.AssistantDirector);
        Persist(f.Ctx, Member("t", target, Division.Hrt));

        await f.Svc.ConvertToPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Member), false, Holder("board", Rank.AssistantDirector));

        Assert.Null(Reload(f, "t").Rank);
    }

    [Fact]
    public async Task ConvertToPartnerAsync_AdminMayConvertABoardMember()
    {
        using var f = Make();
        Persist(f.Ctx, Member("t", Rank.Director, Division.Id));

        await f.Svc.ConvertToPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Member), false, Admin());

        Assert.Equal(PartnerAgency.LSPD, Reload(f, "t").PartnerAgency);
    }

    [Theory]
    [InlineData(Division.Id, Rank.SpecialAgent, true)]
    [InlineData(Division.Hrt, Rank.SpecialAgent, false)]
    [InlineData(Division.Id, Rank.SectionChief, false)]
    [InlineData(Division.Id, Rank.Director, false)]
    public async Task ConvertToPartnerAsync_SectionChiefOnlyInTheOwnDivisionBelowSectionChief(Division home, Rank current, bool allowed)
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, Member("t", current, home));

        var call = () => f.Svc.ConvertToPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Member), false, Holder("sc", Rank.SectionChief));

        if (allowed)
        {
            await call();
            Assert.Null(Reload(f, "t").Rank);
        }
        else
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(call);
            Assert.Equal(current, Reload(f, "t").Rank);
        }
    }

    [Fact]
    public async Task ConvertToPartnerAsync_SpecialAgentInChargeIsRefused()
    {
        using var f = Make();
        PersistHolder(f, "sac", Rank.SpecialAgentInCharge);
        Persist(f.Ctx, Member("t", Rank.Director, Division.Id), Member("u", Rank.Trainee, Division.Id));

        foreach (var id in new[] { "t", "u" })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Svc.ConvertToPartnerAsync(
                id, PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Member), false, Holder("sac", Rank.SpecialAgentInCharge)));
            Assert.NotNull(Reload(f, id).Rank);
        }
    }

    // ---- soft seat limits on the rank write paths ----

    private static Agent[] BoardSeats(int count)
        => Enumerable.Range(0, count)
            .Select(i => NewAgent($"b{i}", AgentStatus.Active, Rank.AssistantDirector, a => a.Division = Division.Id))
            .ToArray();

    [Fact]
    public async Task RankChangeAsync_PromotionIntoAFullBoardNeedsConfirmation()
    {
        using var f = Make();
        Persist(f.Ctx, BoardSeats(DivisionDisplay.BoardLimit));
        Persist(f.Ctx, Member("t", Rank.SectionChief, Division.Id));

        var ex = await Assert.ThrowsAsync<DivisionLimitExceededException>(
            () => f.Svc.RankChangeAsync("t", Rank.AssistantDirector, false, Admin()));
        Assert.Equal(Rank.SectionChief, Reload(f, "t").Rank);

        await f.Svc.RankChangeAsync("t", Rank.AssistantDirector, true, Admin());
        Assert.Equal(Rank.AssistantDirector, Reload(f, "t").Rank);
        Assert.Contains("4 von 4", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RankChangeAsync_DemotionOutOfTheBoardIntoAFullHomeDivisionNeedsConfirmation()
    {
        using var f = Make();
        Persist(f.Ctx, Seats(Division.Hrt, DivisionDisplay.Limit(Division.Hrt), "hrt"));
        Persist(f.Ctx, Member("t", Rank.AssistantDirector, Division.Hrt));

        await Assert.ThrowsAsync<DivisionLimitExceededException>(
            () => f.Svc.RankChangeAsync("t", Rank.SpecialAgent, false, Admin(), Department.Giu));
        Assert.Equal(Rank.AssistantDirector, Reload(f, "t").Rank);

        await f.Svc.RankChangeAsync("t", Rank.SpecialAgent, true, Admin(), Department.Giu);
        Assert.Equal(Rank.SpecialAgent, Reload(f, "t").Rank);
    }

    [Fact]
    public async Task RankChangeAsync_StayingInTheSameUnitNeedsNoSeat()
    {
        using var f = Make();
        Persist(f.Ctx, Seats(Division.Hrt, DivisionDisplay.Limit(Division.Hrt) + 1, "hrt"));

        await f.Svc.RankChangeAsync("hrt0", Rank.SeniorSpecialAgent, false, Admin());

        Assert.Equal(Rank.SeniorSpecialAgent, Reload(f, "hrt0").Rank);
    }

    [Fact]
    public async Task PromotionDecideAsync_ApprovalIntoAFullBoardNeedsConfirmationButARejectionDoesNot()
    {
        using var f = Make();
        Persist(f.Ctx, BoardSeats(DivisionDisplay.BoardLimit));
        Persist(f.Ctx, Member("t", Rank.SectionChief, Division.Id));
        PersistRequest(f.Ctx, "t", Rank.AssistantDirector);

        await Assert.ThrowsAsync<DivisionLimitExceededException>(
            () => f.Svc.PromotionDecideAsync("req", true, null, false, Admin()));
        Assert.Equal(PromotionStatus.Requested, RequestStatus(f));
        Assert.Equal(Rank.SectionChief, Reload(f, "t").Rank);

        await f.Svc.PromotionDecideAsync("req", false, null, false, Admin());
        Assert.Equal(PromotionStatus.Rejected, RequestStatus(f));
    }

    [Fact]
    public async Task PromotionDecideAsync_ApprovalIntoAFullBoardSucceedsWithConfirmation()
    {
        using var f = Make();
        Persist(f.Ctx, BoardSeats(DivisionDisplay.BoardLimit));
        Persist(f.Ctx, Member("t", Rank.SectionChief, Division.Id));
        PersistRequest(f.Ctx, "t", Rank.AssistantDirector);

        await f.Svc.PromotionDecideAsync("req", true, null, true, Admin());

        Assert.Equal(Rank.AssistantDirector, Reload(f, "t").Rank);
        Assert.Equal(PromotionStatus.Approved, RequestStatus(f));
    }

    [Fact]
    public async Task ConvertToInternalAsync_FullDivisionNeedsConfirmation()
    {
        using var f = Make();
        Persist(f.Ctx, Seats(Division.Id, DivisionDisplay.Limit(Division.Id), "id"));
        PersistPartner(f.Ctx);

        await Assert.ThrowsAsync<DivisionLimitExceededException>(
            () => f.Svc.ConvertToInternalAsync("t", Rank.SpecialAgent, false, Admin(), department: Department.Ciu));
        Assert.NotNull(Reload(f, "t").PartnerAgency);

        await f.Svc.ConvertToInternalAsync("t", Rank.SpecialAgent, true, Admin(), department: Department.Ciu);
        Assert.Equal(Division.Id, Reload(f, "t").Division);
    }

    [Fact]
    public async Task ConvertToInternalAsync_SectionChiefStartsTheFormerPartnerInTheirDivision()
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Hrt);
        PersistPartner(f.Ctx);

        await f.Svc.ConvertToInternalAsync("t", Rank.SpecialAgent, false, Holder("sc", Rank.SectionChief));

        Assert.Equal(Division.Hrt, Reload(f, "t").Division);
    }

    // ---- Discord role sync ----

    private static AgentJob RoleJob(string agentId) => new(agentId, DiscordRoleSyncReason.AgentChanged);

    [Fact]
    public async Task Rank_change_enqueues_the_agent()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, Rank.Trainee));

        await f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, Admin(), department: Department.Ciu);

        Assert.Equal(RoleJob("t"), Assert.Single(f.RoleSync.Jobs));
    }

    [Fact]
    public async Task Terminate_enqueues_the_agent()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, Rank.SpecialAgent));

        await f.Svc.TerminateAsync("t", "weg", createNote: false, postDiscord: false, Admin());

        Assert.Equal(RoleJob("t"), Assert.Single(f.RoleSync.Jobs));
    }

    [Fact]
    public async Task Release_and_unblock_enqueue_the_agent()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("new", AgentStatus.Pending), NewAgent("bl", AgentStatus.Blocked, Rank.Trainee));

        await f.Svc.ReleaseAsync("new", Rank.SpecialAgent, Division.Hrt, isHRB: false, confirmOverLimit: false, Admin(), department: Department.Ciu);
        await f.Svc.UnblockAsync("bl", Admin());

        Assert.Equal([RoleJob("new"), RoleJob("bl")], f.RoleSync.Jobs);
    }

    [Fact]
    public async Task Master_data_change_enqueues_the_agent()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, Rank.Trainee));

        await f.Svc.MasterDataChangeAsync("t", null, "Neu", "2", Admin());

        Assert.Equal(RoleJob("t"), Assert.Single(f.RoleSync.Jobs));
    }

    [Fact]
    public async Task Master_data_without_new_stamp_does_not_enqueue()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("jr", AgentStatus.Active, Rank.Trainee,
            a => { a.AvatarFileName = "alt.png"; a.AvatarContentType = "image/png"; }));

        await f.Svc.AvatarRemoveAsync("jr", Leader());

        Assert.Null(Reload(f, "jr").AvatarFileName);
        Assert.Empty(f.RoleSync.Jobs);
    }

    [Fact]
    public async Task A_refused_write_enqueues_nothing()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, Rank.Trainee));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, Junior()));

        Assert.Empty(f.RoleSync.Jobs);
    }

    [Fact]
    public async Task Discord_failure_never_fails_the_write()
    {
        using var f = Make();
        f.RoleSync.Fault = new InvalidOperationException("queue is broken");
        Persist(f.Ctx, NewAgent("t", AgentStatus.Active, Rank.SpecialAgent));

        await f.Svc.TerminateAsync("t", "weg", createNote: false, postDiscord: false, Admin());

        Assert.Equal(AgentStatus.Terminated, Reload(f, "t").Status);
    }

    [Fact]
    public async Task Delete_enqueues_discord_id_of_former_agent_only()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("former", AgentStatus.Active, Rank.SpecialAgent, a => a.DiscordId = "200000000000000001"),
            NewAgent("left", AgentStatus.Terminated, Rank.SpecialAgent, a => a.DiscordId = "200000000000000002"),
            NewAgent("pending", AgentStatus.Pending, cfg: a => a.DiscordId = "200000000000000003"),
            NewAgent("partner", AgentStatus.Active, Rank.SpecialAgent,
                a => { a.PartnerAgency = PartnerAgency.LSPD; a.DiscordId = "200000000000000004"; }),
            NewAgent("noid", AgentStatus.Active, Rank.SpecialAgent, a => a.DiscordId = ""),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        foreach (var id in new[] { "pending", "partner", "noid" })
        {
            await f.Svc.DeleteAccountAsync(id, Admin("keepadmin"));
        }
        Assert.Empty(f.RoleSync.Jobs);

        await f.Svc.DeleteAccountAsync("former", Admin("keepadmin"));
        await f.Svc.DeleteAccountAsync("left", Admin("keepadmin"));

        Assert.Equal(
        [
            new DeletedJob("200000000000000001", false, DiscordRoleSyncReason.AccountDeleted),
            new DeletedJob("200000000000000002", false, DiscordRoleSyncReason.AccountDeleted),
        ], f.RoleSync.Jobs);
    }

    [Fact]
    public async Task Deleting_a_team_lead_enqueues_the_team_lead_flag()
    {
        using var f = Make();
        Persist(f.Ctx,
            NewAgent("lead", AgentStatus.Active, Rank.SpecialAgent,
                a => { a.IsTeamLead = true; a.DiscordId = "200000000000000001"; }),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        await f.Svc.DeleteAccountAsync("lead", Admin("keepadmin"));

        Assert.Equal(new DeletedJob("200000000000000001", TeamLead: true, DiscordRoleSyncReason.AccountDeleted),
            Assert.Single(f.RoleSync.Jobs));
    }

    [Fact]
    public async Task A_refused_delete_enqueues_nothing()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("only", AgentStatus.Active, Rank.Director, a => a.IsAdmin = true));

        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Svc.DeleteAccountAsync("only", Admin("other")));

        Assert.Empty(f.RoleSync.Jobs);
    }

    [Fact]
    public async Task Discord_failure_never_fails_the_delete()
    {
        using var f = Make();
        f.RoleSync.Fault = new InvalidOperationException("queue is broken");
        Persist(f.Ctx,
            NewAgent("t", AgentStatus.Active, Rank.SpecialAgent),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        await f.Svc.DeleteAccountAsync("t", Admin("keepadmin"));

        using var db = f.Ctx.NewContext();
        Assert.False(db.Users.Any(u => u.Id == "t"));
    }

    // ---- departments ----

    private static ClaimsPrincipal HrbMember(string id = "hrb")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).AsHrb().WithCodename("Hrb").Build();

    private static Agent ActiveAgent(string id, Rank rank, Department? department = null, Action<Agent>? cfg = null)
        => NewAgent(id, AgentStatus.Active, rank, a =>
        {
            a.Department = department;
            cfg?.Invoke(a);
        });

    /// <summary>The hint text of every audit row of one agent.</summary>
    private static List<string> AuditHints(Fixture f, string agentId)
    {
        using var db = f.Ctx.NewContext();
        return db.AuditLogs.Where(l => l.EntityId == agentId).AsEnumerable()
            .Select(l => System.Text.Json.JsonDocument.Parse(l.ChangesJson!).RootElement)
            .Where(e => e.TryGetProperty("hint", out _))
            .Select(e => e.GetProperty("hint").GetString()!)
            .ToList();
    }

    // -- DepartmentSetAsync --

    [Fact]
    public async Task DepartmentSetAsync_StoresTheDepartmentRotatesTheStampAndAudits()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent));
        var stamp = Reload(f, "t").SecurityStamp;

        await f.Svc.DepartmentSetAsync("t", Department.Giu, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Department.Giu, a.Department);
        Assert.NotEqual(stamp, a.SecurityStamp);
        Assert.Contains("Department — → GIU", AuditHints(f, "t"));
    }

    [Fact]
    public async Task DepartmentSetAsync_ChangesAnExistingDepartment()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SeniorSpecialAgent, Department.Giu));

        await f.Svc.DepartmentSetAsync("t", Department.Doa, Admin());

        Assert.Equal(Department.Doa, Reload(f, "t").Department);
        Assert.Contains("Department GIU → DOA", AuditHints(f, "t"));
    }

    [Fact]
    public async Task DepartmentSetAsync_QueuesTheRoleSync()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent));

        await f.Svc.DepartmentSetAsync("t", Department.Ciu, Admin());

        Assert.Equal(RoleJob("t"), Assert.Single(f.RoleSync.Jobs));
    }

    [Theory]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    [InlineData(Rank.AssistantDirector)]
    [InlineData(Rank.Director)]
    public async Task DepartmentSetAsync_TheLeadershipHoldsNone(Rank rank)
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", rank));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.DepartmentSetAsync("t", Department.Ciu, Admin()));

        Assert.Equal("Ein Department gibt es nur von Special Agent bis unter Deputy Section Chief.", ex.Message);
        Assert.Null(Reload(f, "t").Department);
        Assert.Empty(f.RoleSync.Jobs);
    }

    [Theory]
    [InlineData(Rank.SpecialAgent)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public async Task DepartmentSetAsync_DepartmentRanksMayNotClear(Rank rank)
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", rank, Department.Giu));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.DepartmentSetAsync("t", null, Admin()));

        Assert.Equal(DepartmentRules.RequiredMessage, ex.Message);
        Assert.Equal(Department.Giu, Reload(f, "t").Department);
    }

    [Theory]
    [InlineData(Rank.AssistantDirector)]
    [InlineData(Rank.Director)]
    public async Task DepartmentSetAsync_AllowedForTheBoard(Rank actorRank)
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent));

        await f.Svc.DepartmentSetAsync("t", Department.Doa, Holder("board", actorRank));

        Assert.Equal(Department.Doa, Reload(f, "t").Department);
    }

    /// <summary>A lead without the flag leaves departments to the Administration.</summary>
    [Theory]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    public async Task DepartmentSetAsync_RefusedForTheLeadershipWithoutTheAdministrationDivision(Rank actorRank)
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent));

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.DepartmentSetAsync("t", Department.Doa, Holder("lead", actorRank)));

        Assert.Equal(Permission.StaffingDenied, ex.Message);
        Assert.Null(Reload(f, "t").Department);
        Assert.Empty(f.RoleSync.Jobs);
    }

    [Fact]
    public async Task DepartmentSetAsync_AllowedForAMemberOfTheAdministrationDivision()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent));

        await f.Svc.DepartmentSetAsync("t", Department.Giu, HrbMember());

        Assert.Equal(Department.Giu, Reload(f, "t").Department);
    }

    [Fact]
    public async Task DepartmentSetAsync_AllowedForAnAdminWithoutALeadingRank()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent));

        await f.Svc.DepartmentSetAsync("t", Department.Ciu, AdminWithoutBoardRank());

        Assert.Equal(Department.Ciu, Reload(f, "t").Department);
    }

    [Theory]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.SpecialAgent)]
    [InlineData(Rank.SeniorSpecialAgent)]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public async Task DepartmentSetAsync_RefusedBelowTheLeadershipWithoutTheAdministrationDivision(Rank actorRank)
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.DepartmentSetAsync("t", Department.Giu, Holder("sac", actorRank)));

        Assert.Null(Reload(f, "t").Department);
        Assert.Empty(f.RoleSync.Jobs);
    }

    [Fact]
    public async Task DepartmentSetAsync_RefusedForReadOnlySupervisionAndDemo()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.DepartmentSetAsync("t", Department.Giu, OnlyReader()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.DepartmentSetAsync("t", Department.Giu, NOOSE_Website.Infrastructure.DemoIdentity.BuildPrincipal()));

        Assert.Null(Reload(f, "t").Department);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Rank.Trainee)]
    public async Task DepartmentSetAsync_ATraineeOrAnAccountWithoutRankHasNone(Rank? rank)
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", rank ?? Rank.Trainee, cfg: a => a.Rank = rank));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.DepartmentSetAsync("t", Department.Giu, Admin()));

        Assert.Null(Reload(f, "t").Department);
        Assert.Empty(f.RoleSync.Jobs);
    }

    [Theory]
    [InlineData(AgentStatus.Pending)]
    [InlineData(AgentStatus.Blocked)]
    [InlineData(AgentStatus.Terminated)]
    [InlineData(AgentStatus.Applicant)]
    public async Task DepartmentSetAsync_OnlyForActiveAgents(AgentStatus status)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", status, Rank.SpecialAgent));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.DepartmentSetAsync("t", Department.Giu, Admin()));

        Assert.Null(Reload(f, "t").Department);
    }

    [Fact]
    public async Task DepartmentSetAsync_APartnerHasNone()
    {
        using var f = Make();
        PersistPartner(f.Ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.DepartmentSetAsync("t", Department.Giu, Admin()));

        Assert.Null(Reload(f, "t").Department);
    }

    [Fact]
    public async Task DepartmentSetAsync_UnknownAgentThrows()
    {
        using var f = Make();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.DepartmentSetAsync("nope", Department.Giu, Admin()));
    }

    // -- ranks --

    [Theory]
    [InlineData(Rank.SpecialAgent)]
    [InlineData(Rank.SeniorSpecialAgent)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public async Task ReleaseAsync_FromSpecialAgentToSpecialAgentInChargeWithoutADepartment_Throws(Rank rank)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.ReleaseAsync("t", rank, Division.Id, isHRB: false, confirmOverLimit: false, Admin()));

        Assert.Equal(DepartmentRules.RequiredMessage, ex.Message);
        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Pending, a.Status);
        Assert.Null(a.Rank);
        Assert.Null(a.Department);
    }

    [Theory]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    [InlineData(Rank.AssistantDirector)]
    public async Task ReleaseAsync_IntoTheLeadershipWithoutADepartment_Passes(Rank rank)
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t", rank, Division.Id, isHRB: false, confirmOverLimit: false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.Equal(rank, a.Rank);
        Assert.Null(a.Department);
    }

    [Fact]
    public async Task ReleaseAsync_IntoTheLeadershipDropsASentDepartment()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t", Rank.DeputySectionChief, Division.Id, isHRB: false, confirmOverLimit: false, Admin(),
            department: Department.Giu);

        Assert.Null(Reload(f, "t").Department);
    }

    [Fact]
    public async Task ReleaseAsync_WithADepartment_StoresItAndNamesItInTheAudit()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t", Rank.SpecialAgent, Division.Id, isHRB: false, confirmOverLimit: false, Admin(),
            department: Department.Giu);

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.Equal(Department.Giu, a.Department);
        Assert.Contains(AuditHints(f, "t"), h => h.Contains("GIU", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReleaseAsync_ATraineeNeedsNoDepartmentAndKeepsNone()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending), NewAgent("u", AgentStatus.Pending));

        await f.Svc.ReleaseAsync("t", Rank.Trainee, Division.Id, isHRB: false, confirmOverLimit: false, Admin());
        // dropped for Trainee
        await f.Svc.ReleaseAsync("u", Rank.Trainee, Division.Id, isHRB: false, confirmOverLimit: false, Admin(),
            department: Department.Giu);

        Assert.Null(Reload(f, "t").Department);
        Assert.Null(Reload(f, "u").Department);
    }

    [Fact]
    public async Task PromoteApplicantToAgentAsync_WithoutADepartment_Throws()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Applicant));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.PromoteApplicantToAgentAsync("t", Rank.SpecialAgent, Division.Id, false, false, Admin()));

        Assert.Equal(DepartmentRules.RequiredMessage, ex.Message);
        Assert.Equal(AgentStatus.Applicant, Reload(f, "t").Status);
    }

    [Fact]
    public async Task PromoteApplicantToAgentAsync_WithADepartment_StoresIt()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Applicant));

        await f.Svc.PromoteApplicantToAgentAsync("t", Rank.SpecialAgent, Division.Id, false, false, Admin(),
            department: Department.Doa);

        var a = Reload(f, "t");
        Assert.Equal(AgentStatus.Active, a.Status);
        Assert.Equal(Department.Doa, a.Department);
    }

    [Fact]
    public async Task ConvertToInternalAsync_WithoutADepartment_Throws()
    {
        using var f = Make();
        PersistPartner(f.Ctx);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.ConvertToInternalAsync("t", Rank.SpecialAgent, false, Admin()));

        Assert.Equal(DepartmentRules.RequiredMessage, ex.Message);
        Assert.Equal(PartnerAgency.DoJ, Reload(f, "t").PartnerAgency);
    }

    [Fact]
    public async Task ConvertToInternalAsync_WithADepartment_StoresIt()
    {
        using var f = Make();
        PersistPartner(f.Ctx);

        await f.Svc.ConvertToInternalAsync("t", Rank.SpecialAgent, false, Admin(), department: Department.Giu);

        var a = Reload(f, "t");
        Assert.Null(a.PartnerAgency);
        Assert.Equal(Department.Giu, a.Department);
        Assert.Contains(AuditHints(f, "t"), h => h.Contains("GIU", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Rank.Trainee)]
    public async Task RankChangeAsync_IntoSpecialAgentWithoutADepartment_Throws(Rank? from)
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", from ?? Rank.Trainee, cfg: a => a.Rank = from));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.RankChangeAsync("t", Rank.SpecialAgent, false, Admin()));

        Assert.Equal(DepartmentRules.RequiredMessage, ex.Message);
        var a = Reload(f, "t");
        Assert.Equal(from, a.Rank);
        Assert.Null(a.Department);
    }

    [Fact]
    public async Task RankChangeAsync_IntoSpecialAgentWithADepartment_StoresItAndNamesItInTheAudit()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.Trainee));

        await f.Svc.RankChangeAsync("t", Rank.SpecialAgent, false, Admin(), department: Department.Giu);

        var a = Reload(f, "t");
        Assert.Equal(Rank.SpecialAgent, a.Rank);
        Assert.Equal(Department.Giu, a.Department);
        Assert.Contains(AuditHints(f, "t"), h => h.Contains("Department → GIU", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RankChangeAsync_BetweenDepartmentRanksKeepsTheDepartment()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent, Department.Ciu));

        await f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Rank.SeniorSpecialAgent, a.Rank);
        Assert.Equal(Department.Ciu, a.Department);
    }

    [Fact]
    public async Task RankChangeAsync_DemotionToTraineeClearsTheDepartment()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent, Department.Giu));

        await f.Svc.RankChangeAsync("t", Rank.Trainee, false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Rank.Trainee, a.Rank);
        Assert.Null(a.Department);
        Assert.Contains(AuditHints(f, "t"), h => h.Contains("Department entfernt", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.AssistantDirector)]
    public async Task RankChangeAsync_PromotionIntoTheLeadershipClearsTheDepartment(Rank target)
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgentInCharge, Department.Giu));

        await f.Svc.RankChangeAsync("t", target, false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(target, a.Rank);
        Assert.Null(a.Department);
        Assert.Contains(AuditHints(f, "t"), h => h.Contains("Department entfernt", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RankChangeAsync_DemotionFromTheLeadershipNeedsADepartment()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.DeputySectionChief));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.RankChangeAsync("t", Rank.SpecialAgentInCharge, false, Admin()));
        Assert.Equal(DepartmentRules.RequiredMessage, ex.Message);
        Assert.Equal(Rank.DeputySectionChief, Reload(f, "t").Rank);

        await f.Svc.RankChangeAsync("t", Rank.SpecialAgentInCharge, false, Admin(), department: Department.Ciu);
        Assert.Equal(Department.Ciu, Reload(f, "t").Department);
    }

    /// <summary>Outside the Administration a department entry stays open.</summary>
    [Fact]
    public async Task RankChangeAsync_SectionChiefWithoutHrbLeavesTheDepartmentOpen()
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.Trainee, Division.Id));

        await f.Svc.RankChangeAsync("t", Rank.SpecialAgent, false, Holder("sc", Rank.SectionChief));

        var a = Reload(f, "t");
        Assert.Equal(Rank.SpecialAgent, a.Rank);
        Assert.Null(a.Department);
        Assert.True(DepartmentRules.IsPending(a));
    }

    [Fact]
    public async Task RankChangeAsync_SectionChiefWithoutHrbMayNotSendADepartment()
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.Trainee, Division.Id));

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Svc.RankChangeAsync("t", Rank.SpecialAgent, false, Holder("sc", Rank.SectionChief), Department.Giu));

        Assert.Equal(DepartmentRules.AssignDenied, ex.Message);
        var a = Reload(f, "t");
        Assert.Equal(Rank.Trainee, a.Rank);
        Assert.Null(a.Department);
    }

    [Fact]
    public async Task RankChangeAsync_BoardEntryStillNeedsADepartment()
    {
        using var f = Make();
        PersistHolder(f, "board", Rank.AssistantDirector);
        Persist(f.Ctx, Member("t", Rank.Trainee, Division.Id));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.RankChangeAsync("t", Rank.SpecialAgent, false, Holder("board", Rank.AssistantDirector)));
        Assert.Equal(DepartmentRules.RequiredMessage, ex.Message);

        await f.Svc.RankChangeAsync("t", Rank.SpecialAgent, false, Holder("board", Rank.AssistantDirector), Department.Doa);
        Assert.Equal(Department.Doa, Reload(f, "t").Department);
    }

    [Fact]
    public async Task ReleaseAsync_AdministrationMemberEntryStillNeedsADepartment()
    {
        using var f = Make();
        PersistHolder(f, "board", Rank.DeputyDirector);
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.ReleaseAsync("t", Rank.SpecialAgent, Division.Id, false, false, Holder("board", Rank.DeputyDirector)));

        Assert.Equal(DepartmentRules.RequiredMessage, ex.Message);
        Assert.Equal(AgentStatus.Pending, Reload(f, "t").Status);
    }

    /// <summary>A legacy agent keeps working on an unrelated rank change.</summary>
    [Theory]
    [InlineData(Rank.SpecialAgent, Rank.SeniorSpecialAgent)]
    [InlineData(Rank.SeniorSpecialAgent, Rank.SpecialAgent)]
    public async Task RankChangeAsync_ALegacyAgentWithoutDepartmentIsNotBlockedAndStaysPending(Rank from, Rank to)
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", from));

        await f.Svc.RankChangeAsync("t", to, false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(to, a.Rank);
        Assert.Null(a.Department);
        Assert.True(DepartmentRules.IsPending(a));
    }

    [Fact]
    public async Task RankChangeAsync_ALegacyAgentMayGetItsDepartmentWithTheNextRankChange()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent));

        await f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, Admin(), department: Department.Doa);

        var a = Reload(f, "t");
        Assert.Equal(Department.Doa, a.Department);
        Assert.False(DepartmentRules.IsPending(a));
    }

    [Fact]
    public async Task PromotionDecideAsync_IntoSpecialAgentWithoutADepartment_ThrowsAndLeavesTheRequestOpen()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.Trainee));
        PromotionRequest(f, "t", Rank.SpecialAgent);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => f.Svc.PromotionDecideAsync("req1", approved: true, note: null, false, Admin()));

        Assert.Equal(DepartmentRules.RequiredMessage, ex.Message);
        Assert.Equal(PromotionStatus.Requested, RequestStatus(f, "req1"));
        Assert.Equal(Rank.Trainee, Reload(f, "t").Rank);
    }

    [Fact]
    public async Task PromotionDecideAsync_IntoSpecialAgentWithADepartment_StoresIt()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.Trainee));
        PromotionRequest(f, "t", Rank.SpecialAgent);

        await f.Svc.PromotionDecideAsync("req1", approved: true, note: null, false, Admin(), department: Department.Giu);

        var a = Reload(f, "t");
        Assert.Equal(Rank.SpecialAgent, a.Rank);
        Assert.Equal(Department.Giu, a.Department);
        Assert.Contains(AuditHints(f, "t"), h => h.Contains("Department → GIU", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PromotionDecideAsync_IntoTheLeadershipClearsTheDepartment()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgentInCharge, Department.Doa));
        PromotionRequest(f, "t", Rank.DeputySectionChief);

        await f.Svc.PromotionDecideAsync("req1", approved: true, note: null, false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Rank.DeputySectionChief, a.Rank);
        Assert.Null(a.Department);
        Assert.Contains(AuditHints(f, "t"), h => h.Contains("Department entfernt", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PromotionDecideAsync_SectionChiefWithoutHrbLeavesTheDepartmentOpen()
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        Persist(f.Ctx, Member("t", Rank.Trainee, Division.Id));
        PromotionRequest(f, "t", Rank.SpecialAgent);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.Svc.PromotionDecideAsync(
            "req1", approved: true, note: null, false, Holder("sc", Rank.SectionChief), department: Department.Giu));
        Assert.Equal(PromotionStatus.Requested, RequestStatus(f, "req1"));

        await f.Svc.PromotionDecideAsync("req1", approved: true, note: null, false, Holder("sc", Rank.SectionChief));

        var a = Reload(f, "t");
        Assert.Equal(Rank.SpecialAgent, a.Rank);
        Assert.True(DepartmentRules.IsPending(a));
    }

    /// <summary>Refusing a request needs no department.</summary>
    [Fact]
    public async Task PromotionDecideAsync_RejectingNeedsNoDepartment()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.Trainee));
        PromotionRequest(f, "t", Rank.SpecialAgent);

        await f.Svc.PromotionDecideAsync("req1", approved: false, note: "noch nicht", false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(PromotionStatus.Rejected, RequestStatus(f, "req1"));
        Assert.Equal(Rank.Trainee, a.Rank);
        Assert.Null(a.Department);
    }

    [Fact]
    public async Task PromotionDecideAsync_ALegacyAgentWithoutDepartmentIsNotBlockedAndStaysPending()
    {
        using var f = Make();
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent));
        PromotionRequest(f, "t", Rank.SeniorSpecialAgent);

        await f.Svc.PromotionDecideAsync("req1", approved: true, note: null, false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(Rank.SeniorSpecialAgent, a.Rank);
        Assert.True(DepartmentRules.IsPending(a));
    }

    // -- partners --

    [Fact]
    public async Task ConvertToPartnerAsync_ClearsTheDepartment()
    {
        using var f = Make();
        Persist(f.Ctx,
            ActiveAgent("t", Rank.SpecialAgent, Department.Giu),
            NewAgent("keepadmin", AgentStatus.Active, cfg: a => a.IsAdmin = true));

        await f.Svc.ConvertToPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSMD, PartnerRank.Member), false, Admin("keepadmin"));

        var a = Reload(f, "t");
        Assert.Equal(PartnerAgency.LSMD, a.PartnerAgency);
        Assert.Null(a.Rank);
        Assert.Null(a.Department);
    }

    [Fact]
    public async Task ReleaseAsPartnerAsync_ClearsTheDepartment()
    {
        using var f = Make();
        Persist(f.Ctx, NewAgent("t", AgentStatus.Pending, rank: Rank.SpecialAgent, cfg: a => a.Department = Department.Doa));

        await f.Svc.ReleaseAsPartnerAsync("t", PartnerUnits.ForLegacy(PartnerAgency.LSPD, PartnerRank.Member), false, Admin());

        var a = Reload(f, "t");
        Assert.Equal(PartnerAgency.LSPD, a.PartnerAgency);
        Assert.Null(a.Department);
    }

    // -- evaluation block --

    [Fact]
    public async Task A_raise_without_a_recent_good_evaluation_is_blocked_on_both_ways()
    {
        using var f = Make();
        PersistHolder(f, "sc", Rank.SectionChief, Division.Id);
        PersistHolder(f, "board", Rank.AssistantDirector);
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent, Department.Giu, a => a.Division = Division.Id));
        PersistRequest(f.Ctx, "t", Rank.SeniorSpecialAgent);
        (int, EvaluationGrade)[][] blocked = [[], [(15, EvaluationGrade.Good)], [(1, EvaluationGrade.Poor), (3, EvaluationGrade.VeryGood)]];

        foreach (var rows in blocked)
        {
            Evaluate(f, "t", rows);
            await Assert.ThrowsAsync<EvaluationBlockException>(
                () => f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, Holder("board", Rank.AssistantDirector)));
            await Assert.ThrowsAsync<EvaluationBlockException>(
                () => f.Svc.PromotionDecideAsync("req", true, "Grund", false, Holder("board", Rank.AssistantDirector)));
            // reason is ignored
            await Assert.ThrowsAsync<EvaluationBlockException>(
                () => f.Svc.PromotionDecideAsync("req", true, "Grund", false, Holder("sc", Rank.SectionChief), evaluationOverride: "Eilt"));
        }

        Assert.Equal(Rank.SpecialAgent, Reload(f, "t").Rank);
        Assert.Equal(PromotionStatus.Requested, RequestStatus(f));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Board_and_admin_lift_the_block_with_a_reason_that_is_logged(bool admin)
    {
        using var f = Make();
        PersistHolder(f, "board", Rank.AssistantDirector);
        Persist(f.Ctx, ActiveAgent("t", Rank.SpecialAgent, Department.Giu));
        Evaluate(f, "t", (1, EvaluationGrade.Poor));
        var actor = admin ? Admin() : Holder("board", Rank.AssistantDirector);

        await Assert.ThrowsAsync<EvaluationBlockException>(
            () => f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, actor, evaluationOverride: "  "));
        await f.Svc.RankChangeAsync("t", Rank.SeniorSpecialAgent, false, actor, evaluationOverride: "Einsatz am Hafen");

        Assert.Equal(Rank.SeniorSpecialAgent, Reload(f, "t").Rank);
        using var db = f.Ctx.NewContext();
        var line = db.AuditLogs.Where(a => a.EntityId == "t").Select(a => a.ChangesJson).ToList().Single(j => j!.Contains("trotz Beurteilungssperre"));
        Assert.Contains("Einsatz am Hafen", line);
        Assert.DoesNotContain("mangelhaft", line);
    }

    [Fact]
    public async Task Demoting_and_rejecting_need_no_evaluation()
    {
        using var f = Make();
        PersistHolder(f, "board", Rank.AssistantDirector);
        Persist(f.Ctx, ActiveAgent("t", Rank.SeniorSpecialAgent, Department.Giu));
        PersistRequest(f.Ctx, "t", Rank.SpecialAgentInCharge);
        Evaluate(f, "t");

        await f.Svc.PromotionDecideAsync("req", false, null, false, Holder("board", Rank.AssistantDirector));
        await f.Svc.RankChangeAsync("t", Rank.SpecialAgent, false, Holder("board", Rank.AssistantDirector));

        Assert.Equal(Rank.SpecialAgent, Reload(f, "t").Rank);
    }
}

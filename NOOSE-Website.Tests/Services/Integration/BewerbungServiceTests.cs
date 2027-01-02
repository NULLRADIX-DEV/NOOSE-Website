using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for <see cref="BewerbungService"/> over in-memory SQLite.</summary>
public sealed class BewerbungServiceTests
{
    private const string CaseNo = "FIB-B-2026-0001";
    private static readonly DateTime T0 = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static (BewerbungService Svc, ISourcesStorageService Storage, IBewerbungssperreService Sperren,
        INotificationService Notifications, BewerbungBroadcaster Broadcaster, List<string> Reported) Build(SqliteTestContext ctx, IDbContextFactory<AppDbContext>? factory = null)
    {
        var caseNo = Substitute.For<ICaseNumberService>();
        caseNo.NextAsync(Arg.Any<AppDbContext>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(CaseNo);
        var storage = Substitute.For<ISourcesStorageService>();
        var sperren = Substitute.For<IBewerbungssperreService>();
        var notifications = Substitute.For<INotificationService>();
        var broadcaster = new BewerbungBroadcaster();
        var reported = new List<string>();
        broadcaster.Modified += id => reported.Add(id);
        var applicationCases = Substitute.For<IApplicationCaseService>();
        var logger = Substitute.For<ILogger<BewerbungService>>();
        var svc = new BewerbungService(factory ?? ctx.Factory, caseNo, storage, broadcaster, sperren, notifications, Substitute.For<IApplicantDmNotifier>(),
            FakeDiscordMembership.Always(DiscordMembership.Unknown), Substitute.For<IDiscordDmService>(), applicationCases, FakeRecruitingAutomation.With(), logger);
        return (svc, storage, sperren, notifications, broadcaster, reported);
    }

    // HRB flag on a junior rank: staffing yes, classified reading no.
    private static ClaimsPrincipal Hrb(string id = "hrb", string codename = "Falcon")
        => ClaimsPrincipalBuilder.Agent(id).AsHrb().WithRank(Rank.Trainee).WithCodename(codename).Build();

    // Rank >= SpecialAgentInCharge => leadership; MayClassifiedRead() true.
    private static ClaimsPrincipal Leader(string id = "lead", string codename = "Director")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Director).WithCodename(codename).Build();

    // Junior active agent: not HRB, not leadership.
    private static ClaimsPrincipal Junior(string id = "me")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Trainee).Build();

    // Leadership-by-rank team lead (not admin) = read-only supervision: passes the rank check, may not write.
    private static ClaimsPrincipal OnlyReader(string id = "reader")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Director).AsTeamLead().Build();

    // Public applicant (status Applicant).
    private static ClaimsPrincipal Applicant(string id = "u1")
        => ClaimsPrincipalBuilder.Agent(id).WithStatus(AgentStatus.Applicant).Build();

    // Partner account: status Active with an agency, so it may apply while keeping partner access.
    private static ClaimsPrincipal Partner(string id = "partner-1")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).WithStatus(AgentStatus.Active)
            .AsPartner(PartnerAgency.DoJ, PartnerRank.Member).Build();

    private static Bewerbung Bew(string id = "b1", string applicantUserId = "u1", string name = "Max Mustermann",
        BewerbungStatus status = BewerbungStatus.Eingereicht, Action<Bewerbung>? configure = null)
    {
        var b = new Bewerbung
        {
            Id = id,
            CaseNumber = "FIB-B-2026-" + System.Guid.NewGuid().ToString("N").Substring(0, 8),
            ApplicantUserId = applicantUserId,
            Name = name,
            Status = status,
            SubmittedAt = T0,
            CreatedAt = T0,
        };
        configure?.Invoke(b);
        return b;
    }

    private static BewerbungMessage Msg(string bewerbungId, BewerbungMessageAudience audience, string text,
        DateTime createdAt, bool fromApplicant = false)
        => new()
        {
            BewerbungId = bewerbungId,
            Audience = audience,
            Text = text,
            AuthorIsApplicant = fromApplicant,
            CreatedAt = createdAt,
        };

    private static BewerbungssperreInfo Ban(string agentId, bool blacklist, DateTime? until = null)
        => new("s1", agentId, null, "Max", null, blacklist, until, null, T0, null);

    // ---------- GetOwnAsync ----------

    [Fact]
    public async Task GetOwnAsync_ReturnsMostRecentForApplicant()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("old", "u1", configure: b => b.SubmittedAt = T0));
            db.Bewerbungen.Add(Bew("new", "u1", configure: b => b.SubmittedAt = T0.AddDays(5)));
            db.Bewerbungen.Add(Bew("other", "u2"));
            db.SaveChanges();
        }

        var own = await svc.GetOwnAsync(Applicant("u1"));

        Assert.NotNull(own);
        Assert.Equal("new", own!.Id);
    }

    [Fact]
    public async Task GetOwnAsync_NoUserId_ReturnsNull()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        Assert.Null(await svc.GetOwnAsync(ClaimsPrincipalBuilder.Anonymous()));
    }

    // ---------- SubmitAsync ----------

    [Fact]
    public async Task SubmitAsync_Applicant_CreatesApplication()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        var model = new BewerbungSubmitModel { Reliability = ReliabilityAnswers.AllNo(), References = TestReferences.One(), StreamConsent = true, Name = "  Max Mustermann  ", CoverLetter = "Mein Anschreiben" };

        var created = await svc.SubmitAsync(model, null, null, null, Applicant("u1"));

        Assert.Equal(CaseNo, created.CaseNumber);
        Assert.Equal("Max Mustermann", created.Name);
        Assert.Equal("u1", created.ApplicantUserId);
        Assert.Equal(BewerbungStatus.Eingereicht, created.Status);

        using var db = ctx.NewContext();
        var stored = Assert.Single(db.Bewerbungen.ToList());
        Assert.Equal("Max Mustermann", stored.Name);
        Assert.Equal("Mein Anschreiben", stored.CoverLetter);
        Assert.True(stored.StreamConsent);
    }

    /// <summary>A new application reaches the Administration and the Board only.</summary>
    [Fact]
    public async Task SubmitAsync_NotifiesTheAdministrationAndTheBoardOnly()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, notifications, _, _) = Build(ctx);
        using (var db = ctx.NewContext())
        {
            db.Users.AddRange(
                Seed.Agent("hrb", Rank.Trainee, configure: a => a.IsHRB = true),
                Seed.Agent("ad", Rank.AssistantDirector),
                Seed.Agent("adm", Rank.SpecialAgent, configure: a => a.IsAdmin = true),
                Seed.Agent("sc", Rank.SectionChief),
                Seed.Agent("dsc", Rank.DeputySectionChief),
                Seed.Agent("sa", Rank.SpecialAgent));
            db.SaveChanges();
        }
        var model = new BewerbungSubmitModel { Reliability = ReliabilityAnswers.AllNo(), References = TestReferences.One(), StreamConsent = true, Name = "Max Mustermann" };

        await svc.SubmitAsync(model, null, null, null, Applicant("u1"));

        await notifications.Received(1).NotifyManyAsync(
            Arg.Is<IReadOnlyCollection<string>>(ids => ids.Order().SequenceEqual(new[] { "ad", "adm", "hrb" })),
            NotificationType.Recruiting, Arg.Any<string>(), Arg.Any<string?>(), "u1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitAsync_StoresCleanedReferences()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        var model = new BewerbungSubmitModel
        {
            Reliability = ReliabilityAnswers.AllNo(),
            StreamConsent = true,
            Name = "Max",
            References =
            [
                new ApplicationReference { Name = "  Lisa Meyer ", BirthDate = new DateTime(1995, 3, 4), Phone = " 555-1234 " },
                new ApplicationReference { Name = "   ", Phone = " " },
                new ApplicationReference { Name = "Tom Berg", Phone = "555-0000" },
            ],
        };

        await svc.SubmitAsync(model, null, null, null, Applicant("u1"));

        using var db = ctx.NewContext();
        var stored = ApplicationReferences.Parse(Assert.Single(db.Bewerbungen.ToList()).ReferencesJson);
        Assert.Collection(stored,
            r =>
            {
                Assert.Equal("Lisa Meyer", r.Name);
                Assert.Equal(new DateTime(1995, 3, 4), r.BirthDate);
                Assert.Equal("555-1234", r.Phone);
            },
            r =>
            {
                Assert.Equal("Tom Berg", r.Name);
                Assert.Null(r.BirthDate);
                Assert.Equal("555-0000", r.Phone);
            });
    }

    [Fact]
    public async Task SubmitAsync_WithoutReferences_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitAsync(
            new BewerbungSubmitModel { Reliability = ReliabilityAnswers.AllNo(), StreamConsent = true, Name = "Max" },
            null, null, null, Applicant("u1")));

        Assert.Contains("Referenzperson", ex.Message);
        using var db = ctx.NewContext();
        Assert.Empty(db.Bewerbungen.ToList());
    }

    [Theory]
    [InlineData(65, 3, 0, "akademische Grad")]
    [InlineData(0, 201, 0, "Name")]
    [InlineData(0, 3, 201, "Arbeitgeber")]
    public async Task SubmitAsync_WithATooLongField_NamesTheField(int degree, int name, int employer, string field)
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitAsync(
            FieldsOfLength(degree, name, employer), null, null, null, Applicant("u1")));

        Assert.Contains(field, ex.Message);
        Assert.Contains("höchstens", ex.Message);
        using var db = ctx.NewContext();
        Assert.Empty(db.Bewerbungen.ToList());
    }

    [Fact]
    public async Task SubmitAsync_WithFieldsAtTheLimit_Stores()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await svc.SubmitAsync(FieldsOfLength(64, 200, 200), null, null, null, Applicant("u1"));

        using var db = ctx.NewContext();
        Assert.Equal(64, Assert.Single(db.Bewerbungen.ToList()).AcademicDegree!.Length);
    }

    private static BewerbungSubmitModel FieldsOfLength(int degree, int name, int employer) => new()
    {
        Reliability = ReliabilityAnswers.AllNo(),
        References = TestReferences.One(),
        StreamConsent = true,
        AcademicDegree = new string('x', degree),
        Name = new string('x', name),
        Employer = new string('x', employer),
    };

    [Fact]
    public async Task SubmitAsync_StoresARefusedStream()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await svc.SubmitAsync(new BewerbungSubmitModel { Reliability = ReliabilityAnswers.AllNo(), References = TestReferences.One(), StreamConsent = false, Name = "Max" }, null, null, null, Applicant("u1"));

        using var db = ctx.NewContext();
        Assert.False(Assert.Single(db.Bewerbungen.ToList()).StreamConsent);
    }

    [Fact]
    public async Task SubmitAsync_WithoutStreamAnswer_Throws()
    {
        // the page enforces it too, but the hub path skips the page
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SubmitAsync(new BewerbungSubmitModel { Name = "Max" }, null, null, null, Applicant("u1")));

        Assert.Contains("gestreamt", ex.Message);
        using var db = ctx.NewContext();
        Assert.Empty(db.Bewerbungen.ToList());
    }

    [Fact]
    public async Task SubmitAsync_WithAnUnansweredReliabilityQuestion_Throws()
    {
        // the page enforces it too, but the hub path skips the page
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);
        var answers = ReliabilityAnswers.AllNo();
        answers[2].Answer = null;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitAsync(
            new BewerbungSubmitModel { Reliability = answers, References = TestReferences.One(), StreamConsent = true, Name = "Max" }, null, null, null, Applicant("u1")));

        Assert.Contains("Zuverlässigkeit", ex.Message);
        using var db = ctx.NewContext();
        Assert.Empty(db.Bewerbungen.ToList());
    }

    [Fact]
    public async Task SubmitAsync_YesWithoutDetails_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);
        var answers = ReliabilityAnswers.AllNo();
        answers[0].Answer = true;
        answers[0].Details = "   ";

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SubmitAsync(
            new BewerbungSubmitModel { Reliability = answers, References = TestReferences.One(), StreamConsent = true, Name = "Max" }, null, null, null, Applicant("u1")));

        using var db = ctx.NewContext();
        Assert.Empty(db.Bewerbungen.ToList());
    }

    [Fact]
    public async Task SubmitAsync_StoresReliabilityAnswers()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);
        var answers = ReliabilityAnswers.AllNo();
        answers[2].Answer = true;
        answers[2].Details = "  Kredit bei der Maze Bank ";

        await svc.SubmitAsync(new BewerbungSubmitModel { Reliability = answers, References = TestReferences.One(), StreamConsent = true, Name = "Max" },
            null, null, null, Applicant("u1"));

        using var db = ctx.NewContext();
        var stored = ReliabilityQuestions.Parse(Assert.Single(db.Bewerbungen.ToList()).ReliabilityJson);
        Assert.Equal(ReliabilityQuestions.All.Select(q => q.Key), stored.Select(a => a.Key));
        var debts = stored[2];
        Assert.True(debts.Answer);
        Assert.Equal("Kredit bei der Maze Bank", debts.Details);
        Assert.All(stored.Where(a => a != debts), a => Assert.False(a.Answer));
    }

    [Fact]
    public async Task SubmitAsync_Partner_CreatesApplication_AndLeavesTheAccountAlone()
    {
        // a partner applies without becoming an applicant: the row is the application, the account keeps its agency
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        var model = new BewerbungSubmitModel { Reliability = ReliabilityAnswers.AllNo(), References = TestReferences.One(), StreamConsent = true, Name = "Trevor Ward", CoverLetter = "Wechsel zum FIB" };

        var created = await svc.SubmitAsync(model, null, null, null, Partner("partner-1"));

        Assert.Equal("partner-1", created.ApplicantUserId);
        Assert.Equal(BewerbungStatus.Eingereicht, created.Status);
        using var db = ctx.NewContext();
        Assert.Single(db.Bewerbungen.ToList());
    }

    [Fact]
    public async Task SubmitAsync_NonApplicant_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        var model = new BewerbungSubmitModel { Reliability = ReliabilityAnswers.AllNo(), References = TestReferences.One(), StreamConsent = true, Name = "Max" };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.SubmitAsync(model, null, null, null, ClaimsPrincipalBuilder.Agent("me").WithStatus(AgentStatus.Civilian).Build()));

        using var db = ctx.NewContext();
        Assert.Empty(db.Bewerbungen.ToList());
    }

    [Fact]
    public async Task SubmitAsync_EmptyName_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        var model = new BewerbungSubmitModel { Reliability = ReliabilityAnswers.AllNo(), References = TestReferences.One(), StreamConsent = true, Name = "   " };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SubmitAsync(model, null, null, null, Applicant("u1")));
    }

    [Fact]
    public async Task SubmitAsync_ActiveApplicationExists_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.Eingereicht));
            db.SaveChanges();
        }

        var model = new BewerbungSubmitModel { Reliability = ReliabilityAnswers.AllNo(), References = TestReferences.One(), StreamConsent = true, Name = "Max" };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SubmitAsync(model, null, null, null, Applicant("u1")));
    }

    [Fact]
    public async Task SubmitAsync_Blacklisted_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, sperren, _, _, _) = Build(ctx);
        sperren.GetActiveAsync("u1", Arg.Any<CancellationToken>()).Returns(Ban("u1", blacklist: true));

        var model = new BewerbungSubmitModel { Reliability = ReliabilityAnswers.AllNo(), References = TestReferences.One(), StreamConsent = true, Name = "Max" };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SubmitAsync(model, null, null, null, Applicant("u1")));

        using var db = ctx.NewContext();
        Assert.Empty(db.Bewerbungen.ToList());
    }

    // ---------- ListAsync ----------

    [Fact]
    public async Task ListAsync_Hrb_ReturnsNewestFirst()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("old", "u1", configure: b => b.SubmittedAt = T0));
            db.Bewerbungen.Add(Bew("new", "u2", configure: b => b.SubmittedAt = T0.AddDays(3)));
            db.SaveChanges();
        }

        var list = await svc.ListAsync(Hrb());

        Assert.Equal(new[] { "new", "old" }, list.Select(b => b.Id).ToArray());
    }

    [Fact]
    public async Task ListAsync_NonHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.ListAsync(Junior("me")));
    }

    [Fact]
    public async Task ListAsync_SectionChiefWithoutHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);
        var chief = ClaimsPrincipalBuilder.Agent("sc").WithRank(Rank.SectionChief).Build();

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.ListAsync(chief));
        Assert.Equal(Permission.StaffingDenied, ex.Message);
    }

    // ---------- GetForHrbAsync ----------

    [Fact]
    public async Task GetForHrbAsync_Hrb_ReturnsApplication()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.SaveChanges();
        }

        var found = await svc.GetForHrbAsync("b1", Leader());
        Assert.NotNull(found);
        Assert.Equal("b1", found!.Id);

        Assert.Null(await svc.GetForHrbAsync("missing", Leader()));
    }

    [Fact]
    public async Task GetForHrbAsync_NonHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GetForHrbAsync("b1", Junior("me")));
    }

    // ---------- GetForFileAccessAsync ----------

    [Fact]
    public async Task GetForFileAccessAsync_Owner_Returns()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.SaveChanges();
        }

        var byOwner = await svc.GetForFileAccessAsync("b1", Applicant("u1"));
        Assert.NotNull(byOwner);

        var byHrb = await svc.GetForFileAccessAsync("b1", Hrb());
        Assert.NotNull(byHrb);
    }

    [Fact]
    public async Task GetForFileAccessAsync_Stranger_ReturnsNull()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.SaveChanges();
        }

        // A different active agent, not HRB/leadership, not the owner.
        Assert.Null(await svc.GetForFileAccessAsync("b1", Junior("someone-else")));
    }

    [Fact]
    public async Task GetForFileAccessAsync_Missing_ReturnsNull()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        Assert.Null(await svc.GetForFileAccessAsync("missing", Hrb()));
    }

    // ---------- AssignSelfAsync ----------

    [Fact]
    public async Task AssignSelfAsync_Hrb_SetsHandler_AndReports()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, reported) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.SaveChanges();
        }

        await svc.AssignSelfAsync("b1", Hrb("hrb", "Falcon"));

        using var check = ctx.NewContext();
        var stored = check.Bewerbungen.Single(b => b.Id == "b1");
        Assert.Equal("hrb", stored.AssignedAgentId);
        Assert.Equal("Falcon", stored.AssignedAgentName);
        Assert.Equal(new[] { "b1" }, reported);
    }

    [Fact]
    public async Task AssignSelfAsync_NonHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.AssignSelfAsync("b1", Junior("me")));
    }

    private static (BewerbungService Svc, IApplicationCaseService ApplicationCases) BuildWithProvisioning(SqliteTestContext ctx)
    {
        var caseNo = Substitute.For<ICaseNumberService>();
        caseNo.NextAsync(Arg.Any<AppDbContext>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(CaseNo);
        var applicationCases = Substitute.For<IApplicationCaseService>();
        var svc = new BewerbungService(ctx.Factory, caseNo, Substitute.For<ISourcesStorageService>(),
            new BewerbungBroadcaster(), Substitute.For<IBewerbungssperreService>(),
            Substitute.For<INotificationService>(), Substitute.For<IApplicantDmNotifier>(),
            FakeDiscordMembership.Always(DiscordMembership.Unknown), Substitute.For<IDiscordDmService>(), applicationCases,
            FakeRecruitingAutomation.With(), Substitute.For<ILogger<BewerbungService>>());
        return (svc, applicationCases);
    }

    [Fact]
    public async Task AssignSelfAsync_Hrb_InvokesAutoProvisioning()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.SaveChanges();
        }
        var (svc, applicationCases) = BuildWithProvisioning(ctx);
        var hrb = Hrb("hrb", "Falcon");

        await svc.AssignSelfAsync("b1", hrb);

        await applicationCases.Received(1).EnsureSecurityCheckCaseAsync("b1", hrb, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssignSelfAsync_ProvisioningThrows_AssignmentStillSucceeds()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.SaveChanges();
        }
        var (svc, applicationCases) = BuildWithProvisioning(ctx);
        applicationCases
            .When(x => x.EnsureSecurityCheckCaseAsync(Arg.Any<string>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()))
            .Do(_ => throw new InvalidOperationException("boom"));

        await svc.AssignSelfAsync("b1", Hrb("hrb", "Falcon"));

        using var check = ctx.NewContext();
        Assert.Equal("hrb", check.Bewerbungen.Single(b => b.Id == "b1").AssignedAgentId);
    }

    [Fact]
    public async Task SetStatusAsync_StartingSecurityCheck_InvokesAutoProvisioning()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.Eingereicht));
            db.SaveChanges();
        }
        var (svc, applicationCases) = BuildWithProvisioning(ctx);
        var hrb = Hrb();

        await svc.SetStatusAsync("b1", BewerbungStatus.InSicherheitspruefung, null, hrb);

        await applicationCases.Received(1).EnsureSecurityCheckCaseAsync("b1", hrb, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetStatusAsync_OtherStep_DoesNotProvision()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.InSicherheitspruefung));
            db.SaveChanges();
        }
        var (svc, applicationCases) = BuildWithProvisioning(ctx);

        await svc.SetStatusAsync("b1", BewerbungStatus.ImVorstellungsgespraech, null, Hrb());

        await applicationCases.DidNotReceive().EnsureSecurityCheckCaseAsync(Arg.Any<string>(), Arg.Any<ClaimsPrincipal>(),
            Arg.Any<CancellationToken>());
    }

    // ---------- SetStatusAsync ----------

    [Fact]
    public async Task SetStatusAsync_ValidTransition_Updates_AndReports()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, sperren, _, _, reported) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.Eingereicht));
            db.SaveChanges();
        }

        await svc.SetStatusAsync("b1", BewerbungStatus.InSicherheitspruefung, null, Hrb());

        using var check = ctx.NewContext();
        var stored = check.Bewerbungen.Single(b => b.Id == "b1");
        Assert.Equal(BewerbungStatus.InSicherheitspruefung, stored.Status);
        // Non-terminal target does not stamp a decision.
        Assert.Null(stored.DecidedAt);
        Assert.Equal(new[] { "b1" }, reported);
        await sperren.DidNotReceive().BanAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<string?>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetStatusAsync_Reject_SetsDecision_AndBans()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, sperren, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.Eingereicht));
            db.SaveChanges();
        }

        await svc.SetStatusAsync("b1", BewerbungStatus.Abgelehnt, "Kein Fit", Hrb("hrb", "Falcon"));

        using var check = ctx.NewContext();
        var stored = check.Bewerbungen.Single(b => b.Id == "b1");
        Assert.Equal(BewerbungStatus.Abgelehnt, stored.Status);
        Assert.Equal("Falcon", stored.DecidedByName);
        Assert.NotNull(stored.DecidedAt);
        Assert.Equal("Kein Fit", stored.DecisionNote);
        await sperren.Received(1).BanAsync("u1", "b1", Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetStatusAsync_Close_Bans_LikeARejection()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, sperren, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.Eingereicht));
            db.SaveChanges();
        }

        await svc.SetStatusAsync("b1", BewerbungStatus.Geschlossen, "Doppelbewerbung", Hrb());

        using var check = ctx.NewContext();
        Assert.Equal(BewerbungStatus.Geschlossen, check.Bewerbungen.Single(b => b.Id == "b1").Status);
        await sperren.Received(1).BanAsync("u1", "b1", Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetStatusAsync_OnlyReader_Throws_BeforeDecidingOrBanning()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, sperren, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.Eingereicht));
            db.SaveChanges();
        }

        // leadership by rank but read-only: used to reject fine and lose the ban inside a swallowed catch
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.SetStatusAsync("b1", BewerbungStatus.Abgelehnt, null, OnlyReader()));

        using var check = ctx.NewContext();
        Assert.Equal(BewerbungStatus.Eingereicht, check.Bewerbungen.Single(b => b.Id == "b1").Status);
        await sperren.DidNotReceive().BanAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<string?>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetStatusAsync_TerminalSource_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.Angenommen));
            db.SaveChanges();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SetStatusAsync("b1", BewerbungStatus.InSicherheitspruefung, null, Hrb()));
    }

    [Fact]
    public async Task SetStatusAsync_NonHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.SetStatusAsync("b1", BewerbungStatus.Abgelehnt, null, Junior("me")));
    }

    // ---------- SetSecurityResultAsync ----------

    [Fact]
    public async Task SetSecurityResultAsync_Passed_AdvancesToTest()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, sperren, _, _, reported) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.InSicherheitspruefung));
            db.SaveChanges();
        }

        await svc.SetSecurityResultAsync("b1", passed: true, Hrb());

        using var check = ctx.NewContext();
        var stored = check.Bewerbungen.Single(b => b.Id == "b1");
        Assert.True(stored.SecurityCheckPassed);
        Assert.Equal(BewerbungStatus.ImTest, stored.Status);
        Assert.Equal(new[] { "b1" }, reported);
        await sperren.DidNotReceive().BanAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<string?>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetSecurityResultAsync_Failed_Rejects_AndBans()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, sperren, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.InSicherheitspruefung));
            db.SaveChanges();
        }

        await svc.SetSecurityResultAsync("b1", passed: false, Hrb("hrb", "Falcon"));

        using var check = ctx.NewContext();
        var stored = check.Bewerbungen.Single(b => b.Id == "b1");
        Assert.False(stored.SecurityCheckPassed);
        Assert.Equal(BewerbungStatus.Abgelehnt, stored.Status);
        Assert.Equal("Falcon", stored.DecidedByName);
        Assert.NotNull(stored.DecidedAt);
        Assert.False(string.IsNullOrEmpty(stored.DecisionNote));
        await sperren.Received(1).BanAsync("u1", "b1", Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetSecurityResultAsync_OnlyReader_Throws_BeforeRejectingOrBanning()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, sperren, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.InSicherheitspruefung));
            db.SaveChanges();
        }

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.SetSecurityResultAsync("b1", passed: false, OnlyReader()));

        using var check = ctx.NewContext();
        var stored = check.Bewerbungen.Single(b => b.Id == "b1");
        Assert.Equal(BewerbungStatus.InSicherheitspruefung, stored.Status);
        Assert.Null(stored.SecurityCheckPassed);
        await sperren.DidNotReceive().BanAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<string?>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetSecurityResultAsync_Terminal_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", status: BewerbungStatus.Geschlossen));
            db.SaveChanges();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SetSecurityResultAsync("b1", passed: true, Hrb()));
    }

    [Fact]
    public async Task SetSecurityResultAsync_NonHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.SetSecurityResultAsync("b1", passed: true, Junior("me")));
    }

    // ---------- LinkPersonAsync ----------

    [Fact]
    public async Task LinkPersonAsync_ValidPerson_Links()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, reported) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.People.Add(Seed.Person(id: "p1"));
            db.SaveChanges();
        }

        await svc.LinkPersonAsync("b1", "p1", Hrb());

        using var check = ctx.NewContext();
        Assert.Equal("p1", check.Bewerbungen.Single(b => b.Id == "b1").LinkedPersonId);
        Assert.Equal(new[] { "b1" }, reported);
    }

    [Fact]
    public async Task LinkPersonAsync_Null_Unlinks()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", configure: b => b.LinkedPersonId = "p1"));
            db.SaveChanges();
        }

        await svc.LinkPersonAsync("b1", null, Hrb());

        using var check = ctx.NewContext();
        Assert.Null(check.Bewerbungen.Single(b => b.Id == "b1").LinkedPersonId);
    }

    [Fact]
    public async Task LinkPersonAsync_UnknownPerson_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.SaveChanges();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.LinkPersonAsync("b1", "ghost", Hrb()));
    }

    [Fact]
    public async Task LinkPersonAsync_NonHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.LinkPersonAsync("b1", "p1", Junior("me")));
    }

    // ---------- GetLinkedPersonAsync ----------

    [Fact]
    public async Task GetLinkedPersonAsync_Leader_ReturnsInfo()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", configure: b => b.LinkedPersonId = "p1"));
            db.People.Add(Seed.Person(id: "p1", name: "Ziel", configure: p =>
            {
                p.CaseNumber = "FIB-P-2026-0042";
                p.ThreatScore = 77;
            }));
            db.SaveChanges();
        }

        var info = await svc.GetLinkedPersonAsync("b1", Leader());

        Assert.NotNull(info);
        Assert.Equal("p1", info!.PersonId);
        Assert.Equal("Ziel", info.Name);
        Assert.Equal("FIB-P-2026-0042", info.CaseNumber);
        Assert.Equal(77, info.ThreatScore);
    }

    [Fact]
    public async Task GetLinkedPersonAsync_ClassifiedHiddenFromHrb_ReturnsNull()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", configure: b => b.LinkedPersonId = "p1"));
            db.People.Add(Seed.Person(id: "p1", configure: p => p.SecrecyLevel = DocumentClassification.Leadership));
            db.SaveChanges();
        }

        // HRB member without classified-read must not see a classified person.
        Assert.Null(await svc.GetLinkedPersonAsync("b1", Hrb()));
    }

    [Fact]
    public async Task GetLinkedPersonAsync_NoLink_ReturnsNull()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.SaveChanges();
        }

        Assert.Null(await svc.GetLinkedPersonAsync("b1", Leader()));
    }

    [Fact]
    public async Task GetLinkedPersonAsync_NonHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GetLinkedPersonAsync("b1", Junior("me")));
    }

    // ---------- GetMessagesAsync ----------

    [Fact]
    public async Task GetMessagesAsync_Intern_Hrb_ReturnsInternOnly()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.BewerbungMessages.Add(Msg("b1", BewerbungMessageAudience.Intern, "erste", T0));
            db.BewerbungMessages.Add(Msg("b1", BewerbungMessageAudience.Intern, "zweite", T0.AddMinutes(5)));
            db.BewerbungMessages.Add(Msg("b1", BewerbungMessageAudience.Bewerber, "an bewerber", T0));
            db.SaveChanges();
        }

        var msgs = await svc.GetMessagesAsync("b1", BewerbungMessageAudience.Intern, Hrb());

        Assert.Equal(new[] { "erste", "zweite" }, msgs.Select(m => m.Text).ToArray());
    }

    [Fact]
    public async Task GetMessagesAsync_Intern_NonHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.GetMessagesAsync("b1", BewerbungMessageAudience.Intern, Junior("me")));
    }

    [Fact]
    public async Task GetMessagesAsync_Bewerber_Owner_Returns()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.BewerbungMessages.Add(Msg("b1", BewerbungMessageAudience.Bewerber, "hallo", T0));
            db.SaveChanges();
        }

        var msgs = await svc.GetMessagesAsync("b1", BewerbungMessageAudience.Bewerber, Applicant("u1"));

        Assert.Equal(new[] { "hallo" }, msgs.Select(m => m.Text).ToArray());
    }

    [Fact]
    public async Task GetMessagesAsync_Bewerber_Owner_HidesAgentCodename()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            var fromAgent = Msg("b1", BewerbungMessageAudience.Bewerber, "hallo", T0);
            fromAgent.AuthorName = "Falcon";
            db.BewerbungMessages.Add(fromAgent);
            db.SaveChanges();
        }

        var forApplicant = await svc.GetMessagesAsync("b1", BewerbungMessageAudience.Bewerber, Applicant("u1"));
        Assert.Null(Assert.Single(forApplicant).AuthorName);

        // HRB keeps the sender for internal accountability
        var forHrb = await svc.GetMessagesAsync("b1", BewerbungMessageAudience.Bewerber, Hrb());
        Assert.Equal("Falcon", Assert.Single(forHrb).AuthorName);
    }

    [Fact]
    public async Task GetMessagesAsync_Bewerber_Stranger_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.SaveChanges();
        }

        // A different applicant (not the owner, not HRB) may not read the conversation.
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.GetMessagesAsync("b1", BewerbungMessageAudience.Bewerber, Applicant("u2")));
    }

    // ---------- PostInternalAsync ----------

    [Fact]
    public async Task PostInternalAsync_Hrb_CreatesInternMessage_AndReports()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, reported) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.SaveChanges();
        }

        var msg = await svc.PostInternalAsync("b1", "  interne Notiz  ", Hrb("hrb", "Falcon"));

        Assert.Equal("interne Notiz", msg.Text);
        Assert.Equal(BewerbungMessageAudience.Intern, msg.Audience);
        Assert.Equal("Falcon", msg.AuthorName);

        using var check = ctx.NewContext();
        var stored = Assert.Single(check.BewerbungMessages.Where(m => m.BewerbungId == "b1").ToList());
        Assert.Equal(BewerbungMessageAudience.Intern, stored.Audience);
        Assert.Equal(new[] { "b1" }, reported);
    }

    [Fact]
    public async Task PostInternalAsync_EmptyText_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PostInternalAsync("b1", "   ", Hrb()));
    }

    [Fact]
    public async Task PostInternalAsync_NonHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.PostInternalAsync("b1", "text", Junior("me")));
    }

    // ---------- editing a message ----------

    /// <summary>One line of each kind; CreatedById mirrors what the audit interceptor would stamp.</summary>
    private static async Task SeedThreadAsync(SqliteTestContext ctx, BewerbungStatus status = BewerbungStatus.Eingereicht, string applicant = "u1")
    {
        BewerbungMessage Line(string id, BewerbungMessageAudience audience, string by, bool fromApplicant = false, bool automatic = false)
        {
            var line = Msg("b1", audience, audience == BewerbungMessageAudience.Bewerber ? "<p>Erste Fassung</p>" : "Erste Fassung", T0, fromApplicant);
            (line.Id, line.CreatedById, line.IsAutomatic) = (id, by, automatic);
            return line;
        }

        await using var db = ctx.NewContext();
        db.Bewerbungen.Add(Bew("b1", applicant, status: status));
        db.BewerbungMessages.AddRange(
            Line("notiz", BewerbungMessageAudience.Intern, "hrb"),
            Line("spur", BewerbungMessageAudience.Intern, "hrb", automatic: true),
            Line("brief", BewerbungMessageAudience.Bewerber, "hrb"),
            Line("antwort", BewerbungMessageAudience.Bewerber, applicant, fromApplicant: true));
        await db.SaveChangesAsync();
    }

    [Theory]
    [InlineData("notiz", "Zweite Fassung", "Erste Fassung")]
    [InlineData("brief", "<p>Zweite Fassung</p>", "<p>Erste Fassung</p>")]
    public async Task The_office_changes_its_own_line_and_the_wording_before_is_kept(string id, string text, string before)
    {
        using var ctx = new SqliteTestContext();
        await SeedThreadAsync(ctx);
        var (svc, _, _, notifications, _, reported) = Build(ctx);

        await svc.EditMessageAsync(id, $"  {text}  ", Hrb());

        var wordings = await svc.GetMessageVersionsAsync(id, Hrb("other"));
        Assert.Equal([text, before], wordings.Select(w => w.Text).ToArray());
        Assert.All(wordings, w => Assert.Equal(id == "brief", w.IsHtml));
        Assert.Equal(T0, wordings[1].WrittenAt);
        Assert.Equal(["b1"], reported);
        await notifications.DidNotReceiveWithAnyArgs().NotifyAsync(default!, default, default!, default, default);
        await notifications.DidNotReceiveWithAnyArgs().NotifyMentionedAsync(default, default!, default, default!, default!, default!, default, default);
    }

    [Fact]
    public async Task Saving_the_same_words_keeps_nothing_and_says_nothing()
    {
        using var ctx = new SqliteTestContext();
        await SeedThreadAsync(ctx);
        var (svc, _, _, _, _, reported) = Build(ctx);

        await svc.EditMessageAsync("brief", "<p>Erste Fassung</p>", Hrb());
        await svc.EditAsApplicantAsync("antwort", "<p>Erste Fassung</p>", Applicant());

        Assert.Empty(reported);
        await using var db = ctx.NewContext();
        Assert.False(await db.MessageVersions.AnyAsync());
        Assert.All(await db.BewerbungMessages.ToListAsync(), m => Assert.Null(m.ModifiedAt));
    }

    [Theory]
    [InlineData("notiz")]
    [InlineData("brief")]
    [InlineData("antwort")]
    public async Task Nobody_restates_a_foreign_line_of_an_application(string id)
    {
        using var ctx = new SqliteTestContext();
        await SeedThreadAsync(ctx);
        var svc = Build(ctx).Svc;

        foreach (var actor in new[] { Hrb("other"), Leader(), Junior(), OnlyReader("hrb"), Partner() })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.EditMessageAsync(id, "<p>Anders</p>", actor));
        }
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.EditAsApplicantAsync(id, "<p>Anders</p>", Applicant("u2")));
        await using var db = ctx.NewContext();
        Assert.False(await db.MessageVersions.AnyAsync());
    }

    [Theory]
    [InlineData("notiz")]
    [InlineData("brief")]
    public async Task An_applicant_changes_no_line_of_the_office(string id)
    {
        using var ctx = new SqliteTestContext();
        await SeedThreadAsync(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Build(ctx).Svc.EditAsApplicantAsync(id, "<p>Anders</p>", Applicant()));
    }

    [Fact]
    public async Task A_line_the_system_wrote_stays_as_it_is()
    {
        using var ctx = new SqliteTestContext();
        await SeedThreadAsync(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Build(ctx).Svc.EditMessageAsync("spur", "Anders", Hrb()));
    }

    [Fact]
    public async Task The_applicant_reads_the_own_earlier_words_but_only_learns_that_the_office_corrected_itself()
    {
        using var ctx = new SqliteTestContext();
        await SeedThreadAsync(ctx);
        var svc = Build(ctx).Svc;
        await svc.EditMessageAsync("notiz", "Zweite Fassung", Hrb());
        await svc.EditMessageAsync("brief", "<p>Zweite Fassung</p>", Hrb());
        await svc.EditAsApplicantAsync("antwort", "<p>Zweite Fassung<script>x()</script></p>", Applicant());

        Assert.Equal(["<p>Zweite Fassung</p>", "<p>Erste Fassung</p>"], (await svc.GetMessageVersionsAsync("antwort", Applicant())).Select(w => w.Text).ToArray());
        Assert.Equal(2, (await svc.GetMessageVersionsAsync("antwort", Hrb())).Count);
        foreach (var id in new[] { "notiz", "brief" })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GetMessageVersionsAsync(id, Applicant()));
        }
        // mark only
        Assert.All(await svc.GetMessagesAsync("b1", BewerbungMessageAudience.Bewerber, Applicant()), m => Assert.NotNull(m.ModifiedAt));
        foreach (var stranger in new[] { Applicant("u2"), Junior(), Partner(), OnlyReader() })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GetMessageVersionsAsync("antwort", stranger));
        }
    }

    /// <summary>Staff who apply are applicants here, whatever their rights.</summary>
    [Fact]
    public async Task Whoever_applies_from_within_never_reads_what_the_office_corrected()
    {
        using var ctx = new SqliteTestContext();
        await SeedThreadAsync(ctx, applicant: "insider");
        var svc = Build(ctx).Svc;
        await svc.EditMessageAsync("brief", "<p>Zweite Fassung</p>", Hrb());
        await svc.EditMessageAsync("notiz", "Zweite Fassung", Hrb());

        foreach (var id in new[] { "brief", "notiz" })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GetMessageVersionsAsync(id, Hrb("insider")));
        }
        await svc.EditAsApplicantAsync("antwort", "<p>Zweite Fassung</p>", Hrb("insider"));
        Assert.Equal(2, (await svc.GetMessageVersionsAsync("antwort", Hrb("insider"))).Count);
    }

    /// <summary>Writing stays possible after the decision, and so does correcting.</summary>
    [Fact]
    public async Task A_decided_application_still_takes_a_correction_like_a_message()
    {
        using var ctx = new SqliteTestContext();
        await SeedThreadAsync(ctx, BewerbungStatus.Abgelehnt);
        var svc = Build(ctx).Svc;

        await svc.PostAsApplicantAsync("b1", "<p>Schade.</p>", Applicant());
        await svc.EditAsApplicantAsync("antwort", "<p>Zweite Fassung</p>", Applicant());

        Assert.Equal(2, (await svc.GetMessageVersionsAsync("antwort", Applicant())).Count);
    }

    /// <summary>Through barrier and audit, as in production.</summary>
    [Fact]
    public async Task A_partner_who_applies_corrects_the_own_line_and_the_protocol_keeps_no_wording()
    {
        using var ctx = new SqliteTestContext();
        await SeedThreadAsync(ctx, applicant: "partner-1");
        var options = AuditChain.Options(ctx, new AuditChain.FixedUser(new NOOSE_Website.Infrastructure.CurrentUser.CurrentUserInfo("partner-1", "Ward", false, true, false)));
        var svc = Build(ctx, new TestDbContextFactory(options)).Svc;

        await svc.EditAsApplicantAsync("antwort", "<p>Zweite Fassung</p>", Partner());

        await using var db = ctx.NewContext();
        Assert.Equal("antwort", (await db.MessageVersions.SingleAsync()).ApplicationMessageId);
        var row = await db.AuditLogs.SingleAsync(a => a.EntityType == nameof(BewerbungMessage));
        Assert.DoesNotContain("Fassung", row.ChangesJson ?? string.Empty);
        Assert.False(await db.AuditLogs.AnyAsync(a => a.EntityType == nameof(NOOSE_Website.Data.Entities.Common.MessageVersion)));
    }

    [Fact]
    public async Task A_letter_is_cleaned_and_redacted_again_when_it_is_corrected()
    {
        using var ctx = new SqliteTestContext();
        await SeedThreadAsync(ctx);
        var svc = Build(ctx).Svc;
        await svc.PostToApplicantAsync("b1", "<p>Mit freundlichen Grüßen NAME</p><script>x()</script>", Hrb());
        string sent;
        await using (var db = ctx.NewContext())
        {
            sent = await db.BewerbungMessages.Where(m => m.Text.Contains("Grüßen")).Select(m => m.Text).SingleAsync();
        }

        var edited = await svc.EditMessageAsync("brief", "<p>Mit freundlichen Grüßen NAME</p><script>x()</script>", Hrb());

        Assert.Equal(sent, edited.Text);
    }

    [Fact]
    public async Task EditMessageAsync_OwnMessage_Updates_AndReports()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, reported) = Build(ctx);

        // CreatedById mirrors what the (absent) audit interceptor would stamp.
        var msg = Msg("b1", BewerbungMessageAudience.Intern, "alter Text", T0);
        msg.Id = "m1";
        msg.CreatedById = "hrb";
        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew());
            db.BewerbungMessages.Add(msg);
            db.SaveChanges();
        }

        var edited = await svc.EditMessageAsync("m1", "  neuer Text  ", Hrb("hrb"));

        Assert.Equal("neuer Text", edited.Text);
        using var check = ctx.NewContext();
        Assert.Equal("neuer Text", check.BewerbungMessages.Single(m => m.Id == "m1").Text);
        Assert.Equal(new[] { "b1" }, reported);
    }

    [Fact]
    public async Task EditMessageAsync_NonHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.EditMessageAsync("m1", "text", Junior("me")));
    }

    [Fact]
    public async Task EditMessageAsync_Empty_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.EditMessageAsync("m1", "   ", Hrb()));
    }

    // ---------- PostToApplicantAsync ----------

    [Fact]
    public async Task PostToApplicantAsync_Hrb_CreatesBewerberMessage()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, reported) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", name: "Max Mustermann"));
            db.SaveChanges();
        }

        var msg = await svc.PostToApplicantAsync("b1", "<p>Willkommen beim FIB</p>", Hrb("hrb", "Falcon"));

        Assert.Equal(BewerbungMessageAudience.Bewerber, msg.Audience);
        Assert.False(msg.AuthorIsApplicant);
        Assert.Equal("Falcon", msg.AuthorName);
        Assert.Contains("Willkommen", msg.Text);

        using var check = ctx.NewContext();
        var stored = Assert.Single(check.BewerbungMessages.Where(m => m.BewerbungId == "b1").ToList());
        Assert.Equal(BewerbungMessageAudience.Bewerber, stored.Audience);
        Assert.False(stored.AuthorIsApplicant);
        Assert.Equal(new[] { "b1" }, reported);
    }

    [Fact]
    public async Task PostToApplicantAsync_EmptyText_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PostToApplicantAsync("b1", "  ", Hrb()));
    }

    [Fact]
    public async Task PostToApplicantAsync_NonHrb_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.PostToApplicantAsync("b1", "text", Junior("me")));
    }

    // ---------- PostAsApplicantAsync ----------

    [Fact]
    public async Task PostAsApplicantAsync_Owner_CreatesMessage()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, reported) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1", configure: b => b.AssignedAgentId = "hrb"));
            db.SaveChanges();
        }

        var msg = await svc.PostAsApplicantAsync("b1", "<p>Danke für die Rückmeldung</p>", Applicant("u1"));

        Assert.Equal(BewerbungMessageAudience.Bewerber, msg.Audience);
        Assert.True(msg.AuthorIsApplicant);
        Assert.Contains("Danke", msg.Text);

        using var check = ctx.NewContext();
        var stored = Assert.Single(check.BewerbungMessages.Where(m => m.BewerbungId == "b1").ToList());
        Assert.True(stored.AuthorIsApplicant);
        Assert.Equal(new[] { "b1" }, reported);
    }

    [Fact]
    public async Task PostAsApplicantAsync_NotOwner_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew("b1", "u1"));
            db.SaveChanges();
        }

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.PostAsApplicantAsync("b1", "hallo", Applicant("u2")));
    }

    [Fact]
    public async Task PostAsApplicantAsync_EmptyText_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PostAsApplicantAsync("b1", "   ", Applicant("u1")));
    }

    [Fact]
    public async Task PostAsApplicantAsync_NonApplicant_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _, _, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.PostAsApplicantAsync("b1", "hallo", ClaimsPrincipalBuilder.Agent("me").WithStatus(AgentStatus.Civilian).Build()));
    }

    [Fact]
    public async Task The_look_never_reaches_the_applicant()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(Bew());
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx).Svc;

        await svc.SetLookAsync("b1", new PersonLook { Hair = HairStyle.Short }, Hrb());

        Assert.NotNull((await svc.GetForHrbAsync("b1", Hrb()))!.Look);
        Assert.Null((await svc.GetOwnAsync(Applicant()))!.Look);
        Assert.Null((await svc.GetForFileAccessAsync("b1", Applicant()))!.Look);
    }

    [Theory]
    [InlineData("applicant")]
    [InlineData("junior")]
    [InlineData("reader")]
    [InlineData("partner")]
    public async Task Only_staffing_writers_set_the_look(string who)
    {
        using var ctx = new SqliteTestContext();
        var actor = who switch
        {
            "applicant" => Applicant(),
            "junior" => Junior(),
            "reader" => OnlyReader(),
            _ => Partner(),
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => Build(ctx).Svc.SetLookAsync("b1", new PersonLook { Hair = HairStyle.Short }, actor));
    }
}

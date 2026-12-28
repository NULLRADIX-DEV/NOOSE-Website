using System.Security.Claims;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>A decision closes the case of the application, taking it back opens it again, a hand in between wins.</summary>
public sealed class ApplicationCaseClosingTests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static BewerbungService Build(SqliteTestContext ctx, INotificationService? notifications = null)
        => new(
            ctx.Factory,
            Substitute.For<ICaseNumberService>(),
            Substitute.For<ISourcesStorageService>(),
            new BewerbungBroadcaster(),
            new BewerbungssperreService(ctx.Factory),
            notifications ?? Substitute.For<INotificationService>(),
            Substitute.For<IApplicantDmNotifier>(),
            FakeDiscordMembership.Always(DiscordMembership.Unknown),
            Substitute.For<IDiscordDmService>(),
            Substitute.For<IApplicationCaseService>(),
            FakeRecruitingAutomation.With(), Substitute.For<ILogger<BewerbungService>>());

    private static ClaimsPrincipal Hrb()
        => ClaimsPrincipalBuilder.Agent("hrb").AsHrb().WithRank(Rank.Trainee).WithCodename("Falcon").Build();

    private static ClaimsPrincipal Reader(string who) => who switch
    {
        "agent" => ClaimsPrincipalBuilder.Agent(who).WithRank(Rank.SpecialAgent).Build(),
        "supervision" => ClaimsPrincipalBuilder.Agent(who).WithRank(Rank.Director).AsTeamLead().Build(),
        "demo" => ClaimsPrincipalBuilder.Agent(who).AsDemo().AsHrb().WithRank(Rank.Director).Build(),
        _ => ClaimsPrincipalBuilder.Agent(who).WithRank(Rank.Trainee).AsPartner(PartnerAgency.DoJ, PartnerRank.Member).Build(),
    };

    private static void SeedPair(SqliteTestContext ctx, BewerbungStatus status, CaseStatus caseStatus = CaseStatus.InProcessing,
        string id = "b1", string caseId = "c1", bool archived = false, bool linked = true)
    {
        using var db = ctx.NewContext();
        db.Users.Add(Seed.Agent($"u-{id}", status: AgentStatus.Applicant));
        if (db.Cases.All(c => c.Id != caseId))
        {
            db.Cases.Add(Seed.Case(caseId, "Bewerbungsverfahren", c =>
            {
                c.Status = caseStatus;
                c.IsArchived = archived;
                c.CompletedAt = CaseStatusDisplay.IsCompleted(caseStatus) ? T0 : null;
            }));
        }
        db.Bewerbungen.Add(new Bewerbung
        {
            Id = id,
            CaseNumber = $"FIB-B-2026-{id}",
            ApplicantUserId = $"u-{id}",
            Name = "Max Mustermann",
            Status = status,
            SecurityCheckPassed = status >= BewerbungStatus.ImTest ? true : null,
            LinkedCaseId = linked ? caseId : null,
            SubmittedAt = T0,
            CreatedAt = T0,
        });
        db.SaveChanges();
    }

    private static Case Stored(SqliteTestContext ctx, string id = "c1")
    {
        using var db = ctx.NewContext();
        return db.Cases.AsNoTracking().Single(c => c.Id == id);
    }

    private static List<AuditLog> Reasons(SqliteTestContext ctx, string id = "c1")
    {
        using var db = ctx.NewContext();
        return db.AuditLogs.AsNoTracking().Where(a => a.EntityType == nameof(Case) && a.EntityId == id && a.Action == AuditAction.Justified)
            .OrderBy(a => a.Id).ToList();
    }

    private static string Told(AuditLog row)
        => Assert.Single(AuditDisplay.Parse(row.ChangesJson, entityType: row.EntityType)).New;

    private static void ByHand(SqliteTestContext ctx, CaseStatus status, DateTime? completed)
    {
        using var db = ctx.NewContext();
        var @case = db.Cases.Single(c => c.Id == "c1");
        @case.Status = status;
        @case.CompletedAt = completed;
        db.SaveChanges();
    }

    [Theory]
    [InlineData(BewerbungStatus.Angenommen)]
    [InlineData(BewerbungStatus.Abgelehnt)]
    [InlineData(BewerbungStatus.Geschlossen)]
    public async Task A_decision_closes_the_case_and_says_why(BewerbungStatus decision)
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.ImVorstellungsgespraech);

        await Build(ctx).SetStatusAsync("b1", decision, "intern", Hrb());

        var closed = Stored(ctx);
        Assert.Equal(CaseStatus.Completed, closed.Status);
        Assert.NotNull(closed.CompletedAt);
        var row = Assert.Single(Reasons(ctx));
        Assert.Equal(ApplicationCaseClosing.Closed, Told(row));
        Assert.Equal("Falcon", row.AgentName);
    }

    [Fact]
    public async Task The_reason_never_tells_the_outcome()
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.ImVorstellungsgespraech);

        await Build(ctx).SetStatusAsync("b1", BewerbungStatus.Abgelehnt, "wegen der Referenzen", Hrb());

        var told = Told(Assert.Single(Reasons(ctx)));
        Assert.DoesNotContain("abgelehnt", told, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Referenzen", told, StringComparison.Ordinal);
        Assert.DoesNotContain("Mustermann", told, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_failed_check_rejects_and_closes()
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.InSicherheitspruefung);

        await Build(ctx).SetSecurityResultAsync("b1", false, Hrb());

        Assert.Equal(CaseStatus.Completed, Stored(ctx).Status);
    }

    [Fact]
    public async Task A_step_that_decides_nothing_leaves_the_case()
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.InSicherheitspruefung);
        var svc = Build(ctx);

        await svc.SetSecurityResultAsync("b1", true, Hrb());
        await svc.SetStatusAsync("b1", BewerbungStatus.ImVorstellungsgespraech, null, Hrb());

        Assert.Equal(CaseStatus.InProcessing, Stored(ctx).Status);
        Assert.Empty(Reasons(ctx));
    }

    [Theory]
    [InlineData(CaseStatus.Open)]
    [InlineData(CaseStatus.InProcessing)]
    [InlineData(CaseStatus.Dormant)]
    public async Task Taking_the_decision_back_opens_the_case_as_it_was(CaseStatus before)
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.ImVorstellungsgespraech, before);
        var svc = Build(ctx);
        await svc.SetStatusAsync("b1", BewerbungStatus.Abgelehnt, null, Hrb());

        await svc.ReopenAsync("b1", BewerbungStatus.ImVorstellungsgespraech, null, Hrb());

        var open = Stored(ctx);
        Assert.Equal(before, open.Status);
        Assert.Null(open.CompletedAt);
        Assert.Equal(new[] { ApplicationCaseClosing.Closed, ApplicationCaseClosing.Reopened }, Reasons(ctx).Select(Told));
        using var db = ctx.NewContext();
        Assert.Null(db.Bewerbungen.Single().CaseClosedAt);
    }

    [Fact]
    public async Task A_case_closed_by_hand_before_stays_closed()
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.ImVorstellungsgespraech, CaseStatus.Completed);
        var svc = Build(ctx);

        await svc.SetStatusAsync("b1", BewerbungStatus.Angenommen, null, Hrb());
        await svc.ReopenAsync("b1", BewerbungStatus.ImTest, null, Hrb());

        var kept = Stored(ctx);
        Assert.Equal(CaseStatus.Completed, kept.Status);
        Assert.Equal(T0, kept.CompletedAt);
        Assert.Empty(Reasons(ctx));
    }

    [Fact]
    public async Task A_case_closed_again_by_hand_stays_closed()
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.ImVorstellungsgespraech);
        var svc = Build(ctx);
        await svc.SetStatusAsync("b1", BewerbungStatus.Abgelehnt, null, Hrb());
        ByHand(ctx, CaseStatus.Open, null);
        ByHand(ctx, CaseStatus.Completed, T0.AddDays(3));

        await svc.ReopenAsync("b1", BewerbungStatus.ImTest, null, Hrb());

        Assert.Equal(CaseStatus.Completed, Stored(ctx).Status);
        Assert.Single(Reasons(ctx));
    }

    [Fact]
    public async Task A_case_filed_away_by_hand_stays_there()
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.ImVorstellungsgespraech);
        var svc = Build(ctx);
        await svc.SetStatusAsync("b1", BewerbungStatus.Abgelehnt, null, Hrb());
        ByHand(ctx, CaseStatus.Archived, Stored(ctx).CompletedAt);

        await svc.ReopenAsync("b1", BewerbungStatus.ImTest, null, Hrb());

        Assert.Equal(CaseStatus.Archived, Stored(ctx).Status);
    }

    [Fact]
    public async Task A_case_reopened_by_hand_survives_a_changed_decision_and_taking_it_back()
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.ImVorstellungsgespraech);
        var svc = Build(ctx);
        await svc.SetStatusAsync("b1", BewerbungStatus.Angenommen, null, Hrb());
        ByHand(ctx, CaseStatus.Dormant, null);

        await svc.SetStatusAsync("b1", BewerbungStatus.Abgelehnt, null, Hrb());
        Assert.Equal(CaseStatus.Dormant, Stored(ctx).Status);

        await svc.ReopenAsync("b1", BewerbungStatus.ImTest, null, Hrb());
        Assert.Equal(CaseStatus.Dormant, Stored(ctx).Status);
    }

    [Fact]
    public async Task A_changed_decision_keeps_the_case_closed_and_still_opens_it_when_taken_back()
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.ImVorstellungsgespraech);
        var svc = Build(ctx);
        await svc.SetStatusAsync("b1", BewerbungStatus.Angenommen, null, Hrb());
        await svc.SetStatusAsync("b1", BewerbungStatus.Abgelehnt, null, Hrb());
        Assert.Equal(CaseStatus.Completed, Stored(ctx).Status);

        await svc.ReopenAsync("b1", BewerbungStatus.ImTest, null, Hrb());

        Assert.Equal(CaseStatus.InProcessing, Stored(ctx).Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_archived_or_missing_case_does_not_stop_the_decision(bool archived)
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.ImVorstellungsgespraech, archived: archived, linked: archived);

        await Build(ctx).SetStatusAsync("b1", BewerbungStatus.Angenommen, null, Hrb());

        Assert.Equal(CaseStatus.InProcessing, Stored(ctx).Status);
        using var db = ctx.NewContext();
        Assert.Equal(BewerbungStatus.Angenommen, db.Bewerbungen.Single().Status);
    }

    [Theory]
    [InlineData("agent")]
    [InlineData("supervision")]
    [InlineData("demo")]
    [InlineData("partner")]
    public async Task Who_may_not_decide_closes_nothing(string who)
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.ImVorstellungsgespraech);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => Build(ctx).SetStatusAsync("b1", BewerbungStatus.Abgelehnt, null, Reader(who)));

        Assert.Equal(CaseStatus.InProcessing, Stored(ctx).Status);
    }

    // ---- once at the start ----

    private static async Task<int> StartAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        return await ApplicationCaseClosing.CloseDecidedOnceAsync(db);
    }

    [Fact]
    public async Task The_start_closes_open_cases_of_decided_applications_once()
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.Abgelehnt, CaseStatus.Dormant, "b1", "c1");
        SeedPair(ctx, BewerbungStatus.ImTest, CaseStatus.Open, "b2", "c2");
        SeedPair(ctx, BewerbungStatus.Angenommen, CaseStatus.Archived, "b3", "c3");
        SeedPair(ctx, BewerbungStatus.Angenommen, CaseStatus.Open, "b4", "c4", archived: true);

        Assert.Equal(1, await StartAsync(ctx));

        var closed = Stored(ctx);
        Assert.Equal(CaseStatus.Completed, closed.Status);
        // no change stamp: nobody worked on it
        Assert.Null(closed.ModifiedAt);
        var row = Assert.Single(Reasons(ctx));
        Assert.Equal(ApplicationCaseClosing.Closed, Told(row));
        Assert.Equal("System", row.AgentName);
        Assert.Equal(CaseStatus.Open, Stored(ctx, "c2").Status);
        Assert.Equal(CaseStatus.Archived, Stored(ctx, "c3").Status);
        Assert.Equal(CaseStatus.Open, Stored(ctx, "c4").Status);

        // reopened by hand, then the next start
        ByHand(ctx, CaseStatus.Open, null);
        Assert.Equal(0, await StartAsync(ctx));

        Assert.Equal(CaseStatus.Open, Stored(ctx).Status);
        Assert.Single(Reasons(ctx));
    }

    [Fact]
    public async Task The_start_marks_itself_even_without_anything_to_close()
    {
        using var ctx = new SqliteTestContext();
        Assert.Equal(0, await StartAsync(ctx));
        SeedPair(ctx, BewerbungStatus.Abgelehnt);

        Assert.Equal(0, await StartAsync(ctx));

        Assert.Equal(CaseStatus.InProcessing, Stored(ctx).Status);
        using var db = ctx.NewContext();
        Assert.Single(db.SystemSettings.Where(s => s.Key == SystemSettingKeys.DecidedApplicationCasesClosed));
    }

    [Fact]
    public async Task A_case_shared_with_a_running_application_stays_open_at_the_start()
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.Abgelehnt, id: "b1");
        SeedPair(ctx, BewerbungStatus.ImTest, id: "b2");

        Assert.Equal(0, await StartAsync(ctx));

        Assert.Equal(CaseStatus.InProcessing, Stored(ctx).Status);
    }

    [Fact]
    public async Task What_the_start_closed_opens_when_the_decision_is_taken_back()
    {
        using var ctx = new SqliteTestContext();
        SeedPair(ctx, BewerbungStatus.Abgelehnt, CaseStatus.Dormant);
        await StartAsync(ctx);

        await Build(ctx).ReopenAsync("b1", BewerbungStatus.ImTest, null, Hrb());

        Assert.Equal(CaseStatus.Dormant, Stored(ctx).Status);
    }
}

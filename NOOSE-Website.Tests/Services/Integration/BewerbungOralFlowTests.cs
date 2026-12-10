using System.Security.Claims;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>The oral application flow through the service: assign, check first, interview, accept and reopen.</summary>
public sealed class BewerbungOralFlowTests
{
    private static (BewerbungService Svc, IApplicationCaseService Cases) Build(SqliteTestContext ctx)
    {
        var cases = Substitute.For<IApplicationCaseService>();
        var svc = new BewerbungService(ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<ISourcesStorageService>(),
            new BewerbungBroadcaster(), new BewerbungssperreService(ctx.Factory), Substitute.For<INotificationService>(),
            Substitute.For<IApplicantDmNotifier>(), FakeDiscordMembership.Always(DiscordMembership.Unknown),
            Substitute.For<IDiscordDmService>(), cases, FakeRecruitingAutomation.With(), Substitute.For<ILogger<BewerbungService>>());
        return (svc, cases);
    }

    private static ClaimsPrincipal Hrb()
        => ClaimsPrincipalBuilder.Agent("hrb").AsHrb().WithRank(Rank.Trainee).WithCodename("Falcon").Build();

    private static void SeedApplication(SqliteTestContext ctx, BewerbungKind kind, BewerbungStatus status, bool? passed = null)
    {
        using var db = ctx.NewContext();
        db.Users.Add(Seed.Agent("u1", status: AgentStatus.Applicant));
        db.Bewerbungen.Add(new Bewerbung
        {
            Id = "b1",
            CaseNumber = "FIB-B-2026-0001",
            ApplicantUserId = "u1",
            Name = "Max Mustermann",
            Kind = kind,
            Status = status,
            SecurityCheckPassed = passed,
            SubmittedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        });
        db.SaveChanges();
    }

    private static Bewerbung Stored(SqliteTestContext ctx) => ctx.NewContext().Bewerbungen.Single();

    [Fact]
    public async Task Oral_assign_creates_the_security_document()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Muendlich, BewerbungStatus.Eingereicht);
        var (svc, cases) = Build(ctx);

        await svc.AssignSelfAsync("b1", Hrb());

        await cases.Received(1).EnsureSecurityCheckCaseAsync("b1", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Written_assign_still_creates_it()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Schriftlich, BewerbungStatus.Eingereicht);
        var (svc, cases) = Build(ctx);

        await svc.AssignSelfAsync("b1", Hrb());

        await cases.Received(1).EnsureSecurityCheckCaseAsync("b1", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Oral_goes_security_then_interview_and_creates_the_document_on_entering_the_check()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Muendlich, BewerbungStatus.Eingereicht);
        var (svc, cases) = Build(ctx);

        await svc.SetStatusAsync("b1", BewerbungStatus.InSicherheitspruefung, null, Hrb());
        await cases.Received(1).EnsureSecurityCheckCaseAsync("b1", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
        await svc.SetSecurityResultAsync("b1", true, Hrb());

        Assert.Equal(BewerbungStatus.ImVorstellungsgespraech, Stored(ctx).Status);
    }

    [Fact]
    public async Task Oral_cannot_skip_the_check_into_the_interview()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Muendlich, BewerbungStatus.Eingereicht);
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SetStatusAsync("b1", BewerbungStatus.ImVorstellungsgespraech, null, Hrb()));
    }

    [Fact]
    public async Task Oral_security_passed_moves_to_the_interview_and_sets_flag()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Muendlich, BewerbungStatus.InSicherheitspruefung);
        var (svc, _) = Build(ctx);

        await svc.SetSecurityResultAsync("b1", true, Hrb());

        var stored = Stored(ctx);
        Assert.Equal(BewerbungStatus.ImVorstellungsgespraech, stored.Status);
        Assert.True(stored.SecurityCheckPassed);
    }

    [Fact]
    public async Task Written_security_passed_still_moves_to_test()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Schriftlich, BewerbungStatus.InSicherheitspruefung);
        var (svc, _) = Build(ctx);

        await svc.SetSecurityResultAsync("b1", true, Hrb());

        Assert.Equal(BewerbungStatus.ImTest, Stored(ctx).Status);
    }

    [Fact]
    public async Task Oral_accept_refused_until_security_passed()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Muendlich, BewerbungStatus.ImVorstellungsgespraech);
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SetStatusAsync("b1", BewerbungStatus.Angenommen, null, Hrb()));
        await svc.SetStatusAsync("b1", BewerbungStatus.InSicherheitspruefung, null, Hrb());
        await svc.SetSecurityResultAsync("b1", true, Hrb());
        await svc.SetStatusAsync("b1", BewerbungStatus.Angenommen, null, Hrb());

        Assert.Equal(BewerbungStatus.Angenommen, Stored(ctx).Status);
    }

    [Theory]
    [InlineData(BewerbungStatus.Eingereicht)]
    [InlineData(BewerbungStatus.ImVorstellungsgespraech)]
    public async Task Oral_security_verdict_only_in_the_check(BewerbungStatus status)
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Muendlich, status);
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SetSecurityResultAsync("b1", true, Hrb()));
        Assert.Null(Stored(ctx).SecurityCheckPassed);
    }

    [Fact]
    public async Task Oral_interview_after_a_passed_check_does_not_go_back()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Muendlich, BewerbungStatus.ImVorstellungsgespraech, passed: true);
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SetStatusAsync("b1", BewerbungStatus.InSicherheitspruefung, null, Hrb()));
        Assert.True(Stored(ctx).SecurityCheckPassed);
    }

    [Fact]
    public async Task Oral_reconsidering_a_rejection_refused_without_passed_security()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Muendlich, BewerbungStatus.Abgelehnt);
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SetStatusAsync("b1", BewerbungStatus.Angenommen, null, Hrb()));
    }

    [Fact]
    public async Task Oral_reopen_into_the_check_creates_the_document()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Muendlich, BewerbungStatus.Abgelehnt);
        var (svc, cases) = Build(ctx);

        await svc.ReopenAsync("b1", BewerbungStatus.InSicherheitspruefung, null, Hrb());

        await cases.Received(1).EnsureSecurityCheckCaseAsync("b1", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Oral_reopen_refuses_test_stage_and_keeps_a_passed_check_for_the_interview()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, BewerbungKind.Muendlich, BewerbungStatus.Angenommen, passed: true);
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.ReopenAsync("b1", BewerbungStatus.ImTest, null, Hrb()));
        await svc.ReopenAsync("b1", BewerbungStatus.ImVorstellungsgespraech, null, Hrb());

        var stored = Stored(ctx);
        Assert.Equal(BewerbungStatus.ImVorstellungsgespraech, stored.Status);
        Assert.True(stored.SecurityCheckPassed);
    }
}

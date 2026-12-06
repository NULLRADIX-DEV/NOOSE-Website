using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Data;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Submitting an oral application: kind, the on/off switch and what the form leaves out.</summary>
public sealed class BewerbungOralSubmitTests
{
    private static (BewerbungService Svc, ISourcesStorageService Storage) Build(SqliteTestContext ctx, bool oralEnabled)
    {
        var caseNo = Substitute.For<ICaseNumberService>();
        caseNo.NextAsync(Arg.Any<AppDbContext>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("FIB-B-2026-0001");
        var storage = Substitute.For<ISourcesStorageService>();
        storage.IsAllowedType(Arg.Any<string>()).Returns(true);
        storage.SaveAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("saved.pdf");
        var svc = new BewerbungService(ctx.Factory, caseNo, storage, new BewerbungBroadcaster(),
            Substitute.For<IBewerbungssperreService>(), Substitute.For<INotificationService>(),
            Substitute.For<IApplicantDmNotifier>(), FakeDiscordMembership.Always(DiscordMembership.Unknown),
            Substitute.For<IDiscordDmService>(), Substitute.For<IApplicationCaseService>(),
            FakeRecruitingAutomation.With(oralEnabled), Substitute.For<ILogger<BewerbungService>>());
        return (svc, storage);
    }

    private static ClaimsPrincipal Applicant() => ClaimsPrincipalBuilder.Agent("u1").WithStatus(AgentStatus.Applicant).Build();

    private static BewerbungSubmitModel Model(BewerbungKind kind) => new()
    {
        Kind = kind,
        Name = "Max Mustermann",
        StreamConsent = false,
        CoverLetter = "Mein Anschreiben",
        References = TestReferences.One(),
        Reliability = ReliabilityAnswers.AllNo(),
    };

    [Fact]
    public async Task Submit_oral_stores_kind_and_drops_cover_letter_and_attachment()
    {
        using var ctx = new SqliteTestContext();
        var (svc, storage) = Build(ctx, oralEnabled: true);

        await svc.SubmitAsync(Model(BewerbungKind.Muendlich), new MemoryStream([1, 2, 3]), "cv.pdf", "application/pdf",
            Applicant(), 3);

        using var db = ctx.NewContext();
        var stored = Assert.Single(db.Bewerbungen.ToList());
        Assert.Equal(BewerbungKind.Muendlich, stored.Kind);
        Assert.Null(stored.CoverLetter);
        Assert.Null(stored.AttachmentFileNameSaved);
        Assert.Null(stored.AttachmentOriginalName);
        await storage.DidNotReceive().SaveAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_oral_refused_while_switched_off()
    {
        using var ctx = new SqliteTestContext();
        var (svc, storage) = Build(ctx, oralEnabled: false);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SubmitAsync(Model(BewerbungKind.Muendlich), null, null, null, Applicant()));

        Assert.Contains("Mündliche Bewerbungen", ex.Message);
        using var db = ctx.NewContext();
        Assert.Empty(db.Bewerbungen.ToList());
        await storage.DidNotReceive().SaveAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_written_unchanged_when_oral_switched_off()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _) = Build(ctx, oralEnabled: false);

        await svc.SubmitAsync(Model(BewerbungKind.Schriftlich), null, null, null, Applicant());

        using var db = ctx.NewContext();
        var stored = Assert.Single(db.Bewerbungen.ToList());
        Assert.Equal(BewerbungKind.Schriftlich, stored.Kind);
        Assert.Equal("Mein Anschreiben", stored.CoverLetter);
    }

    [Fact]
    public async Task Automation_roundtrips_oral_switch_and_template_and_defaults_off()
    {
        using var ctx = new SqliteTestContext();
        var automation = new RecruitingAutomationService(ctx.Factory, new MemoryCache(new MemoryCacheOptions()));
        var hrb = ClaimsPrincipalBuilder.Agent("hrb").AsHrb().WithRank(Rank.Trainee).Build();

        Assert.False((await automation.GetAsync()).OralEnabled);

        await automation.SaveAsync(new RecruitingAutomationConfig(true, "tpl-a", true, "tpl-oral"), hrb);
        var fresh = await new RecruitingAutomationService(ctx.Factory, new MemoryCache(new MemoryCacheOptions())).GetAsync();

        Assert.True(fresh.OralEnabled);
        Assert.Equal("tpl-oral", fresh.OralTemplateId);
        Assert.Equal("tpl-a", fresh.TemplateId);
    }

    [Fact]
    public async Task Automation_save_is_refused_for_a_section_chief_without_hrb()
    {
        using var ctx = new SqliteTestContext();
        var automation = new RecruitingAutomationService(ctx.Factory, new MemoryCache(new MemoryCacheOptions()));
        var chief = ClaimsPrincipalBuilder.Agent("sc").WithRank(Rank.SectionChief).Build();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => automation.SaveAsync(new RecruitingAutomationConfig(true, "tpl-a", true, "tpl-oral"), chief));

        Assert.False((await automation.GetAsync()).OralEnabled);
    }
}

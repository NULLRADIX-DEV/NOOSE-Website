using System.Security.Claims;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Agents in service who apply: a short form, no ban, and no look at the own application.</summary>
public sealed class InternalApplicationTests
{
    private sealed record Rig(BewerbungService Service, IBewerbungssperreService Bans);

    private static Rig Build(SqliteTestContext ctx)
    {
        var numbers = Substitute.For<ICaseNumberService>();
        numbers.NextAsync(Arg.Any<AppDbContext>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ => $"B-{Guid.NewGuid():N}"[..20]);
        var bans = Substitute.For<IBewerbungssperreService>();
        return new Rig(new BewerbungService(ctx.Factory, numbers, Substitute.For<ISourcesStorageService>(), new BewerbungBroadcaster(), bans,
            Substitute.For<INotificationService>(), Substitute.For<IApplicantDmNotifier>(), FakeDiscordMembership.Always(DiscordMembership.Unknown),
            Substitute.For<IDiscordDmService>(), Substitute.For<IApplicationCaseService>(), FakeRecruitingAutomation.With(),
            Substitute.For<ILogger<BewerbungService>>()), bans);
    }

    // may work on applications and applies too
    private static ClaimsPrincipal Hrb(string id = "hrb") => ClaimsPrincipalBuilder.Agent(id).AsHrb().WithRank(Rank.SpecialAgent).Build();

    private static ClaimsPrincipal Board() => ClaimsPrincipalBuilder.Agent("chef").WithRank(Rank.Director).Build();

    private static ClaimsPrincipal Applicant() => ClaimsPrincipalBuilder.Agent("u1").WithStatus(AgentStatus.Applicant).Build();

    private static async Task<SqliteTestContext> SeededAsync()
    {
        var ctx = new SqliteTestContext();
        await using var db = ctx.NewContext();
        db.Users.AddRange(Seed.Agent("hrb", Rank.SpecialAgent), Seed.Agent("chef", Rank.Director),
            Seed.Agent("u1", status: AgentStatus.Applicant));
        db.JobPostings.AddRange(
            new JobPosting { Id = "innen", Slug = "innen", Title = "Leitung HRT", Status = JobPostingStatus.Published, Audience = JobAudience.Agents },
            new JobPosting { Id = "aussen", Slug = "aussen", Title = "Ausbildung", Status = JobPostingStatus.Published, Audience = JobAudience.External },
            new JobPosting { Id = "zu", Slug = "zu", Title = "Alt", Status = JobPostingStatus.Closed, Audience = JobAudience.Agents });
        await db.SaveChangesAsync();
        return ctx;
    }

    private static BewerbungSubmitModel Short(string? slug) => new() { Name = "Erika Echt", CoverLetter = "Ich kann das.", PostingSlug = slug };

    [Fact]
    public async Task An_agent_applies_without_references_and_the_job_is_kept()
    {
        using var ctx = await SeededAsync();
        var application = await Build(ctx).Service.SubmitAsync(Short("innen"), null, null, null, Hrb());

        Assert.True(application.IsInternal);
        Assert.Equal(("innen", "Leitung HRT"), (application.PostingId, application.PostingTitle));
        Assert.Null(application.ReferencesJson);
        Assert.Null(application.ReliabilityJson);
    }

    [Theory]
    [InlineData(null, "wählen")]
    [InlineData("aussen", "von außen")]
    [InlineData("zu", "nicht mehr")]
    [InlineData("erfunden", "nicht mehr")]
    public async Task An_agent_needs_an_open_job_meant_for_agents(string? slug, string why)
    {
        using var ctx = await SeededAsync();
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => Build(ctx).Service.SubmitAsync(Short(slug), null, null, null, Hrb()));

        Assert.Contains(why, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Somebody_from_outside_still_fills_in_the_whole_form()
    {
        using var ctx = await SeededAsync();
        var service = Build(ctx).Service;

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SubmitAsync(Short("aussen"), null, null, null, Applicant()));
        var whole = Short("innen");
        whole.StreamConsent = true;
        whole.References = TestReferences.One();
        whole.Reliability = ReliabilityAnswers.AllNo();
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SubmitAsync(whole, null, null, null, Applicant()));
        Assert.Contains("Agenten im Dienst", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_accepted_application_that_made_the_agent_is_no_obstacle_but_an_open_one_is()
    {
        using var ctx = await SeededAsync();
        await using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(new Bewerbung { Id = "alt", CaseNumber = "B-alt", ApplicantUserId = "hrb", Name = "Erika", Status = BewerbungStatus.Angenommen });
            await db.SaveChangesAsync();
        }
        var service = Build(ctx).Service;

        await service.SubmitAsync(Short("innen"), null, null, null, Hrb());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SubmitAsync(Short("innen"), null, null, null, Hrb()));
    }

    [Fact]
    public async Task Nobody_works_on_the_own_application()
    {
        using var ctx = await SeededAsync();
        var service = Build(ctx).Service;
        var id = (await service.SubmitAsync(Short("innen"), null, null, null, Hrb())).Id;
        await service.PostInternalAsync(id, "Eher nicht.", Board());
        await service.PostToApplicantAsync(id, "Guten Tag", Board());

        Assert.Empty(await service.ListAsync(Hrb()));
        Assert.Equal(0, await service.GetNewCountAsync(Hrb()));
        Assert.Null(await service.GetForHrbAsync(id, Hrb()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetMessagesAsync(id, BewerbungMessageAudience.Intern, Hrb()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AssignSelfAsync(id, Hrb()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.PostInternalAsync(id, "Doch.", Hrb()));
        Assert.Null(Assert.Single(await service.GetMessagesAsync(id, BewerbungMessageAudience.Bewerber, Hrb())).AuthorName);
        Assert.Empty(await new ApplicationListInsightService(ctx.Factory).GetExtrasAsync([id], ViewerScope.From(Hrb())));

        Assert.Single(await service.ListAsync(Board()));
        Assert.NotNull(await service.GetForHrbAsync(id, Board()));
    }

    [Fact]
    public async Task A_director_cannot_decide_the_own_application()
    {
        using var ctx = await SeededAsync();
        var service = Build(ctx).Service;
        var id = (await service.SubmitAsync(Short("innen"), null, null, null, Board())).Id;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SetStatusAsync(id, BewerbungStatus.Abgelehnt, null, Board()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SetSecurityResultAsync(id, true, Board()));
    }

    [Fact]
    public async Task Rejecting_an_agent_sets_no_ban()
    {
        using var ctx = await SeededAsync();
        var rig = Build(ctx);
        var id = (await rig.Service.SubmitAsync(Short("innen"), null, null, null, Hrb())).Id;

        await rig.Service.SetStatusAsync(id, BewerbungStatus.Abgelehnt, null, Board());

        await rig.Bans.DidNotReceive().BanAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void An_accepted_agent_is_not_offered_a_new_account()
    {
        var step = new ApplicationStep(BewerbungKind.Schriftlich, BewerbungStatus.Angenommen, true, true, true, false, false) { Internal = true };
        var leader = new ApplicationViewer(true, true, true, false);

        Assert.False(ApplicationSteps.Next(step, leader).Offers(ApplicationAction.Promote));
        Assert.Contains("Personalakte", ApplicationSteps.Sentence(step, leader), StringComparison.Ordinal);
    }

    [Fact]
    public void Agents_apply_but_the_supervision_and_the_demo_do_not()
    {
        Assert.True(Hrb().AppliesInternally());
        Assert.False(ClaimsPrincipalBuilder.Agent("r").WithRank(Rank.Director).AsTeamLead().Build().MayApply());
        Assert.False(ClaimsPrincipalBuilder.Agent("d").WithRank(Rank.Director).AsDemo().Build().MayApply());
    }
}

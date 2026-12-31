using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Upkeep of job postings and what of them goes outside.</summary>
public sealed class JobPostingServiceTests
{
    private static JobPostingService Build(SqliteTestContext ctx, bool moduleOn = true)
    {
        var modules = Substitute.For<IPublicModuleService>();
        modules.IsEnabledAsync(PublicModules.Careers, Arg.Any<CancellationToken>()).Returns(moduleOn);
        return new JobPostingService(ctx.Factory, modules, new MemoryCache(new MemoryCacheOptions()));
    }

    private static ClaimsPrincipal Hrb() => ClaimsPrincipalBuilder.Agent("hrb").AsHrb().WithRank(Rank.Trainee).Build();

    private static ClaimsPrincipal Junior() => ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();

    private static ClaimsPrincipal Reader() => ClaimsPrincipalBuilder.Agent("reader").WithRank(Rank.Director).AsTeamLead().Build();

    private static JobPostingInput Input(string title = "Ausbildung zum Special Agent") => new() { Title = title, Requirements = "Visum\noder Ausweis" };

    [Fact]
    public async Task A_new_posting_is_a_draft_until_it_is_published()
    {
        using var ctx = new SqliteTestContext();
        var service = Build(ctx);

        var id = await service.SaveAsync(null, Input(), Hrb());
        Assert.Empty(await service.GetOpenAsync());

        await service.SetStatusAsync(id, JobPostingStatus.Published, Hrb());
        var open = Assert.Single(await service.GetOpenAsync());
        Assert.Equal("ausbildung-zum-special-agent", open.Slug);
        Assert.True(open.IsNew);
        Assert.Equal(["Ausweis"], Assert.Single(open.Requirements).Alternatives);
        Assert.NotNull(await service.GetOpenAsync("ausbildung-zum-special-agent"));

        await service.SetStatusAsync(id, JobPostingStatus.Closed, Hrb());
        Assert.Null(await service.GetOpenAsync("ausbildung-zum-special-agent"));
    }

    [Fact]
    public async Task Nothing_goes_out_while_the_module_is_off()
    {
        using var ctx = new SqliteTestContext();
        var id = await Build(ctx).SaveAsync(null, Input(), Hrb());
        await Build(ctx).SetStatusAsync(id, JobPostingStatus.Published, Hrb());

        Assert.Empty(await Build(ctx, moduleOn: false).GetOpenAsync());
    }

    [Fact]
    public async Task The_address_is_unique_and_stays_when_the_title_changes()
    {
        using var ctx = new SqliteTestContext();
        var service = Build(ctx);
        var first = await service.SaveAsync(null, Input(), Hrb());
        var second = await service.SaveAsync(null, Input(), Hrb());

        await service.SaveAsync(first, Input("Neuer Titel"), Hrb());

        Assert.Equal("ausbildung-zum-special-agent", (await service.GetAsync(first, Hrb()))!.Slug);
        Assert.Equal("ausbildung-zum-special-agent-2", (await service.GetAsync(second, Hrb()))!.Slug);
    }

    [Fact]
    public async Task An_expired_posting_needs_a_new_deadline_first()
    {
        using var ctx = new SqliteTestContext();
        var service = Build(ctx);
        var id = await service.SaveAsync(null, Input() with { Deadline = DateTime.Today.AddDays(-1) }, Hrb());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetStatusAsync(id, JobPostingStatus.Published, Hrb()));
    }

    [Fact]
    public async Task A_copy_is_a_draft_with_the_same_content()
    {
        using var ctx = new SqliteTestContext();
        var service = Build(ctx);
        var id = await service.SaveAsync(null, Input(), Hrb());
        await service.SetStatusAsync(id, JobPostingStatus.Published, Hrb());

        var copy = await service.GetAsync(await service.CopyAsync(id, Hrb()), Hrb());

        Assert.Equal(JobPostingStatus.Draft, copy!.Status);
        Assert.Equal("Ausbildung zum Special Agent (Kopie)", copy.Title);
        Assert.Equal((await service.GetAsync(id, Hrb()))!.RequirementsJson, copy.RequirementsJson);
    }

    [Fact]
    public async Task Moving_changes_the_order_outside()
    {
        using var ctx = new SqliteTestContext();
        var service = Build(ctx);
        foreach (var title in new[] { "Eins", "Zwei" })
        {
            await service.SetStatusAsync(await service.SaveAsync(null, Input(title), Hrb()), JobPostingStatus.Published, Hrb());
        }

        await service.MoveAsync((await service.ListAsync(Hrb()))[1].Posting.Id, -1, Hrb());

        Assert.Equal(["Zwei", "Eins"], (await service.GetOpenAsync()).Select(p => p.Title));
    }

    [Fact]
    public async Task Removing_waits_for_closing_and_leaves_the_application()
    {
        using var ctx = new SqliteTestContext();
        var service = Build(ctx);
        var id = await service.SaveAsync(null, Input(), Hrb());
        await service.SetStatusAsync(id, JobPostingStatus.Published, Hrb());
        await using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("u1", status: AgentStatus.Applicant));
            db.Bewerbungen.Add(new Bewerbung { Id = "b1", CaseNumber = "B-1", ApplicantUserId = "u1", Name = "Max", PostingId = id, PostingTitle = "Ausbildung" });
            await db.SaveChangesAsync();
        }
        Assert.Equal(1, Assert.Single(await service.ListAsync(Hrb())).Applications);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RemoveAsync(id, Hrb()));
        await service.SetStatusAsync(id, JobPostingStatus.Closed, Hrb());
        await service.RemoveAsync(id, Hrb());

        await using var read = ctx.NewContext();
        Assert.Empty(await read.JobPostings.ToListAsync());
        Assert.Equal("Ausbildung", (await read.Bewerbungen.SingleAsync()).PostingTitle);
        // the database clears the reference; foreign keys are off in here
        var reference = read.Model.FindEntityType(typeof(Bewerbung))!.GetForeignKeys().Single(k => k.PrincipalEntityType.ClrType == typeof(JobPosting));
        Assert.Equal(DeleteBehavior.SetNull, reference.DeleteBehavior);
    }

    [Fact]
    public async Task Only_the_administration_writes()
    {
        using var ctx = new SqliteTestContext();
        var service = Build(ctx);
        var id = await service.SaveAsync(null, Input(), Hrb());

        foreach (var actor in new[] { Junior(), Reader() })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveAsync(null, Input(), actor));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SetStatusAsync(id, JobPostingStatus.Published, actor));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CopyAsync(id, actor));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.MoveAsync(id, 1, actor));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.RemoveAsync(id, actor));
        }
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListAsync(Junior()));
        Assert.Single(await service.ListAsync(Reader()));
    }
}

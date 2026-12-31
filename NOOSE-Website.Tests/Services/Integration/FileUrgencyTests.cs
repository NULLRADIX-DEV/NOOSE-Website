using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>What presses on a case and a drug route.</summary>
public sealed class FileUrgencyTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static RecordUrgencyService Build(SqliteTestContext ctx)
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var policy = new PartnerVisibilityPolicyService(ctx.Factory, new PartnerUnitService(ctx.Factory, cache), cache,
            new PartnerReleaseGeneration());
        return new RecordUrgencyService(ctx.Factory, policy, Substitute.For<IAccessLogService>(),
            Substitute.For<ITimelineService>(), Substitute.For<IPublicWantedService>());
    }

    private static async Task SeedAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.Cases.Add(new Case { Id = "c1", CaseNumber = "V-1", Title = "Hafen" });
        db.DrugRoutes.Add(new DrugRoute { Id = "r1", CaseNumber = "R-1", Designation = "Route" });
        db.Followups.Add(new Followup { EntityType = nameof(Case), EntityId = "c1", DueAt = Now.AddDays(-1) });
        db.Jobs.AddRange(
            new Job { Id = "j1", CaseNumber = "A-1", Title = "Überfällig", Status = JobStatus.Open, DueDate = Now.AddDays(-1) },
            new Job { Id = "j2", CaseNumber = "A-2", Title = "Erledigt", Status = JobStatus.Done, DueDate = Now.AddDays(-1) });
        db.Links.AddRange(
            new Link { SourceType = nameof(Job), SourceId = "j1", TargetType = nameof(Case), TargetId = "c1" },
            new Link { SourceType = nameof(Job), SourceId = "j2", TargetType = nameof(Case), TargetId = "c1" },
            new Link { SourceType = nameof(Job), SourceId = "j1", TargetType = nameof(DrugRoute), TargetId = "r1" });
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Case), EntityId = "c1", Agency = PartnerAgency.Parlament });
        await db.SaveChangesAsync();
    }

    [Theory]
    [InlineData(nameof(Case), "c1", 2)]
    [InlineData(nameof(DrugRoute), "r1", 1)]
    public async Task Overdue_followups_and_open_tasks_press(string type, string id, int expected)
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var viewer = ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

        var lines = await Build(ctx).GetWithNewsAsync(type, id, viewer, null);

        Assert.Equal(expected, lines.Count);
        Assert.Contains(lines, l => l.Href == "/aufgaben/j1");
    }

    [Fact]
    public async Task A_partner_never_reads_a_task()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var partner = ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
            .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build();

        var lines = await Build(ctx).GetWithNewsAsync(nameof(Case), "c1", partner, null);

        Assert.DoesNotContain(lines, l => l.Href!.StartsWith("/aufgaben/", StringComparison.Ordinal));
    }
}

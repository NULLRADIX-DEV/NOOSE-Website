using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Counts and row details of the application list, under the viewer's rights.</summary>
public sealed class ApplicationListInsightServiceTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static ViewerScope Hr() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("hr").AsHrb().WithRank(Rank.Trainee).Build());

    private static ViewerScope Junior() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build());

    private static ViewerScope Partner() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee).AsPartner(PartnerAgency.DoJ, PartnerRank.Member).Build());

    private static Bewerbung B(string id, BewerbungStatus status, string? handler = null) => new()
    {
        Id = id,
        Name = $"Bewerber {id}",
        CaseNumber = $"FIB-B-2026-{id}",
        ApplicantUserId = $"u-{id}",
        Status = status,
        AssignedAgentId = handler,
        AssignedAgentName = handler,
        PriorExperience = "Vier Jahre Streife. Mehr folgt.",
        Look = """{"haar":"kurz"}""",
        SubmittedAt = Now.AddDays(-3),
    };

    private static async Task SeedAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.Users.AddRange(Seed.Agent("u-done"));
        db.Bewerbungen.AddRange(B("new", BewerbungStatus.Eingereicht), B("test", BewerbungStatus.ImTest, "hr"),
            B("done", BewerbungStatus.Angenommen, "other"));
        db.BewerbungTestAssignments.Add(new BewerbungTestAssignment
        {
            BewerbungId = "test",
            TestId = "t1",
            StartedAt = Now.AddHours(-2),
            CompletedAt = Now.AddHours(-1),
        });
        db.BewerbungMessages.Add(new BewerbungMessage
        {
            BewerbungId = "new",
            Audience = BewerbungMessageAudience.Bewerber,
            AuthorIsApplicant = true,
            Text = "Hallo",
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Rows_say_what_waits_and_who_has_it()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        var rows = await new ApplicationListInsightService(ctx.Factory).GetExtrasAsync(["new", "test", "done"], Hr());

        Assert.Equal("Vier Jahre Streife.", rows["new"].Summary);
        Assert.Equal("Nachricht vom Bewerber ist offen", rows["new"].Hint);
        Assert.Null(rows["new"].Handler);
        Assert.NotNull(rows["new"].Look);
        Assert.Equal("Test wartet auf Korrektur", rows["test"].Hint);
        Assert.True(rows["test"].Mine);
        Assert.True(rows["done"].Promoted);
        Assert.Null(rows["done"].Hint);
    }

    [Fact]
    public async Task Someone_outside_recruiting_learns_nothing()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var service = new ApplicationListInsightService(ctx.Factory);

        foreach (var scope in new[] { Junior(), Partner() })
        {
            Assert.Empty(await service.GetExtrasAsync(["new", "test", "done"], scope));
            Assert.Empty(await service.GetPresetCountsAsync(scope));
        }
    }

    [Fact]
    public async Task Preset_counts_follow_the_presets()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        var counts = await new ApplicationListInsightService(ctx.Factory).GetPresetCountsAsync(Hr());

        Assert.Equal(3, counts["alle"]);
        Assert.Equal(2, counts["offen"]);
        Assert.Equal(1, counts["meine"]);
        Assert.Equal(0, counts["muendlich"]);
        Assert.Equal(1, counts["fertig"]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task The_queries_do_not_grow_with_the_rows(int rows)
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var counter = new QueryCounter();
        var service = new ApplicationListInsightService(counter.FactoryFor(ctx));
        string[] ids = ["new", "test", "done"];

        await service.GetExtrasAsync(ids[..rows], Hr());
        Assert.Equal(4, counter.Commands);

        counter.Reset();
        await service.GetPresetCountsAsync(Hr());
        Assert.Equal(1, counter.Commands);
    }
}

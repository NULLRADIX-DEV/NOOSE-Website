using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Rating sheets on an application: who rates, the blind rule and closed applications.</summary>
public sealed class ApplicationRatingServiceTests
{
    private static (ApplicationRatingService Svc, List<string> Reported) Build(SqliteTestContext ctx)
    {
        var broadcaster = new BewerbungBroadcaster();
        var reported = new List<string>();
        broadcaster.Modified += id => reported.Add(id);
        var categories = new RatingCategoryService(ctx.Factory, new MemoryCache(new MemoryCacheOptions()));
        return (new ApplicationRatingService(ctx.Factory, categories, broadcaster), reported);
    }

    private static ClaimsPrincipal Hrb(string id = "hrb", string codename = "Falcon")
        => ClaimsPrincipalBuilder.Agent(id).AsHrb().WithRank(Rank.Trainee).WithCodename(codename).Build();

    private static ClaimsPrincipal Board(string id = "board")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.AssistantDirector).WithCodename("Chief").Build();

    private static ClaimsPrincipal Reader()
        => ClaimsPrincipalBuilder.Agent("reader").WithRank(Rank.Director).AsTeamLead().Build();

    private static Dictionary<string, int> All(int value)
        => RatingRules.Defaults.ToDictionary(c => c.Id, _ => value);

    private static void SeedApplication(SqliteTestContext ctx, string id = "b1", BewerbungStatus status = BewerbungStatus.ImVorstellungsgespraech)
    {
        using var db = ctx.NewContext();
        db.Bewerbungen.Add(new Bewerbung
        {
            Id = id,
            CaseNumber = "FIB-B-2026-" + id,
            ApplicantUserId = "u-" + id,
            Name = "Max Mustermann",
            Status = status,
            SubmittedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        });
        db.SaveChanges();
    }

    [Fact]
    public async Task Save_then_get_reveals_summary_and_all_sheets()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx);
        var (svc, reported) = Build(ctx);

        await svc.SaveAsync("b1", All(8), Hrb());
        await svc.SaveAsync("b1", All(6), Board());
        var view = await svc.GetAsync("b1", Hrb());

        Assert.True(view.Revealed);
        Assert.True(view.MayRate);
        Assert.Equal(2, view.RaterCount);
        Assert.Equal(7.0, view.Summary!.Total);
        Assert.Equal(2, view.Sheets!.Count);
        Assert.Equal("Falcon", view.MySheet!.RaterName);
        Assert.Equal(8, view.MySheet.Scores["auftreten"]);
        Assert.Equal(["b1", "b1"], reported);
    }

    [Fact]
    public async Task Before_own_sheet_only_the_count_is_visible()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx);
        var (svc, _) = Build(ctx);
        await svc.SaveAsync("b1", All(9), Board());

        var view = await svc.GetAsync("b1", Hrb());

        Assert.False(view.Revealed);
        Assert.Equal(1, view.RaterCount);
        Assert.Null(view.Summary);
        Assert.Null(view.Sheets);
        Assert.Null(view.MySheet);
        Assert.True(view.MayRate);
    }

    [Fact]
    public async Task Reader_sees_everything_but_cannot_rate()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx);
        var (svc, _) = Build(ctx);
        await svc.SaveAsync("b1", All(5), Hrb());

        var view = await svc.GetAsync("b1", Reader());

        Assert.True(view.Revealed);
        Assert.False(view.MayRate);
        Assert.Single(view.Sheets!);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SaveAsync("b1", All(5), Reader()));
    }

    [Fact]
    public async Task Second_save_updates_the_same_sheet()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx);
        var (svc, _) = Build(ctx);

        await svc.SaveAsync("b1", All(3), Hrb());
        await svc.SaveAsync("b1", All(10), Hrb());

        var sheet = Assert.Single(ctx.NewContext().Bewertungsboegen.ToList());
        Assert.Equal("hrb", sheet.RaterId);
        Assert.Equal(10.0, (await svc.GetAsync("b1", Hrb())).Summary!.Total);
    }

    [Theory]
    [InlineData(BewerbungStatus.Angenommen)]
    [InlineData(BewerbungStatus.Abgelehnt)]
    [InlineData(BewerbungStatus.Geschlossen)]
    public async Task Save_refused_on_closed_application(BewerbungStatus status)
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, status: status);
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SaveAsync("b1", All(5), Hrb()));
        Assert.False((await svc.GetAsync("b1", Hrb())).MayRate);
    }

    [Fact]
    public async Task Save_refused_for_plain_agent_and_demo()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx);
        var (svc, _) = Build(ctx);
        var plain = ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.SpecialAgent).Build();
        var demo = ClaimsPrincipalBuilder.Agent("demo").WithRank(Rank.Director).AsHrb().AsDemo().Build();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SaveAsync("b1", All(5), plain));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SaveAsync("b1", All(5), demo));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GetAsync("b1", plain));
    }

    [Fact]
    public async Task Save_and_get_refused_for_section_chief_without_hrb()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx);
        var (svc, _) = Build(ctx);
        var chief = ClaimsPrincipalBuilder.Agent("sc").WithRank(Rank.SectionChief).Build();

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SaveAsync("b1", All(5), chief));
        Assert.Equal(Permission.StaffingDenied, ex.Message);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GetAsync("b1", chief));
    }

    [Fact]
    public async Task Save_refuses_out_of_scale_and_missing_category()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx);
        var (svc, _) = Build(ctx);
        var missing = All(5);
        missing.Remove("motivation");

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SaveAsync("b1", All(11), Hrb()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SaveAsync("b1", missing, Hrb()));
    }

    [Fact]
    public async Task Scores_hide_total_until_rated()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, "b1");
        SeedApplication(ctx, "b2");
        var (svc, _) = Build(ctx);
        await svc.SaveAsync("b1", All(8), Board());
        await svc.SaveAsync("b2", All(4), Board());
        await svc.SaveAsync("b2", All(6), Hrb());

        var scores = await svc.ScoresAsync(Hrb());

        Assert.Equal(1, scores["b1"].RaterCount);
        Assert.Null(scores["b1"].Total);
        Assert.Equal(2, scores["b2"].RaterCount);
        Assert.Equal(5.0, scores["b2"].Total);
        Assert.Equal(8.0, (await svc.ScoresAsync(Reader()))["b1"].Total);
    }

    [Fact]
    public async Task Closed_application_reveals_results_to_everyone()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx, "b1");
        var (svc, _) = Build(ctx);
        await svc.SaveAsync("b1", All(8), Board());
        await using (var db = ctx.NewContext())
        {
            await db.Bewerbungen.Where(b => b.Id == "b1")
                .ExecuteUpdateAsync(u => u.SetProperty(b => b.Status, BewerbungStatus.Angenommen));
        }

        var view = await svc.GetAsync("b1", Hrb());

        Assert.True(view.Revealed);
        Assert.Equal(8.0, view.Summary!.Total);
        Assert.Equal(8.0, (await svc.ScoresAsync(Hrb()))["b1"].Total);
    }

    [Fact]
    public async Task Sheet_is_visible_only_to_the_recruiting_audience()
    {
        using var ctx = new SqliteTestContext();
        SeedApplication(ctx);
        var (svc, _) = Build(ctx);
        await svc.SaveAsync("b1", All(5), Hrb());
        var sheetId = ctx.NewContext().Bewertungsboegen.Single().Id;
        var plain = ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.SpecialAgent).Build();

        await using var db = ctx.NewContext();
        Assert.False(await Visibility.IsRecordVisibleAsync(db, nameof(Bewertungsbogen), sheetId, ViewerScope.From(plain)));
        Assert.True(await Visibility.IsRecordVisibleAsync(db, nameof(Bewertungsbogen), sheetId, ViewerScope.From(Hrb())));
    }

    [Fact]
    public void Sheet_values_stay_out_of_the_protocol()
    {
        Assert.True(AuditRedaction.Hides(nameof(Bewertungsbogen), nameof(Bewertungsbogen.ScoresJson)));
    }
}

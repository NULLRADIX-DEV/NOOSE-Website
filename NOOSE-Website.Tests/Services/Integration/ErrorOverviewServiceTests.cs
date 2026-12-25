using System.Security.Claims;
using NOOSE_Website.Data.Entities.Errors;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Errors;
using NOOSE_Website.Services.Errors;
using NOOSE_Website.Tests.Services.Usage;

namespace NOOSE_Website.Tests.Services.Integration;

public sealed class ErrorOverviewServiceTests : IDisposable
{
    private const string Number = "F-7K3QM";
    private const string Other = "F-AAAAA";

    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 25);

    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private ErrorOverviewService Service() => new(_ctx.Factory, new TestClock(Now));

    private static ClaimsPrincipal Admin() => ClaimsPrincipalBuilder.Agent().AsAdmin();

    private static ClaimsPrincipal Supervision() => ClaimsPrincipalBuilder.Agent().AsTeamLead();

    private static ClaimsPrincipal Leadership() => ClaimsPrincipalBuilder.Agent().WithRank(Rank.Director);

    private static ClaimsPrincipal Partner()
        => ClaimsPrincipalBuilder.Agent().AsPartner(PartnerAgency.LSPD, PartnerRank.Chief);

    private static ClaimsPrincipal DemoAdmin() => ClaimsPrincipalBuilder.Agent().AsAdmin().AsDemo();

    private static ErrorGroup Group(string number, ErrorStatus status = ErrorStatus.Open, int minutesAgo = 0) => new()
    {
        Number = number, Status = status, Type = "Typ", Place = "Ort",
        FirstSeenUtc = Now.UtcDateTime.AddDays(-30), LastSeenUtc = Now.UtcDateTime.AddMinutes(-minutesAgo),
        FirstBuild = "1.0.1", LastBuild = "1.0.10",
    };

    private async Task SeedAsync(params object[] rows)
    {
        await using var db = _ctx.NewContext();
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }

    private async Task<ErrorGroup> StoredAsync()
    {
        await using var db = _ctx.NewContext();
        return await db.ErrorGroups.SingleAsync();
    }

    private async Task AssertMayNotReadAsync(ClaimsPrincipal actor)
    {
        var service = Service();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListAsync(ErrorStatus.Open, null, actor));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync(Number, actor));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.OpenCountAsync(actor));
    }

    private async Task AssertMayNotWriteAsync(ClaimsPrincipal actor)
    {
        await SeedAsync(Group(Number));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => Service().SetStatusAsync(Number, ErrorStatus.Done, actor));

        var group = await StoredAsync();
        Assert.Equal((ErrorStatus.Open, (string?)null), (group.Status, group.ResolvedBuild));
    }

    [Fact]
    public async Task Admin_and_supervision_read()
    {
        await SeedAsync(Group(Number));

        foreach (var actor in new[] { Admin(), Supervision(), DemoAdmin() })
        {
            Assert.Single(await Service().ListAsync(ErrorStatus.Open, null, actor));
            Assert.NotNull(await Service().GetAsync(Number, actor));
            Assert.Equal(1, await Service().OpenCountAsync(actor));
        }
    }

    [Fact]
    public Task Leadership_without_admin_reads_nothing() => AssertMayNotReadAsync(Leadership());

    [Fact]
    public Task Partner_reads_nothing() => AssertMayNotReadAsync(Partner());

    [Fact]
    public Task Anonymous_reads_nothing() => AssertMayNotReadAsync(ClaimsPrincipalBuilder.Anonymous());

    [Fact]
    public Task Supervision_may_not_change_a_status() => AssertMayNotWriteAsync(Supervision());

    [Fact]
    public Task Leadership_may_not_change_a_status() => AssertMayNotWriteAsync(Leadership());

    [Fact]
    public Task Demo_admin_may_not_change_a_status() => AssertMayNotWriteAsync(DemoAdmin());

    [Fact]
    public async Task List_is_newest_first_and_counts_seven_days()
    {
        await SeedAsync(
            Group(Other, minutesAgo: 5),
            Group(Number),
            new ErrorDay { Number = Number, Day = Today, Count = 1 },
            new ErrorDay { Number = Number, Day = Today.AddDays(-6), Count = 2 },
            new ErrorDay { Number = Number, Day = Today.AddDays(-7), Count = 4 });

        var rows = await Service().ListAsync(ErrorStatus.Open, " ", Admin());

        Assert.Equal([(Number, 3L), (Other, 0L)], rows.Select(r => (r.Number, r.LastSevenDays)));
        var detail = (await Service().GetAsync(Number, Admin()))!;
        Assert.Equal(3, detail.Row.LastSevenDays);
        Assert.Equal([(Today, 1L), (Today.AddDays(-6), 2L), (Today.AddDays(-7), 4L)], detail.Days);
    }

    [Fact]
    public async Task Search_finds_every_status()
    {
        await SeedAsync(Group(Number, ErrorStatus.Done), Group(Other));

        var found = await Service().ListAsync(ErrorStatus.Open, "7k3qm", Admin());

        Assert.Equal(Number, Assert.Single(found).Number);
        Assert.Empty(await Service().ListAsync(ErrorStatus.Open, "abc", Admin()));
        Assert.Null(await Service().GetAsync("F-ZZZZZ", Admin()));
    }

    [Fact]
    public async Task Done_remembers_the_last_build_seen()
    {
        var seeded = Group(Number);
        seeded.Returned = true;
        await SeedAsync(seeded);

        await Service().SetStatusAsync(Number, ErrorStatus.Done, Admin());

        var group = await StoredAsync();
        Assert.Equal((ErrorStatus.Done, "1.0.10", false), (group.Status, group.ResolvedBuild, group.Returned));
    }

    [Theory]
    [InlineData(ErrorStatus.Open)]
    [InlineData(ErrorStatus.Ignored)]
    public async Task Reopening_clears_the_resolved_build(ErrorStatus status)
    {
        var seeded = Group(Number, ErrorStatus.Done);
        seeded.ResolvedBuild = "1.0.10";
        seeded.Returned = true;
        await SeedAsync(seeded);

        await Service().SetStatusAsync(Number, status, Admin());

        var group = await StoredAsync();
        Assert.Equal((status, (string?)null, false), (group.Status, group.ResolvedBuild, group.Returned));
    }

    [Fact]
    public async Task Unknown_number_or_status_is_refused()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => Service().SetStatusAsync(Number, ErrorStatus.Done, Admin()));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => Service().SetStatusAsync(Number, (ErrorStatus)9, Admin()));
    }

    [Fact]
    public async Task Open_count_counts_only_open()
    {
        await SeedAsync(Group(Number), Group(Other, ErrorStatus.Done), Group("F-BBBBB", ErrorStatus.Ignored));

        Assert.Equal(1, await Service().OpenCountAsync(Admin()));
    }

    [Fact]
    public void Report_text_is_complete()
    {
        var row = new ErrorRow(Number, "Microsoft.EntityFrameworkCore.DbUpdateException",
            "Services.PersonService.SaveAsync", "/personen/{Id}", 15,
            new DateTime(2026, 12, 25, 17, 2, 0, DateTimeKind.Utc), ErrorStatus.Open, false);
        var detail = new ErrorDetail(row,
            "An error occurred while saving the entity changes. → Duplicate entry '…' for key '…'", "<trace>",
            new DateTime(2026, 12, 24, 20, 40, 0, DateTimeKind.Utc), "1.0.812", "1.0.815",
            [(Today, 12L), (Today.AddDays(-1), 3L)]);

        var expected = string.Join("\n",
            "Fehler F-7K3QM (Offen)",
            "Typ: Microsoft.EntityFrameworkCore.DbUpdateException",
            "Ort: Services.PersonService.SaveAsync",
            "Seite: /personen/{Id}",
            "Zuerst: 24.12.2026 21:40 (1.0.812), zuletzt: 25.12.2026 18:02 (1.0.815)",
            "Anzahl je Tag: 25.12.: 12, 24.12.: 3",
            "",
            "An error occurred while saving the entity changes. → Duplicate entry '…' for key '…'",
            "",
            "<trace>");
        Assert.Equal(expected, ErrorReportText.For(detail));
    }

    [Fact]
    public void Report_text_shows_30_days_at_most()
    {
        var row = new ErrorRow(Number, "Typ", "Ort", null, 0, Now.UtcDateTime, ErrorStatus.Open, false);
        var days = Enumerable.Range(0, 31).Select(i => (Today.AddDays(-i), 1L)).ToList();
        var detail = new ErrorDetail(row, "Text", "Kette", Now.UtcDateTime, "1.0.1", "1.0.1", days);

        var text = ErrorReportText.For(detail);

        Assert.Contains("Seite: unbekannt\n", text);
        Assert.Contains("26.11.: 1\n", text);
        Assert.DoesNotContain("25.11.", text);
        Assert.Contains("Anzahl je Tag: –\n", ErrorReportText.For(detail with { Days = [] }));
    }
}

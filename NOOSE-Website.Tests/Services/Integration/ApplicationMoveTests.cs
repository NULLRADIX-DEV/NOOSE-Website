using System.Security.Claims;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Moving a running application to another posting, and one application per account.</summary>
public sealed class ApplicationMoveTests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private sealed record Rig(BewerbungService Service, INotificationService Notices);

    private static Rig Build(SqliteTestContext ctx)
    {
        var notices = Substitute.For<INotificationService>();
        return new Rig(new BewerbungService(ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<ISourcesStorageService>(),
            new BewerbungBroadcaster(), new BewerbungssperreService(ctx.Factory), notices, Substitute.For<IApplicantDmNotifier>(),
            FakeDiscordMembership.Always(DiscordMembership.Unknown), Substitute.For<IDiscordDmService>(),
            Substitute.For<IApplicationCaseService>(), FakeRecruitingAutomation.With(), Substitute.For<ILogger<BewerbungService>>()), notices);
    }

    private static ClaimsPrincipal Hrb(string id = "hrb")
        => ClaimsPrincipalBuilder.Agent(id).AsHrb().WithRank(Rank.Trainee).WithCodename("Falcon").Build();

    private static ClaimsPrincipal Applicant() => ClaimsPrincipalBuilder.Agent("u1").WithStatus(AgentStatus.Applicant).Build();

    private static ClaimsPrincipal OnlyReader() => ClaimsPrincipalBuilder.Agent("reader").WithRank(Rank.Director).AsTeamLead().Build();

    private static Bewerbung Application(string id, BewerbungStatus status) => new()
    {
        Id = id,
        CaseNumber = $"B-{id}",
        ApplicantUserId = "u1",
        Name = "Max Mustermann",
        Status = status,
        SecurityCheckPassed = true,
        PostingId = "alt",
        PostingTitle = "Ausbildung",
        SubmittedAt = T0,
        CreatedAt = T0,
    };

    private static JobPosting Posting(string id, string title, JobPostingStatus status = JobPostingStatus.Published,
        JobAudience audience = JobAudience.External) => new() { Id = id, Slug = id, Title = title, Status = status, Audience = audience };

    private static async Task<SqliteTestContext> SeededAsync(params Bewerbung[] applications)
    {
        var ctx = new SqliteTestContext();
        await using var db = ctx.NewContext();
        db.Users.Add(Seed.Agent("u1", status: AgentStatus.Applicant));
        var expired = Posting("frist", "Labor");
        expired.Deadline = T0;
        db.JobPostings.AddRange(Posting("alt", "Ausbildung"), Posting("neu", "Fahrdienst"), expired,
            Posting("innen", "Leitung", audience: JobAudience.Agents), Posting("zu", "Archiv", JobPostingStatus.Closed),
            Posting("entwurf", "Entwurf", JobPostingStatus.Draft));
        db.Bewerbungen.AddRange(applications);
        await db.SaveChangesAsync();
        return ctx;
    }

    private static Bewerbung Stored(SqliteTestContext ctx, string id = "b1")
    {
        using var db = ctx.NewContext();
        return db.Bewerbungen.Single(b => b.Id == id);
    }

    [Theory]
    [InlineData("neu", "Fahrdienst")]
    [InlineData("frist", "Labor")]
    public async Task Moving_changes_the_posting_and_keeps_the_progress(string target, string title)
    {
        using var ctx = await SeededAsync(Application("b1", BewerbungStatus.ImTest));
        var rig = Build(ctx);

        await rig.Service.MoveToPostingAsync("b1", target, "passt besser", Hrb());

        var moved = Stored(ctx);
        Assert.Equal((target, title), (moved.PostingId, moved.PostingTitle));
        Assert.Equal((BewerbungStatus.ImTest, (bool?)true), (moved.Status, moved.SecurityCheckPassed));
        using var db = ctx.NewContext();
        var trace = Assert.Single(db.BewerbungMessages.ToList());
        Assert.Equal((BewerbungMessageAudience.Intern, "Falcon"), (trace.Audience, trace.AuthorName));
        Assert.Contains("Ausbildung", trace.Text, StringComparison.Ordinal);
        Assert.Contains(title, trace.Text, StringComparison.Ordinal);
        Assert.Contains("passt besser", trace.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_applicant_hears_the_new_posting_but_not_the_reason()
    {
        using var ctx = await SeededAsync(Application("b1", BewerbungStatus.Eingereicht));
        var rig = Build(ctx);

        await rig.Service.MoveToPostingAsync("b1", "neu", "zu langsam", Hrb());

        await rig.Notices.Received(1).NotifyAsync("u1", NotificationType.Recruiting,
            Arg.Is<string>(t => t.Contains("Fahrdienst") && !t.Contains("langsam")), "/portal/status", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("alt", "schon")]
    [InlineData("zu", "nicht ausgeschrieben")]
    [InlineData("entwurf", "nicht ausgeschrieben")]
    [InlineData("innen", "Agenten im Dienst")]
    [InlineData("erfunden", "nicht mehr")]
    public async Task An_unfit_posting_is_refused(string target, string why)
    {
        using var ctx = await SeededAsync(Application("b1", BewerbungStatus.ImTest));

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => Build(ctx).Service.MoveToPostingAsync("b1", target, null, Hrb()));

        Assert.Contains(why, refused.Message, StringComparison.Ordinal);
        Assert.Equal("alt", Stored(ctx).PostingId);
    }

    [Theory]
    [InlineData(BewerbungStatus.Angenommen)]
    [InlineData(BewerbungStatus.Abgelehnt)]
    [InlineData(BewerbungStatus.Geschlossen)]
    public async Task A_decided_application_stays_where_it_is(BewerbungStatus status)
    {
        using var ctx = await SeededAsync(Application("b1", status));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Build(ctx).Service.MoveToPostingAsync("b1", "neu", null, Hrb()));

        Assert.Equal("alt", Stored(ctx).PostingId);
    }

    [Fact]
    public async Task A_ban_holds_for_every_posting()
    {
        using var ctx = await SeededAsync(Application("b1", BewerbungStatus.ImTest));
        await new BewerbungssperreService(ctx.Factory).BlacklistAsync("u1", "b1", "Max Mustermann", null, Hrb());

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => Build(ctx).Service.MoveToPostingAsync("b1", "neu", null, Hrb()));

        Assert.Contains("alle Stellen", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Readers_and_the_applicant_cannot_move_it()
    {
        using var ctx = await SeededAsync(Application("b1", BewerbungStatus.ImTest));
        var service = Build(ctx).Service;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.MoveToPostingAsync("b1", "neu", null, OnlyReader()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.MoveToPostingAsync("b1", "neu", null, Hrb("u1")));

        Assert.Equal("alt", Stored(ctx).PostingId);
    }

    [Fact]
    public async Task A_rejection_cannot_be_turned_while_another_application_runs()
    {
        using var ctx = await SeededAsync(Application("b1", BewerbungStatus.Abgelehnt), Application("b2", BewerbungStatus.Eingereicht));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Build(ctx).Service.SetStatusAsync("b1", BewerbungStatus.Angenommen, null, Hrb()));

        Assert.Equal(BewerbungStatus.Abgelehnt, Stored(ctx).Status);
    }

    [Theory]
    [InlineData(BewerbungStatus.Eingereicht, false, ApplicationObstacle.Running)]
    [InlineData(BewerbungStatus.Angenommen, false, ApplicationObstacle.Running)]
    [InlineData(BewerbungStatus.Angenommen, true, ApplicationObstacle.None)]
    [InlineData(BewerbungStatus.ImTest, true, ApplicationObstacle.Running)]
    [InlineData(BewerbungStatus.Abgelehnt, false, ApplicationObstacle.None)]
    [InlineData(BewerbungStatus.Geschlossen, true, ApplicationObstacle.None)]
    public async Task Only_a_running_application_stands_in_the_way(BewerbungStatus status, bool agent, ApplicationObstacle expected)
    {
        using var ctx = await SeededAsync(Application("b1", status));

        Assert.Equal(expected, await Build(ctx).Service.GetObstacleAsync(agent ? Hrb("u1") : Applicant()));
    }

    [Fact]
    public async Task A_ban_stands_in_the_way_of_every_posting()
    {
        using var ctx = await SeededAsync(Application("b1", BewerbungStatus.Abgelehnt));
        await new BewerbungssperreService(ctx.Factory).BanAsync("u1", "b1", "Max Mustermann", null, Hrb());

        Assert.Equal(ApplicationObstacle.Banned, await Build(ctx).Service.GetObstacleAsync(Applicant()));
    }
}

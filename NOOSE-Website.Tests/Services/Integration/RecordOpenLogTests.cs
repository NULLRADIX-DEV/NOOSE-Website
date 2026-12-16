using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Appointments;
using NOOSE_Website.Data.Entities.Informants;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.Meetings;
using NOOSE_Website.Data.Entities.Regulation;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Former direct loggers write one access row per open.</summary>
public sealed class RecordOpenLogTests : IDisposable
{
    private static readonly DateTime Stamp = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private static ClaimsPrincipal Plain(string id) => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).Build();

    private static ClaimsPrincipal Partner(string id)
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Director).AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

    private RecordOpenService OpenService(string agentId)
    {
        var user = Substitute.For<ICurrentUserService>();
        user.GetAsync().Returns(new CurrentUserInfo(agentId, agentId, false, false, false));
        return new RecordOpenService(new AccessLogService(_ctx.Factory, user), _ctx.Factory, new RecordOpenOptions(MaxConcurrency: 1));
    }

    private async Task<List<(string Type, string Id, string? Agent)>> RowsAsync()
    {
        await using var check = _ctx.NewContext();
        return (await check.AccessLogs.AsNoTracking().ToListAsync())
            .Select(r => (r.EntityType, r.EntityId, r.AgentId))
            .OrderBy(r => r.EntityType).ThenBy(r => r.EntityId)
            .ToList();
    }

    private async Task SeedRegulationAsync()
    {
        await using var db = _ctx.NewContext();
        db.RegulationSections.AddRange(
            RegulationFixture.SectionRow("s-live", 10),
            RegulationFixture.SectionRow("s-trash", 20, configure: s => s.IsDeleted = true));
        db.RegulationParagraphs.AddRange(
            RegulationFixture.ParagraphRow("p-live", "s-live"),
            RegulationFixture.ParagraphRow("p-trash", "s-trash"));
        db.RegulationVersions.AddRange(
            RegulationFixture.VersionRow("p-live", 1),
            RegulationFixture.VersionRow("p-trash", 1));
        await db.SaveChangesAsync();
    }

    private async Task SeedInformantAsync()
    {
        await using var db = _ctx.NewContext();
        db.Users.Add(Seed.Agent("handler"));
        db.Informants.Add(new Informant
        {
            Id = "inf-1", CaseNumber = "FIB-VP-2026-0001", RealName = "Max Mustermann", HandlerId = "handler", CreatedAt = Stamp,
        });
        await db.SaveChangesAsync();
    }

    private async Task<bool> OpenInformantAsync(string id, ClaimsPrincipal viewer)
    {
        var svc = new InformantService(_ctx.Factory, Substitute.For<ICaseNumberService>());
        var result = await OpenService(viewer.GetAgentId()!).OpenAsync(nameof(Informant), id, ViewerScope.From(viewer),
            c => svc.GetDetailAsync(id, viewer, c));
        return result.Head is not null;
    }

    private async Task<bool> OpenRegulationAsync(string id, ClaimsPrincipal viewer)
    {
        var svc = RegulationFixture.Build(_ctx).Svc;
        var result = await OpenService(viewer.GetAgentId()!).OpenAsync(nameof(RegulationParagraph), id, ViewerScope.From(viewer),
            c => svc.GetParagraphAsync(id, null, viewer, c));
        return result.Head is not null;
    }

    [Fact]
    public async Task Informant_and_regulation_open_log_once()
    {
        await SeedInformantAsync();
        await SeedRegulationAsync();

        Assert.True(await OpenInformantAsync("inf-1", Plain("a")));
        Assert.True(await OpenRegulationAsync("p-live", Plain("a")));
        // invisible opens
        Assert.False(await OpenInformantAsync("inf-1", Partner("p")));
        Assert.False(await OpenInformantAsync("inf-missing", Plain("a")));
        Assert.False(await OpenRegulationAsync("p-live", Partner("p")));
        Assert.False(await OpenRegulationAsync("p-trash", Plain("a")));
        Assert.False(await OpenRegulationAsync("p-missing", Plain("a")));

        Assert.Equal(
            [(nameof(Informant), "inf-1", "a"), (nameof(RegulationParagraph), "p-live", "a")],
            await RowsAsync());
    }

    [Fact]
    public async Task Job_appointment_and_meeting_open_log_once()
    {
        await using (var db = _ctx.NewContext())
        {
            db.Jobs.AddRange(
                new Job { Id = "job-open", CaseNumber = "FIB-AU-1", Title = "Offen", CreatedAt = Stamp },
                new Job { Id = "job-closed", CaseNumber = "FIB-AU-2", Title = "Geheim", IsRestricted = true, CreatedById = "owner", CreatedAt = Stamp });
            db.Appointments.AddRange(
                new Appointment { Id = "apt-open", CaseNumber = "FIB-TE-1", Title = "Offen", Start = Stamp, CreatedAt = Stamp },
                new Appointment
                {
                    Id = "apt-closed", CaseNumber = "FIB-TE-2", Title = "Geheim", Start = Stamp, CreatedById = "owner", CreatedAt = Stamp,
                    Visibility = AppointmentVisibilityLevel.Restricted,
                });
            db.Meetings.Add(new Meeting { Id = "meet-1", CaseNumber = "FIB-BS-1", Title = "Runde", Start = Stamp, CreatedAt = Stamp });
            await db.SaveChangesAsync();
        }
        var notifications = Substitute.For<INotificationService>();
        var jobs = new JobService(_ctx.Factory, Substitute.For<ICaseNumberService>(), notifications);
        var appointments = new AppointmentService(_ctx.Factory, Substitute.For<ICaseNumberService>(), notifications);
        var meetings = new MeetingService(_ctx.Factory, Substitute.For<ICaseNumberService>(), notifications, Substitute.For<ILinkService>());
        var viewer = Plain("a");
        var scope = ViewerScope.From(viewer);
        var open = OpenService("a");

        Assert.NotNull((await open.OpenAsync(nameof(Job), "job-open", scope, c => jobs.GetDetailAsync("job-open", viewer, c))).Head);
        Assert.Null((await open.OpenAsync(nameof(Job), "job-closed", scope, c => jobs.GetDetailAsync("job-closed", viewer, c))).Head);
        Assert.NotNull((await open.OpenAsync(nameof(Appointment), "apt-open", scope, c => appointments.GetDetailAsync("apt-open", viewer, c))).Head);
        Assert.Null((await open.OpenAsync(nameof(Appointment), "apt-closed", scope, c => appointments.GetDetailAsync("apt-closed", viewer, c))).Head);
        Assert.NotNull((await open.OpenAsync(nameof(Meeting), "meet-1", scope, c => meetings.GetDetailAsync("meet-1", c))).Head);
        Assert.Null((await open.OpenAsync(nameof(Meeting), "meet-missing", scope, c => meetings.GetDetailAsync("meet-missing", c))).Head);

        Assert.Equal(
            [(nameof(Appointment), "apt-open", "a"), (nameof(Job), "job-open", "a"), (nameof(Meeting), "meet-1", "a")],
            await RowsAsync());
    }
}

using System.Data.Common;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Absences;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for <see cref="EmergencyAlarmService"/> against in-memory SQLite.</summary>
public sealed class EmergencyAlarmServiceTests
{
    private static (EmergencyAlarmService Service, INotificationService Notifications, List<string> Reports) Build(
        SqliteTestContext ctx, IDbContextFactory<AppDbContext>? factory = null, IOperationService? operations = null)
    {
        var notifications = Substitute.For<INotificationService>();
        var broadcaster = new EmergencyAlarmBroadcaster();
        var reports = new List<string>();
        broadcaster.Modified += reports.Add;
        return (new EmergencyAlarmService(factory ?? ctx.Factory, broadcaster, notifications, operations ?? Operations(ctx)),
            notifications, reports);
    }

    // service whose next alarm UPDATE first runs a concurrent write
    private static (EmergencyAlarmService Service, BeforeAlarmUpdate Race) BuildRacing(SqliteTestContext ctx)
    {
        var race = new BeforeAlarmUpdate();
        var factory = new TestDbContextFactory(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(ctx.Connection)
            .AddInterceptors(race)
            .Options);
        return (Build(ctx, factory).Service, race);
    }

    // real service, so allocation and its rights run along
    private static OperationService Operations(SqliteTestContext ctx)
    {
        var caseNo = Substitute.For<ICaseNumberService>();
        // unique across service instances
        caseNo.NextAsync(Arg.Any<AppDbContext>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => $"FIB-OP-{Guid.NewGuid():N}");
        return new OperationService(ctx.Factory, caseNo, Substitute.For<IProfileSuggestionService>(),
            Substitute.For<INotificationService>(), Substitute.For<IRecencyService>(), new MemoryCache(new MemoryCacheOptions()),
            new SapGrantService(ctx.Factory));
    }

    private static Operation StoredOperation(SqliteTestContext ctx, string operationId)
    {
        using var db = ctx.NewContext();
        return db.Operations.AsNoTracking().Include(o => o.Agents).Single(o => o.Id == operationId);
    }

    private static int OperationCount(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        return db.Operations.Count();
    }

    // trigger, answer, end: the state convert and attach need
    private static async Task<string> EndedAlarmAsync(EmergencyAlarmService svc, ClaimsPrincipal triggerer,
        EmergencyAlarmInput input, params (string Id, EmergencyAlarmAnswer Answer)[] answers)
    {
        var id = await svc.TriggerAsync(input, triggerer);
        foreach (var (agentId, answer) in answers)
        {
            await svc.RespondAsync(id, answer, Junior(agentId));
        }
        await svc.EndAsync(id, triggerer);
        return id;
    }

    private static ClaimsPrincipal As(string id, Rank rank)
        => ClaimsPrincipalBuilder.Agent(id).WithRank(rank).WithCodename($"Codename-{id}").Build();

    private static ClaimsPrincipal Leader(string id = "lead") => As(id, Rank.SectionChief);

    private static ClaimsPrincipal Junior(string id = "junior") => As(id, Rank.SpecialAgent);

    private static ClaimsPrincipal Operator(string id)
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).WithCodename($"Codename-{id}").AsTru().Build();

    private static ClaimsPrincipal Partner(string id = "partner")
        => ClaimsPrincipalBuilder.Agent(id).AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build();

    private static ClaimsPrincipal Supervision(string id = "tl")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Director).AsTeamLead().Build();

    private static EmergencyAlarmInput Input(Division? target = null, string? reason = null,
        string situation = "Geiselnahme", string? location = "Maze Bank")
        => new(situation, location, target, reason);

    private static void Agents(SqliteTestContext ctx, params Data.Entities.Agent[] agents)
    {
        using var db = ctx.NewContext();
        db.Users.AddRange(agents);
        db.SaveChanges();
    }

    private static Data.Entities.Agent Agent(string id, Rank rank = Rank.SpecialAgent, Division division = Division.Id,
        Action<Data.Entities.Agent>? configure = null)
        => Seed.Agent(id, rank, configure: a =>
        {
            a.Division = division;
            configure?.Invoke(a);
        });

    private static void AbsentToday(SqliteTestContext ctx, string agentId)
    {
        var today = MeetingTime.Day(DateTime.UtcNow);
        using var db = ctx.NewContext();
        db.Absences.Add(new Absence
        {
            AgentId = agentId, FromDate = today.AddDays(-1), ToDate = today.AddDays(1), Days = 3,
            Category = AbsenceCategory.Vacation,
        });
        db.SaveChanges();
    }

    private static List<EmergencyAlarmRecipient> Rows(SqliteTestContext ctx, string alarmId)
    {
        using var db = ctx.NewContext();
        return db.EmergencyAlarmRecipients.AsNoTracking().Where(r => r.AlarmId == alarmId).ToList();
    }

    private static EmergencyAlarm Stored(SqliteTestContext ctx, string alarmId)
    {
        using var db = ctx.NewContext();
        return db.EmergencyAlarms.AsNoTracking().Single(a => a.Id == alarmId);
    }

    private static bool Same(IReadOnlyCollection<string> ids, params string[] expected)
        => ids.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(expected.OrderBy(x => x, StringComparer.Ordinal));

    // ---------- list rows ----------

    [Fact]
    public async Task RowExtras_AndCount_HideClassifiedFromOthersAndAllFromPartners()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(new EmergencyAlarmInput("Zugriff", "Davis", null, null, IsClassified: true), Leader());

        var own = Assert.Single(await svc.GetRowExtrasAsync([id], Leader()));
        Assert.Equal("Davis", own.Value.Location);
        Assert.Contains(own.Value.Rows, r => r.AgentId == "lead" && r.Answer == EmergencyAlarmAnswer.Coming);
        Assert.Equal(1, await svc.CountAsync(Leader()));

        Assert.Empty(await svc.GetRowExtrasAsync([id], Junior("a1")));
        Assert.Equal(0, await svc.CountAsync(Junior("a1")));
        Assert.Empty(await svc.GetRowExtrasAsync([id], Partner()));
        Assert.Equal(0, await svc.CountAsync(Partner()));
    }

    // ---------- trigger ----------

    [Fact]
    public async Task Trigger_Leadership_AllTarget_SnapshotsSelectableExceptAbsent()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"), Agent("a2"), Agent("away"),
            Agent("partner", configure: a => a.PartnerAgency = PartnerAgency.LSPD),
            Agent("tl", Rank.Director, configure: a => a.IsTeamLead = true));
        AbsentToday(ctx, "away");
        var (svc, notifications, reports) = Build(ctx);

        var id = await svc.TriggerAsync(Input(), Leader());

        var rows = Rows(ctx, id);
        Assert.True(Same(rows.Select(r => r.AgentId).ToList(), "lead", "a1", "a2"));
        // the triggerer counts once, already coming
        var own = Assert.Single(rows, r => r.AgentId == "lead");
        Assert.Equal(EmergencyAlarmAnswer.Coming, own.Answer);
        Assert.NotNull(own.AnsweredAt);
        Assert.All(rows.Where(r => r.AgentId != "lead"), r => Assert.Null(r.Answer));
        var alarm = Stored(ctx, id);
        Assert.False(alarm.IsEmergency);
        Assert.Null(alarm.Reason);
        Assert.Equal("Codename-lead", alarm.TriggeredByName);
        await notifications.Received(1).NotifyManyAsync(
            Arg.Is<IReadOnlyCollection<string>>(ids => Same(ids, "a1", "a2")), NotificationType.EmergencyAlarm,
            "Einsatzalarm: Geiselnahme · Maze Bank", $"/einsatzalarme/{id}", "lead", Arg.Any<CancellationToken>());
        await notifications.DidNotReceive().NotifyManyAsync(Arg.Any<IReadOnlyCollection<string>>(),
            NotificationType.EmergencyAlarmByAgent, Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        Assert.Equal(new[] { id }, reports);
    }

    [Fact]
    public async Task Trigger_DivisionTarget_OnlyMembers_NoBoard()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("cid1"), Agent("hrt1", division: Division.Hrt),
            Agent("ad", Rank.AssistantDirector));
        var (svc, notifications, _) = Build(ctx);

        var id = await svc.TriggerAsync(Input(Division.Id), Leader());

        Assert.True(Same(Rows(ctx, id).Select(r => r.AgentId).ToList(), "lead", "cid1"));
        await notifications.Received(1).NotifyManyAsync(
            Arg.Is<IReadOnlyCollection<string>>(ids => Same(ids, "cid1")), NotificationType.EmergencyAlarm,
            Arg.Any<string>(), $"/einsatzalarme/{id}", "lead", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Trigger_BelowLeadership_WithoutReason_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("junior"));
        var (svc, _, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.TriggerAsync(Input(reason: "  "), Junior()));

        using var db = ctx.NewContext();
        Assert.Empty(db.EmergencyAlarms);
    }

    [Fact]
    public async Task Trigger_BelowLeadership_WithReason_MarksEmergencyAndBellsLeadership()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("junior"), Agent("a1"), Agent("sc", Rank.SectionChief),
            Agent("admin", configure: a => a.IsAdmin = true), Agent("dir", Rank.Director),
            Agent("tl", Rank.Director, configure: a => a.IsTeamLead = true),
            Agent("partner", Rank.Director, configure: a => a.PartnerAgency = PartnerAgency.LSPD));
        var (svc, notifications, _) = Build(ctx);

        var id = await svc.TriggerAsync(Input(reason: "  Schüsse gefallen  "), Junior());

        var alarm = Stored(ctx, id);
        Assert.True(alarm.IsEmergency);
        Assert.Equal("Schüsse gefallen", alarm.Reason);
        await notifications.Received(1).NotifyManyAsync(
            Arg.Is<IReadOnlyCollection<string>>(ids => Same(ids, "sc", "admin", "dir")),
            NotificationType.EmergencyAlarmByAgent,
            Arg.Is<string>(t => t.Contains("Codename-junior") && t.Contains("Geiselnahme") && !t.Contains("Schüsse")),
            $"/einsatzalarme/{id}", "junior", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Trigger_Partner_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.TriggerAsync(Input(reason: "x"), Partner()));
    }

    [Fact]
    public async Task Trigger_Supervision_Throws()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.TriggerAsync(Input(), Supervision()));
    }

    [Fact]
    public async Task Trigger_EmptySituation_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief));
        var (svc, _, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.TriggerAsync(Input(situation: "   "), Leader()));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.TriggerAsync(Input(situation: new string('x', EmergencyAlarmRules.MaxSituation + 1)), Leader()));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.TriggerAsync(Input(location: new string('x', EmergencyAlarmRules.MaxLocation + 1)), Leader()));
    }

    [Fact]
    public async Task Trigger_TriggererOutsideTarget_IsListedAsComing()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("hrt1", division: Division.Hrt), Agent("cid1"));
        var (svc, notifications, _) = Build(ctx);

        var id = await svc.TriggerAsync(Input(Division.Hrt), Leader());

        var rows = Rows(ctx, id);
        Assert.True(Same(rows.Select(r => r.AgentId).ToList(), "lead", "hrt1"));
        Assert.Equal(EmergencyAlarmAnswer.Coming, rows.Single(r => r.AgentId == "lead").Answer);
        await notifications.Received(1).NotifyManyAsync(
            Arg.Is<IReadOnlyCollection<string>>(ids => Same(ids, "hrt1")), NotificationType.EmergencyAlarm,
            Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Trigger_WithoutDefaultOrChoice_SetsExpiryThirtyMinutes()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief));
        var (svc, _, _) = Build(ctx);

        var id = await svc.TriggerAsync(Input(), Leader());

        var alarm = Stored(ctx, id);
        Assert.Equal(TimeSpan.FromMinutes(30), alarm.Expiry - alarm.TriggeredAt);
        Assert.Null(alarm.EndedAt);
    }

    private static ClaimsPrincipal Admin(string id = "adm")
        => ClaimsPrincipalBuilder.Agent(id).AsAdmin().WithRank(Rank.SpecialAgent).WithCodename($"Codename-{id}").Build();

    private static void StoreDefault(SqliteTestContext ctx, string raw)
    {
        using var db = ctx.NewContext();
        db.SystemSettings.Add(new SystemSetting { Key = SystemSettingKeys.EmergencyAlarmDurationMinutes, Value = raw });
        db.SaveChanges();
    }

    [Fact]
    public async Task Trigger_WithoutChoice_UsesTheStoredDefault()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief));
        var (svc, _, _) = Build(ctx);
        await svc.SaveDefaultMinutesAsync(45, Admin());

        var id = await svc.TriggerAsync(Input(), Leader());

        var alarm = Stored(ctx, id);
        Assert.Equal(TimeSpan.FromMinutes(45), alarm.Expiry - alarm.TriggeredAt);
    }

    [Fact]
    public async Task Trigger_ChosenMinutes_BeatTheDefault()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief));
        var (svc, _, _) = Build(ctx);
        await svc.SaveDefaultMinutesAsync(45, Admin());

        var id = await svc.TriggerAsync(Input() with { DurationMinutes = 5 }, Leader());

        var alarm = Stored(ctx, id);
        Assert.Equal(TimeSpan.FromMinutes(5), alarm.Expiry - alarm.TriggeredAt);
        Assert.Equal(alarm.TriggeredAt.AddMinutes(5), (await svc.GetDetailAsync(id, Leader()))!.Expiry);
    }

    [Fact]
    public async Task Trigger_AnyoneWhoMayTrigger_MayChooseTheDuration()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("junior"));
        var (svc, _, _) = Build(ctx);

        var id = await svc.TriggerAsync(Input(reason: "Eile") with { DurationMinutes = 90 }, Junior());

        var alarm = Stored(ctx, id);
        Assert.Equal(TimeSpan.FromMinutes(90), alarm.Expiry - alarm.TriggeredAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(121)]
    public async Task Trigger_MinutesOutsideTheLimits_AreRefusedAndStoreNothing(int minutes)
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief));
        var (svc, _, _) = Build(ctx);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.TriggerAsync(Input() with { DurationMinutes = minutes }, Leader()));

        Assert.Contains("zwischen 1 und 120 Minuten", ex.Message);
        using var db = ctx.NewContext();
        Assert.Empty(db.EmergencyAlarms);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(120)]
    public async Task Trigger_MinutesOnTheLimits_AreAccepted(int minutes)
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief));
        var (svc, _, _) = Build(ctx);

        var id = await svc.TriggerAsync(Input() with { DurationMinutes = minutes }, Leader());

        var alarm = Stored(ctx, id);
        Assert.Equal(TimeSpan.FromMinutes(minutes), alarm.Expiry - alarm.TriggeredAt);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("500")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task Default_WhenStoredValueIsInvalid_FallsBackToThirty(string stored)
    {
        using var ctx = new SqliteTestContext();
        StoreDefault(ctx, stored);
        var (svc, _, _) = Build(ctx);

        Assert.Equal(30, await svc.GetDefaultMinutesAsync());
    }

    [Fact]
    public async Task Default_WithoutStoredValue_IsThirty()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _) = Build(ctx);

        Assert.Equal(30, await svc.GetDefaultMinutesAsync());
    }

    [Fact]
    public async Task SaveDefault_Admin_StoresChangesAndLogsIt()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _) = Build(ctx);

        await svc.SaveDefaultMinutesAsync(60, Admin());
        await svc.SaveDefaultMinutesAsync(15, Admin());

        Assert.Equal(15, await svc.GetDefaultMinutesAsync());
        using var db = ctx.NewContext();
        Assert.Single(db.SystemSettings.Where(s => s.Key == SystemSettingKeys.EmergencyAlarmDurationMinutes));
        Assert.Equal(2, db.AuditLogs.Count(l => l.EntityType == EmergencyAlarmService.SettingAuditType));
    }

    [Fact]
    public async Task SaveDefault_NonAdmins_AreRefusedEvenWithLeadership()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SaveDefaultMinutesAsync(60, Leader()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SaveDefaultMinutesAsync(60, Junior()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SaveDefaultMinutesAsync(60, Partner()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SaveDefaultMinutesAsync(60, Supervision()));

        Assert.Equal(30, await svc.GetDefaultMinutesAsync());
        using var db = ctx.NewContext();
        Assert.Empty(db.AuditLogs.Where(l => l.EntityType == EmergencyAlarmService.SettingAuditType));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(121)]
    public async Task SaveDefault_OutsideTheLimits_IsRefused(int minutes)
    {
        using var ctx = new SqliteTestContext();
        var (svc, _, _) = Build(ctx);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SaveDefaultMinutesAsync(minutes, Admin()));

        Assert.Contains("zwischen 1 und 120 Minuten", ex.Message);
        Assert.Equal(30, await svc.GetDefaultMinutesAsync());
    }

    [Fact]
    public async Task Trigger_NotificationFailure_KeepsAlarm()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, notifications, reports) = Build(ctx);
        notifications.NotifyManyAsync(default!, default, default!, default, default, default)
            .ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("down")));

        var id = await svc.TriggerAsync(Input(), Leader());

        Assert.Equal(2, Rows(ctx, id).Count);
        Assert.Equal(new[] { id }, reports);
    }

    [Fact]
    public async Task Recipients_SameAgentTwice_RejectedByDatabase()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input(), Leader());

        using var db = ctx.NewContext();
        db.EmergencyAlarmRecipients.Add(new EmergencyAlarmRecipient { AlarmId = id, AgentId = "a1" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    // ---------- respond ----------

    [Fact]
    public async Task Respond_Recipient_CanChangeAnswer()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, reports) = Build(ctx);
        var id = await svc.TriggerAsync(Input(), Leader());

        await svc.RespondAsync(id, EmergencyAlarmAnswer.NotComing, Junior("a1"));
        Assert.Equal(EmergencyAlarmAnswer.NotComing, Rows(ctx, id).Single(r => r.AgentId == "a1").Answer);

        await svc.RespondAsync(id, EmergencyAlarmAnswer.Coming, Junior("a1"));
        var row = Rows(ctx, id).Single(r => r.AgentId == "a1");
        Assert.Equal(EmergencyAlarmAnswer.Coming, row.Answer);
        Assert.NotNull(row.AnsweredAt);
        Assert.Equal(new[] { id, id, id }, reports);

        var detail = await svc.GetDetailAsync(id, Junior("a1"));
        Assert.NotNull(detail);
        Assert.True(detail.MayAnswer);
        Assert.Equal(EmergencyAlarmAnswer.Coming, detail.MyAnswer);
        Assert.Equal(2, detail.Summary.Coming);
        Assert.Equal(0, detail.Summary.Open);
    }

    [Fact]
    public async Task Respond_NonRecipient_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("cid1"), Agent("hrt1", division: Division.Hrt));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input(Division.Id), Leader());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.RespondAsync(id, EmergencyAlarmAnswer.Coming, Junior("hrt1")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.RespondAsync(id, EmergencyAlarmAnswer.Coming, Partner()));
    }

    [Fact]
    public async Task Respond_AfterExpiryBeforeSweep_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input(), Leader());
        using (var db = ctx.NewContext())
        {
            var alarm = db.EmergencyAlarms.Single(a => a.Id == id);
            alarm.Expiry = DateTime.UtcNow.AddSeconds(-1);
            db.SaveChanges();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.RespondAsync(id, EmergencyAlarmAnswer.Coming, Junior("a1")));
        Assert.Null(Rows(ctx, id).Single(r => r.AgentId == "a1").Answer);
    }

    [Fact]
    public async Task Respond_TwoOpenAlarms_OnlyTheAnsweredChanges()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var first = await svc.TriggerAsync(Input(situation: "Erste Lage"), Leader());
        var second = await svc.TriggerAsync(Input(situation: "Zweite Lage"), Leader());

        Assert.Equal(2, (await svc.GetOpenForMeAsync(Junior("a1"))).Count);

        await svc.RespondAsync(first, EmergencyAlarmAnswer.Coming, Junior("a1"));

        Assert.Equal(EmergencyAlarmAnswer.Coming, Rows(ctx, first).Single(r => r.AgentId == "a1").Answer);
        Assert.Null(Rows(ctx, second).Single(r => r.AgentId == "a1").Answer);
        var open = Assert.Single(await svc.GetOpenForMeAsync(Junior("a1")));
        Assert.Equal(second, open.Id);
        // the triggerer already answered both
        Assert.Empty(await svc.GetOpenForMeAsync(Leader()));
    }

    // ---------- re-ping ----------

    [Fact]
    public async Task Reping_OnlyOpenRecipients_Once()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"), Agent("a2"), Agent("a3"));
        var (svc, notifications, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input(), Leader());
        await svc.RespondAsync(id, EmergencyAlarmAnswer.Coming, Junior("a1"));
        await svc.RespondAsync(id, EmergencyAlarmAnswer.NotComing, Junior("a2"));
        Assert.True((await svc.GetDetailAsync(id, Leader()))!.MayReping);
        notifications.ClearReceivedCalls();

        await svc.RepingAsync(id, Leader());

        await notifications.Received(1).NotifyManyAsync(
            Arg.Is<IReadOnlyCollection<string>>(ids => Same(ids, "a3")), NotificationType.EmergencyAlarm,
            "Einsatzalarm (erneut): Geiselnahme · Maze Bank", $"/einsatzalarme/{id}", "lead", Arg.Any<CancellationToken>());
        Assert.NotNull(Stored(ctx, id).RepingedAt);
        Assert.False((await svc.GetDetailAsync(id, Leader()))!.MayReping);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.RepingAsync(id, Leader()));
    }

    [Fact]
    public async Task Reping_NotTriggerer_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("sc2", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input(), Leader());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.RepingAsync(id, Junior("a1")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.RepingAsync(id, Leader("sc2")));
        Assert.Null(Stored(ctx, id).RepingedAt);
    }

    // ---------- end ----------

    [Fact]
    public async Task End_TriggererOrLeadership_SecondEndIsNoop()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("junior"), Agent("a1"), Agent("sc", Rank.SectionChief));
        var (svc, _, reports) = Build(ctx);
        var byLeadership = await svc.TriggerAsync(Input(reason: "Eile"), Junior());
        var byTriggerer = await svc.TriggerAsync(Input(reason: "Eile"), Junior());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.EndAsync(byLeadership, Junior("a1")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.EndAsync(byLeadership, Supervision()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.EndAsync(byLeadership, Partner()));

        await svc.EndAsync(byLeadership, Leader("sc"));
        var ended = Stored(ctx, byLeadership);
        Assert.NotNull(ended.EndedAt);
        Assert.Equal("sc", ended.EndedById);

        reports.Clear();
        await svc.EndAsync(byLeadership, Junior());
        Assert.Equal("sc", Stored(ctx, byLeadership).EndedById);
        Assert.Empty(reports);

        await svc.EndAsync(byTriggerer, Junior());
        Assert.Equal("junior", Stored(ctx, byTriggerer).EndedById);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.RespondAsync(byLeadership, EmergencyAlarmAnswer.Coming, Junior("a1")));
        var detail = (await svc.GetDetailAsync(byLeadership, Junior()))!;
        Assert.False(detail.Summary.IsOpen);
        Assert.False(detail.MayAnswer);
        Assert.False(detail.MayEnd);
        Assert.True(detail.MayConvert);
        Assert.False((await svc.GetDetailAsync(byLeadership, Junior("a1")))!.MayConvert);
    }

    // ---------- read ----------

    [Fact]
    public async Task GetList_Partner_Empty()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"), Agent("a2"));
        var (svc, _, _) = Build(ctx);
        var older = await svc.TriggerAsync(Input(situation: "Alt"), Leader());
        var newer = await svc.TriggerAsync(Input(Division.Id, situation: "Neu"), Leader());
        await svc.RespondAsync(newer, EmergencyAlarmAnswer.NotComing, Junior("a1"));

        Assert.Empty(await svc.GetListAsync(Partner()));
        Assert.Null(await svc.GetDetailAsync(newer, Partner()));
        Assert.Empty(await svc.GetOpenForMeAsync(Partner()));

        var list = await svc.GetListAsync(Junior("a2"));
        Assert.Equal(new[] { newer, older }, list.Select(s => s.Id).ToArray());
        var top = list[0];
        Assert.Equal("Neu", top.Situation);
        Assert.Equal(Division.Id, top.Target);
        Assert.Equal("Codename-lead", top.TriggeredByName);
        Assert.True(top.IsOpen);
        Assert.Equal((1, 1, 1), (top.Coming, top.NotComing, top.Open));
    }

    [Fact]
    public async Task GetDetail_Supervision_ReadsButMayNotAnswer()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input(), Leader());

        var detail = await svc.GetDetailAsync(id, Supervision());

        Assert.NotNull(detail);
        Assert.Equal("Maze Bank", detail.Location);
        Assert.False(detail.MayAnswer);
        Assert.Null(detail.MyAnswer);
        Assert.False(detail.MayReping);
        Assert.False(detail.MayEnd);
        Assert.False(detail.MayConvert);
        Assert.Equal(2, detail.Rows.Count);
        Assert.Equal("Codename-lead", detail.Rows[0].Codename);
        Assert.Equal(EmergencyAlarmAnswer.Coming, detail.Rows[0].Answer);
        Assert.Single(await svc.GetListAsync(Supervision()));
        Assert.Empty(await svc.GetOpenForMeAsync(Supervision()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.RespondAsync(id, EmergencyAlarmAnswer.Coming, Supervision()));
    }

    [Fact]
    public async Task GetDetail_Triggerer_MayRepingAndEnd()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input(), Leader());

        var detail = (await svc.GetDetailAsync(id, Leader()))!;

        Assert.True(detail.MayReping);
        Assert.True(detail.MayEnd);
        Assert.False(detail.MayConvert);
        Assert.True(detail.MayAnswer);
        Assert.Equal(EmergencyAlarmAnswer.Coming, detail.MyAnswer);
        Assert.Equal(detail.Summary.TriggeredAt + TimeSpan.FromMinutes(EmergencyAlarmRules.DefaultMinutes), detail.Expiry);
        Assert.Null(await svc.GetDetailAsync("missing", Leader()));
    }

    [Fact]
    public async Task GetDetail_RowsComingThenNotComingThenOpen()
    {
        using var ctx = new SqliteTestContext();
        // names sort against the wanted order
        Agents(ctx, Agent("zz", Rank.SectionChief), Agent("aa"), Agent("bb"), Agent("cc"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input(), Leader("zz"));
        await svc.RespondAsync(id, EmergencyAlarmAnswer.NotComing, Junior("aa"));
        await svc.RespondAsync(id, EmergencyAlarmAnswer.Coming, Junior("cc"));

        var rows = (await svc.GetDetailAsync(id, Leader("zz")))!.Rows;

        Assert.Equal(new[] { "cc", "zz", "aa", "bb" }, rows.Select(r => r.AgentId).ToArray());
        Assert.Equal(new EmergencyAlarmAnswer?[]
        {
            EmergencyAlarmAnswer.Coming, EmergencyAlarmAnswer.Coming, EmergencyAlarmAnswer.NotComing, null,
        }, rows.Select(r => r.Answer).ToArray());
    }

    // ---------- best effort and once ----------

    [Fact]
    public async Task Trigger_RecipientNotificationFails_LeadershipStillAlerted()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("junior"), Agent("a1"), Agent("sc", Rank.SectionChief));
        var (svc, notifications, _) = Build(ctx);
        notifications.NotifyManyAsync(Arg.Any<IReadOnlyCollection<string>>(), NotificationType.EmergencyAlarm,
                Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("down")));

        var id = await svc.TriggerAsync(Input(reason: "Eile"), Junior());

        await notifications.Received(1).NotifyManyAsync(
            Arg.Is<IReadOnlyCollection<string>>(ids => Same(ids, "sc")), NotificationType.EmergencyAlarmByAgent,
            Arg.Any<string>(), $"/einsatzalarme/{id}", "junior", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reping_WritesAuditRow()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input(), Leader());

        await svc.RepingAsync(id, Leader());

        using var db = ctx.NewContext();
        var row = Assert.Single(db.AuditLogs.AsNoTracking().Where(l => l.EntityType == nameof(EmergencyAlarm)));
        Assert.Equal(id, row.EntityId);
        Assert.Equal(AuditAction.Modified, row.Action);
        Assert.Equal("lead", row.AgentId);
        Assert.Contains("Nachgepingt", row.ChangesJson);
    }

    // ---------- convert / attach ----------

    [Fact]
    public async Task Convert_CreatesRunningOperationWithComingAgents()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"), Agent("a2"), Agent("a3"));
        var (svc, _, reports) = Build(ctx);
        var id = await EndedAlarmAsync(svc, Leader(), Input(),
            ("a1", EmergencyAlarmAnswer.Coming), ("a2", EmergencyAlarmAnswer.NotComing));
        reports.Clear();

        var operationId = await svc.ConvertToOperationAsync(id, Leader());

        var operation = StoredOperation(ctx, operationId);
        var alarm = Stored(ctx, id);
        Assert.Equal(OperationStatus.Running, operation.Status);
        Assert.Equal("Geiselnahme", operation.Title);
        Assert.Equal("Maze Bank", operation.Location);
        Assert.Equal(alarm.TriggeredAt, operation.Start);
        Assert.True(Same(operation.Agents.Select(a => a.AgentId).ToList(), "lead", "a1"));
        Assert.True(operation.Agents.Single(a => a.AgentId == "lead").IsInvestigationLead);
        Assert.False(operation.Agents.Single(a => a.AgentId == "a1").IsInvestigationLead);
        Assert.Equal(operationId, alarm.OperationId);
        Assert.Equal(new[] { id }, reports);
        var detail = (await svc.GetDetailAsync(id, Leader()))!;
        Assert.False(detail.MayConvert);
        Assert.Equal(operationId, detail.Summary.OperationId);
    }

    [Fact]
    public async Task Convert_WhileOpen_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input(), Leader());
        var existing = (await Operations(ctx).CreateAsync(new OperationInput { Title = "Bestand" }, Leader())).Id;

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ConvertToOperationAsync(id, Leader()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.AttachToOperationAsync(id, existing, Leader()));

        Assert.Equal(1, OperationCount(ctx));
        Assert.Null(Stored(ctx, id).OperationId);
    }

    [Fact]
    public async Task Convert_Twice_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await EndedAlarmAsync(svc, Leader(), Input(), ("a1", EmergencyAlarmAnswer.Coming));
        var first = await svc.ConvertToOperationAsync(id, Leader());
        var existing = (await Operations(ctx).CreateAsync(new OperationInput { Title = "Bestand" }, Leader())).Id;

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ConvertToOperationAsync(id, Leader()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.AttachToOperationAsync(id, existing, Leader()));

        Assert.Equal(2, OperationCount(ctx));
        Assert.Equal(first, Stored(ctx, id).OperationId);
        Assert.Single(StoredOperation(ctx, existing).Agents);
    }

    [Fact]
    public async Task Convert_SkipsAgentsNoLongerSelectable()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"), Agent("gone"), Agent("partner"));
        var (svc, _, _) = Build(ctx);
        var id = await EndedAlarmAsync(svc, Leader(), Input(), ("a1", EmergencyAlarmAnswer.Coming),
            ("gone", EmergencyAlarmAnswer.Coming), ("partner", EmergencyAlarmAnswer.Coming));
        using (var db = ctx.NewContext())
        {
            db.Users.Single(u => u.Id == "gone").Status = AgentStatus.Terminated;
            db.Users.Single(u => u.Id == "partner").PartnerAgency = PartnerAgency.LSPD;
            db.SaveChanges();
        }

        var operationId = await svc.ConvertToOperationAsync(id, Leader());

        Assert.True(Same(StoredOperation(ctx, operationId).Agents.Select(a => a.AgentId).ToList(), "lead", "a1"));
        Assert.Equal(operationId, Stored(ctx, id).OperationId);
    }

    [Fact]
    public async Task Convert_NoComing_StillCreates()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var situation = new string('x', EmergencyAlarmRules.MaxSituation);
        var id = await EndedAlarmAsync(svc, Leader(), Input(situation: situation, location: null),
            ("a1", EmergencyAlarmAnswer.NotComing));

        var operationId = await svc.ConvertToOperationAsync(id, Leader());

        var operation = StoredOperation(ctx, operationId);
        Assert.Equal("lead", Assert.Single(operation.Agents).AgentId);
        Assert.Equal(EmergencyAlarmService.MaxOperationTitle, operation.Title.Length);
        Assert.Null(operation.Location);
    }

    [Fact]
    public async Task Convert_NotTriggererOrLeadership_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("junior"), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await EndedAlarmAsync(svc, Junior(), Input(reason: "Eile"), ("a1", EmergencyAlarmAnswer.Coming));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.ConvertToOperationAsync(id, Junior("a1")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.ConvertToOperationAsync(id, Supervision()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.ConvertToOperationAsync(id, Partner()));

        Assert.Equal(0, OperationCount(ctx));
        // the triggerer may, even below leadership
        var operationId = await svc.ConvertToOperationAsync(id, Junior());
        Assert.True(Same(StoredOperation(ctx, operationId).Agents.Select(a => a.AgentId).ToList(), "junior", "a1"));
    }

    [Fact]
    public async Task Attach_SkipsAlreadyAllocated()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"), Agent("a2"), Agent("a3"));
        var (svc, _, reports) = Build(ctx);
        var operations = Operations(ctx);
        var existing = (await operations.CreateAsync(new OperationInput { Title = "Bestand" }, Leader())).Id;
        await operations.AgentAllocateAsync(existing, "a1", false, Leader());
        var id = await EndedAlarmAsync(svc, Leader(), Input(), ("a1", EmergencyAlarmAnswer.Coming),
            ("a2", EmergencyAlarmAnswer.Coming), ("a3", EmergencyAlarmAnswer.NotComing));
        reports.Clear();

        await svc.AttachToOperationAsync(id, existing, Leader());

        var operation = StoredOperation(ctx, existing);
        Assert.True(Same(operation.Agents.Select(a => a.AgentId).ToList(), "lead", "a1", "a2"));
        Assert.True(operation.Agents.Single(a => a.AgentId == "lead").IsInvestigationLead);
        Assert.Equal(existing, Stored(ctx, id).OperationId);
        Assert.Equal(new[] { id }, reports);
    }

    [Fact]
    public async Task Attach_NotLeadOrLeadership_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("junior"), Agent("a1"), Agent("sc", Rank.SectionChief));
        var (svc, _, _) = Build(ctx);
        var operations = Operations(ctx);
        var foreign = (await operations.CreateAsync(new OperationInput { Title = "Fremd" }, Leader("sc"))).Id;
        var own = (await operations.CreateAsync(new OperationInput { Title = "Eigen" }, Junior())).Id;
        var id = await EndedAlarmAsync(svc, Junior(), Input(reason: "Eile"), ("a1", EmergencyAlarmAnswer.Coming));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.AttachToOperationAsync(id, foreign, Junior()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.AttachToOperationAsync(id, own, Junior("a1")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.AttachToOperationAsync(id, "missing", Junior()));

        Assert.Equal("sc", Assert.Single(StoredOperation(ctx, foreign).Agents).AgentId);
        Assert.Null(Stored(ctx, id).OperationId);
        // as investigation lead of the target it works
        await svc.AttachToOperationAsync(id, own, Junior());
        Assert.True(Same(StoredOperation(ctx, own).Agents.Select(a => a.AgentId).ToList(), "junior", "a1"));
        Assert.Equal(own, Stored(ctx, id).OperationId);
    }

    // ---------- ping and classified ----------

    private static PingInput Ping(DateTime scheduledUtc, Division? target = null, bool classified = false)
        => new("Übung am Flughafen", "LSIA", target, scheduledUtc, classified);

    [Fact]
    public async Task Ping_Leader_StoresDateAndTakesAnswersUntilThen()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, notifications, _) = Build(ctx);
        var when = DateTime.UtcNow.AddDays(2);

        var id = await svc.PingAsync(Ping(when), Leader());

        var ping = Stored(ctx, id);
        Assert.Equal(EmergencyAlarmKind.Ping, ping.Kind);
        Assert.Equal(when, ping.ScheduledAt!.Value, TimeSpan.FromSeconds(1));
        Assert.Equal(when, ping.Expiry, TimeSpan.FromSeconds(1));
        Assert.True(Same(Rows(ctx, id).Select(r => r.AgentId).ToList(), "lead", "a1"));
        await notifications.Received(1).NotifyManyAsync(
            Arg.Is<IReadOnlyCollection<string>>(ids => Same(ids, "a1")), NotificationType.EmergencyAlarm,
            Arg.Is<string>(t => t.StartsWith("Ping für ", StringComparison.Ordinal) && t.Contains("Übung am Flughafen")),
            $"/einsatzalarme/{id}", "lead", Arg.Any<CancellationToken>());
        var summary = Assert.Single(await svc.GetListAsync(Junior("a1")));
        Assert.Equal(EmergencyAlarmKind.Ping, summary.Kind);
    }

    [Fact]
    public async Task Ping_BelowLeadership_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("junior"));
        var (svc, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.PingAsync(Ping(DateTime.UtcNow.AddDays(1)), Junior()));

        using var db = ctx.NewContext();
        Assert.Empty(db.EmergencyAlarms);
    }

    [Fact]
    public async Task Ping_PastOrTooFarAhead_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief));
        var (svc, _, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.PingAsync(Ping(DateTime.UtcNow.AddHours(-1)), Leader()));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.PingAsync(Ping(DateTime.UtcNow.AddDays(EmergencyAlarmRules.MaxPingDays + 1)), Leader()));
    }

    [Fact]
    public async Task Ping_NeverBecomesAnOperation()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.PingAsync(Ping(DateTime.UtcNow.AddDays(1)), Leader());
        await svc.EndAsync(id, Leader());

        Assert.False((await svc.GetDetailAsync(id, Leader()))!.MayConvert);
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ConvertToOperationAsync(id, Leader()));
        Assert.Equal(0, OperationCount(ctx));
    }

    [Fact]
    public async Task Trigger_Classified_ReachesHrtAndLeadershipOnly()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("hrt1", division: Division.Hrt), Agent("cid1"),
            Agent("ad", Rank.AssistantDirector), Agent("admin", configure: a => a.IsAdmin = true));
        var (svc, _, _) = Build(ctx);

        var id = await svc.TriggerAsync(Input(Division.Id) with { IsClassified = true }, Leader());

        Assert.True(Same(Rows(ctx, id).Select(r => r.AgentId).ToList(), "lead", "hrt1", "ad", "admin"));
        var alarm = Stored(ctx, id);
        Assert.True(alarm.IsClassified);
        Assert.Equal(Division.Hrt, alarm.Target);
    }

    [Fact]
    public async Task Trigger_Classified_OutsideHrtBelowLeadership_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("junior"));
        var (svc, _, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.TriggerAsync(Input(reason: "Schüsse") with { IsClassified = true }, Junior()));
    }

    [Fact]
    public async Task Classified_HiddenFromAgentsOutsideTheList()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("hrt1", division: Division.Hrt), Agent("cid1"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input() with { IsClassified = true }, Leader());

        Assert.Empty(await svc.GetListAsync(Junior("cid1")));
        Assert.Null(await svc.GetDetailAsync(id, Junior("cid1")));
        Assert.Single(await svc.GetListAsync(Junior("hrt1")));
        Assert.NotNull(await svc.GetDetailAsync(id, Supervision()));
    }

    [Fact]
    public async Task Convert_Classified_OperationIsClassified()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("board", Rank.AssistantDirector),
            Agent("hrt1", division: Division.Hrt), Agent("hrt2", division: Division.Hrt));
        var (svc, _, _) = Build(ctx);
        var byLeadership = await EndedAlarmAsync(svc, Leader(), Input() with { IsClassified = true },
            ("hrt1", EmergencyAlarmAnswer.Coming));
        var byOperator = await EndedAlarmAsync(svc, Operator("hrt1"), Input(reason: "Eile") with { IsClassified = true },
            ("hrt2", EmergencyAlarmAnswer.Coming));

        Assert.True((await svc.GetDetailAsync(byLeadership, As("board", Rank.AssistantDirector)))!.MayCreateOperation);
        Assert.True((await svc.GetDetailAsync(byOperator, Operator("hrt1")))!.MayCreateOperation);
        var fromBoard = await svc.ConvertToOperationAsync(byLeadership, As("board", Rank.AssistantDirector));
        var fromOperator = await svc.ConvertToOperationAsync(byOperator, Operator("hrt1"));

        Assert.Equal(DocumentClassification.Tru, StoredOperation(ctx, fromBoard).SecrecyLevel);
        Assert.Equal(DocumentClassification.Tru, StoredOperation(ctx, fromOperator).SecrecyLevel);
    }

    [Fact]
    public async Task Convert_Classified_WithoutTheRightToAssignRap_StoresNothing()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("hrt1", division: Division.Hrt));
        var (svc, _, _) = Build(ctx);
        var id = await EndedAlarmAsync(svc, Leader(), Input() with { IsClassified = true },
            ("hrt1", EmergencyAlarmAnswer.Coming));
        var open = await EndedAlarmAsync(svc, Leader(), Input());

        var refused = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.ConvertToOperationAsync(id, Leader()));

        Assert.Contains("RAP-Freigabe", refused.Message);
        Assert.Equal(0, OperationCount(ctx));
        Assert.Null(Stored(ctx, id).OperationId);
        // leadership may attach
        var detail = (await svc.GetDetailAsync(id, Leader()))!;
        Assert.True(detail.MayConvert);
        Assert.False(detail.MayCreateOperation);
        // no program needed
        Assert.True((await svc.GetDetailAsync(open, Leader()))!.MayCreateOperation);
        await svc.ConvertToOperationAsync(open, Leader());
        Assert.Equal(1, OperationCount(ctx));
    }

    // ---------- races ----------

    [Fact]
    public async Task Convert_LinkedByOtherTabMeanwhile_DropsDuplicateAndThrows()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, race) = BuildRacing(ctx);
        var id = await EndedAlarmAsync(svc, Leader(), Input(), ("a1", EmergencyAlarmAnswer.Coming));
        var winner = (await Operations(ctx).CreateAsync(new OperationInput { Title = "Erster Tab" }, Leader())).Id;
        race.Arm(() =>
        {
            using var other = ctx.NewContext();
            other.EmergencyAlarms.Where(a => a.Id == id).ExecuteUpdate(s => s.SetProperty(a => a.OperationId, winner));
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ConvertToOperationAsync(id, Leader()));

        Assert.Contains("schon zu einer Operation", ex.Message);
        Assert.Equal(1, OperationCount(ctx));
        Assert.Equal(winner, Stored(ctx, id).OperationId);
        Assert.Single(StoredOperation(ctx, winner).Agents);
    }

    [Fact]
    public async Task Attach_LinkedByOtherTabMeanwhile_AllocatesNobody()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, race) = BuildRacing(ctx);
        var id = await EndedAlarmAsync(svc, Leader(), Input(), ("a1", EmergencyAlarmAnswer.Coming));
        var operations = Operations(ctx);
        var winner = (await operations.CreateAsync(new OperationInput { Title = "Erster Tab" }, Leader())).Id;
        var target = (await operations.CreateAsync(new OperationInput { Title = "Zweiter Tab" }, Leader())).Id;
        race.Arm(() =>
        {
            using var other = ctx.NewContext();
            other.EmergencyAlarms.Where(a => a.Id == id).ExecuteUpdate(s => s.SetProperty(a => a.OperationId, winner));
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.AttachToOperationAsync(id, target, Leader()));

        Assert.Equal(winner, Stored(ctx, id).OperationId);
        Assert.Equal("lead", Assert.Single(StoredOperation(ctx, target).Agents).AgentId);
    }

    [Fact]
    public async Task Convert_OneAllocationFails_OthersStillAllocated()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"), Agent("a2"), Agent("a3"));
        var real = Operations(ctx);
        var operations = Substitute.For<IOperationService>();
        operations.CreateAsync(Arg.Any<OperationInput>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(ci => real.CreateAsync(ci.ArgAt<OperationInput>(0), ci.ArgAt<ClaimsPrincipal>(1), ci.ArgAt<CancellationToken>(2)));
        operations.AgentAllocateAsync(default!, default!, default, default!, default)
            .ReturnsForAnyArgs(ci => ci.ArgAt<string>(1) == "a2"
                ? Task.FromException(new InvalidOperationException("veraltet"))
                : real.AgentAllocateAsync(ci.ArgAt<string>(0), ci.ArgAt<string>(1), ci.ArgAt<bool>(2),
                    ci.ArgAt<ClaimsPrincipal>(3), ci.ArgAt<CancellationToken>(4)));
        var (svc, _, _) = Build(ctx, operations: operations);
        var id = await EndedAlarmAsync(svc, Leader(), Input(), ("a1", EmergencyAlarmAnswer.Coming),
            ("a2", EmergencyAlarmAnswer.Coming), ("a3", EmergencyAlarmAnswer.Coming));

        var operationId = await svc.ConvertToOperationAsync(id, Leader());

        Assert.True(Same(StoredOperation(ctx, operationId).Agents.Select(a => a.AgentId).ToList(), "lead", "a1", "a3"));
        Assert.Equal(operationId, Stored(ctx, id).OperationId);
    }

    [Fact]
    public async Task Convert_MultiLineSituation_TitleOnOneLine()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief));
        var (svc, _, _) = Build(ctx);
        var id = await EndedAlarmAsync(svc, Leader(), Input(situation: "Geiselnahme\r\nMaze Bank\nzwei Täter"));

        var operationId = await svc.ConvertToOperationAsync(id, Leader());

        Assert.Equal("Geiselnahme Maze Bank zwei Täter", StoredOperation(ctx, operationId).Title);
    }

    [Fact]
    public async Task Reping_EndedBetweenLoadAndClaim_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, race) = BuildRacing(ctx);
        var id = await svc.TriggerAsync(Input(), Leader());
        race.Arm(() =>
        {
            using var other = ctx.NewContext();
            other.EmergencyAlarms.Where(a => a.Id == id).ExecuteUpdate(s => s.SetProperty(a => a.EndedAt, DateTime.UtcNow));
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.RepingAsync(id, Leader()));

        Assert.Null(Stored(ctx, id).RepingedAt);
    }

    [Fact]
    public async Task Reping_AfterEnd_Throws()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, _, _) = Build(ctx);
        var id = await svc.TriggerAsync(Input(), Leader());
        await svc.EndAsync(id, Leader());

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.RepingAsync(id, Leader()));

        Assert.Null(Stored(ctx, id).RepingedAt);
    }

    // ---------- change events ----------

    private static (EmergencyAlarmService Service, List<string> Modified, List<EmergencyAlarmChange> Changes) BuildWatched(
        SqliteTestContext ctx)
    {
        var broadcaster = new EmergencyAlarmBroadcaster();
        var modified = new List<string>();
        var changes = new List<EmergencyAlarmChange>();
        broadcaster.Modified += modified.Add;
        broadcaster.Changed += changes.Add;
        return (new EmergencyAlarmService(ctx.Factory, broadcaster, Substitute.For<INotificationService>(), Operations(ctx)),
            modified, changes);
    }

    [Fact]
    public async Task Service_reports_kind_and_recipients_for_ping_reping_end()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"), Agent("a2"), Agent("a3"));
        var (svc, _, changes) = BuildWatched(ctx);

        var id = await svc.TriggerAsync(Input(), Leader());
        var triggered = Assert.Single(changes);
        Assert.Equal(EmergencyAlarmChangeKind.Triggered, triggered.Kind);
        Assert.Equal(id, triggered.AlarmId);
        Assert.Equal("lead", triggered.ActorId);
        Assert.True(Same(triggered.RecipientIds!, "lead", "a1", "a2", "a3"));

        var pingId = await svc.PingAsync(Ping(DateTime.UtcNow.AddDays(1)), Leader());
        var ping = changes[^1];
        Assert.Equal(EmergencyAlarmChangeKind.Triggered, ping.Kind);
        Assert.Equal(pingId, ping.AlarmId);
        Assert.True(Same(ping.RecipientIds!, "lead", "a1", "a2", "a3"));

        await svc.RespondAsync(id, EmergencyAlarmAnswer.Coming, Junior("a1"));
        var answered = changes[^1];
        Assert.Equal(EmergencyAlarmChangeKind.Answered, answered.Kind);
        Assert.Equal("a1", answered.ActorId);

        await svc.RepingAsync(id, Leader());
        var reping = changes[^1];
        Assert.Equal(EmergencyAlarmChangeKind.Reping, reping.Kind);
        Assert.Equal("lead", reping.ActorId);
        Assert.True(Same(reping.RecipientIds!, "a2", "a3"));

        await svc.EndAsync(id, Leader());
        var ended = changes[^1];
        Assert.Equal(EmergencyAlarmChangeKind.Ended, ended.Kind);
        Assert.Equal(id, ended.AlarmId);
        Assert.Equal("lead", ended.ActorId);

        await svc.ConvertToOperationAsync(id, Leader());
        var converted = changes[^1];
        Assert.Equal(EmergencyAlarmChangeKind.Converted, converted.Kind);
        Assert.Equal(id, converted.AlarmId);
        Assert.Equal("lead", converted.ActorId);
        Assert.Equal(6, changes.Count);
    }

    [Fact]
    public async Task Attach_reports_converted()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"));
        var (svc, modified, changes) = BuildWatched(ctx);
        var id = await EndedAlarmAsync(svc, Leader(), Input(), ("a1", EmergencyAlarmAnswer.Coming));
        var existing = (await Operations(ctx).CreateAsync(new OperationInput { Title = "Bestand" }, Leader())).Id;
        modified.Clear();
        changes.Clear();

        await svc.AttachToOperationAsync(id, existing, Leader());

        var change = Assert.Single(changes);
        Assert.Equal(EmergencyAlarmChangeKind.Converted, change.Kind);
        Assert.Equal(id, change.AlarmId);
        Assert.Equal("lead", change.ActorId);
        Assert.Equal([id], modified);
    }

    [Fact]
    public async Task Modified_still_fires_for_every_change()
    {
        using var ctx = new SqliteTestContext();
        Agents(ctx, Agent("lead", Rank.SectionChief), Agent("a1"), Agent("a2"));
        var (svc, modified, changes) = BuildWatched(ctx);

        var id = await svc.TriggerAsync(Input(), Leader());
        Assert.Equal([id], modified);
        await svc.RespondAsync(id, EmergencyAlarmAnswer.Coming, Junior("a1"));
        Assert.Equal([id, id], modified);
        await svc.RepingAsync(id, Leader());
        Assert.Equal([id, id, id], modified);
        await svc.EndAsync(id, Leader());
        Assert.Equal([id, id, id, id], modified);
        await svc.ConvertToOperationAsync(id, Leader());
        Assert.Equal([id, id, id, id, id], modified);
        Assert.Equal(modified.Count, changes.Count);

        var broadcaster = new EmergencyAlarmBroadcaster();
        var seen = new List<string>();
        broadcaster.Modified += seen.Add;
        broadcaster.Report("legacy");
        Assert.Equal(["legacy"], seen);
    }

    // one concurrent write before the next alarm update
    private sealed class BeforeAlarmUpdate : DbCommandInterceptor
    {
        private Action? _pending;

        public void Arm(Action concurrent) => _pending = concurrent;

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)
                && command.CommandText.Contains("Einsatzalarme", StringComparison.Ordinal)
                && Interlocked.Exchange(ref _pending, null) is { } run)
            {
                run();
            }
            return ValueTask.FromResult(result);
        }
    }
}

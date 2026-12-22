using System.Reflection;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using MySqlConnector;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>Setting a clearance level and the SAP list of a record, through the save of a person file.</summary>
public sealed class SapGrantServiceTests : IDisposable
{
    private const string Id = "p1";

    private readonly SqliteTestContext _ctx = new();

    public SapGrantServiceTests()
    {
        using var db = _ctx.NewContext();
        db.Users.AddRange(
            Seed.Agent("ad", Rank.AssistantDirector),
            Seed.Agent("dsc", Rank.DeputySectionChief),
            Seed.Agent("ssa", Rank.SeniorSpecialAgent),
            Seed.Agent("a1", Rank.SpecialAgent),
            Seed.Agent("a2", Rank.SpecialAgent),
            Seed.Agent("blocked", Rank.SpecialAgent, AgentStatus.Blocked),
            Seed.Agent("tl", Rank.Director, configure: a => a.IsTeamLead = true));
        db.SaveChanges();
    }

    public void Dispose() => _ctx.Dispose();

    private static ClaimsPrincipal Actor(string id, Rank rank)
        => ClaimsPrincipalBuilder.Agent(id).WithRank(rank).WithCodename($"Codename-{id}");

    private static ClaimsPrincipal Board() => Actor("ad", Rank.AssistantDirector);

    // below the Board
    private static ClaimsPrincipal Dsc() => Actor("dsc", Rank.DeputySectionChief);

    private static ClaimsPrincipal A1() => Actor("a1", Rank.SpecialAgent);

    private SapGrantService Grants() => new(_ctx.Factory);

    private PersonService People(IDbContextFactory<AppDbContext>? factory = null)
    {
        var db = factory ?? _ctx.Factory;
        var threat = Substitute.For<IThreatScoreService>();
        var caseNo = Substitute.For<ICaseNumberService>();
        caseNo.NextAsync(Arg.Any<AppDbContext>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("FIB-P-2026-9001");
        return new PersonService(db, Substitute.For<IFileStorageService>(), Substitute.For<IProfileSuggestionService>(),
            caseNo, threat, Substitute.For<INotificationService>(), Substitute.For<IPublicWantedService>(),
            Substitute.For<IRecencyService>(), new InlineThreatScoreQueue(threat), new SapGrantService(db));
    }

    private void SeedPerson(DocumentClassification level, params string[] sapList)
    {
        using var db = _ctx.NewContext();
        db.People.Add(Seed.Person(Id, "Max", p => p.SecrecyLevel = level));
        db.SapGrants.AddRange(sapList.Select(a => new SapGrant { EntityType = nameof(Person), EntityId = Id, AgentId = a }));
        db.SaveChanges();
    }

    private Task SaveAsync(DocumentClassification level, IReadOnlyList<string>? sapList, ClaimsPrincipal actor, string? reason = null)
        => People().RefreshAsync(Id,
            new PersonInput { Name = "Max", SecrecyLevel = level, SapAgentIds = sapList, SecrecyReason = reason }, actor);

    private DocumentClassification Level()
    {
        using var db = _ctx.NewContext();
        return db.People.Single(p => p.Id == Id).SecrecyLevel;
    }

    private string[] Listed(string recordId = Id)
    {
        using var db = _ctx.NewContext();
        return db.SapGrants.Where(g => g.EntityType == nameof(Person) && g.EntityId == recordId)
            .Select(g => g.AgentId).AsEnumerable().Order(StringComparer.Ordinal).ToArray();
    }

    private List<AuditLog> SapRows()
    {
        using var db = _ctx.NewContext();
        return db.AuditLogs.Where(a => a.EntityType == nameof(SapGrant)).ToList();
    }

    // ---------- the list of a SAP record ----------

    [Fact]
    public async Task Sap_list_may_not_become_empty()
    {
        SeedPerson(DocumentClassification.Sap, "a1");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => SaveAsync(DocumentClassification.Sap, [], Board()));

        Assert.Equal("Eine SAP-Akte braucht mindestens einen Agenten.", ex.Message);
        Assert.Equal(["a1"], Listed());
    }

    [Fact]
    public async Task Actor_is_added_to_new_sap_list()
    {
        SeedPerson(DocumentClassification.None);

        await SaveAsync(DocumentClassification.Sap, ["a1"], Dsc());

        Assert.Equal(DocumentClassification.Sap, Level());
        Assert.Equal(["a1", "dsc"], Listed());
        using var db = _ctx.NewContext();
        Assert.All(db.SapGrants.ToList(), g => Assert.Equal("dsc", g.GrantedById));
    }

    [Fact]
    public async Task New_sap_record_without_a_choice_lists_the_actor_alone()
    {
        SeedPerson(DocumentClassification.None);

        await SaveAsync(DocumentClassification.Sap, null, Dsc());

        Assert.Equal(["dsc"], Listed());
    }

    [Fact]
    public async Task Editing_an_existing_list_does_not_add_the_editor()
    {
        SeedPerson(DocumentClassification.Sap, "a1");

        await SaveAsync(DocumentClassification.Sap, ["a1", "a2"], Board());

        Assert.Equal(["a1", "a2"], Listed());
    }

    [Fact]
    public async Task Null_list_leaves_the_members_alone()
    {
        SeedPerson(DocumentClassification.Sap, "a1", "a2");

        await SaveAsync(DocumentClassification.Sap, null, A1());

        Assert.Equal(["a1", "a2"], Listed());
        Assert.Empty(SapRows());
    }

    [Theory]
    [InlineData("blocked")]
    [InlineData("tl")]
    [InlineData("ghost")]
    public async Task Unselectable_agent_is_refused(string agentId)
    {
        SeedPerson(DocumentClassification.None);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => SaveAsync(DocumentClassification.Sap, [agentId], Dsc()));

        // neither half saved
        Assert.Equal(DocumentClassification.None, Level());
        Assert.Empty(Listed());
    }

    [Fact]
    public async Task Leaving_sap_clears_the_list()
    {
        SeedPerson(DocumentClassification.Sap, "a1", "a2");

        await SaveAsync(DocumentClassification.Leadership, ["a1"], Board());

        Assert.Equal(DocumentClassification.Leadership, Level());
        Assert.Empty(Listed());
    }

    [Fact]
    public async Task Non_member_below_board_may_not_edit_the_list()
    {
        SeedPerson(DocumentClassification.Sap, "a1");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => SaveAsync(DocumentClassification.Sap, ["a1", "dsc"], Dsc()));

        // service refuses too
        await using (var db = _ctx.NewContext())
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Grants().SetInSaveAsync(
                db, nameof(Person), Id, DocumentClassification.Sap, ["a1", "dsc"], Dsc()));
        }
        Assert.Equal(["a1"], Listed());
    }

    [Fact]
    public async Task Listed_agent_below_leadership_edits_the_list_but_cannot_assign_sap()
    {
        SeedPerson(DocumentClassification.Sap, "a1");

        await SaveAsync(DocumentClassification.Sap, ["a1", "a2"], A1());

        Assert.Equal(["a1", "a2"], Listed());
    }

    // ---------- who may assign ----------

    [Fact]
    public async Task Dsc_may_set_sap_but_ssa_may_not()
    {
        SeedPerson(DocumentClassification.None);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => SaveAsync(DocumentClassification.Sap, ["ssa"], Actor("ssa", Rank.SeniorSpecialAgent)));
        Assert.Equal(DocumentClassification.None, Level());

        await SaveAsync(DocumentClassification.Sap, ["ssa"], Dsc());
        Assert.Equal(DocumentClassification.Sap, Level());
    }

    [Fact]
    public async Task Giu_member_may_assign_giu_but_not_ciu()
    {
        SeedPerson(DocumentClassification.None);
        ClaimsPrincipal giu = ClaimsPrincipalBuilder.Agent("a1").WithRank(Rank.SpecialAgent).WithDepartment(Department.Giu);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => SaveAsync(DocumentClassification.DepartmentCiu, null, giu));
        Assert.Equal(DocumentClassification.None, Level());

        await SaveAsync(DocumentClassification.DepartmentGiu, null, giu);
        Assert.Equal(DocumentClassification.DepartmentGiu, Level());
    }

    [Fact]
    public async Task Changing_away_from_rap_needs_reason()
    {
        SeedPerson(DocumentClassification.Tru);

        await Assert.ThrowsAsync<InvalidOperationException>(() => SaveAsync(DocumentClassification.None, null, Board()));
        Assert.Equal(DocumentClassification.Tru, Level());

        await SaveAsync(DocumentClassification.None, null, Board(), "Einsatz abgeschlossen");

        Assert.Equal(DocumentClassification.None, Level());
        using var db = _ctx.NewContext();
        Assert.Contains(db.AuditLogs.ToList(), a => a.EntityId == Id && a.Action == AuditAction.Justified);
    }

    [Fact]
    public async Task Seeing_the_new_level_is_not_enough_to_leave_a_hidden_one()
    {
        // RAP holder, EAP record
        SeedPerson(DocumentClassification.Leadership);
        ClaimsPrincipal rap = ClaimsPrincipalBuilder.Agent("a1").WithRank(Rank.SpecialAgent).AsTru();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => SaveAsync(DocumentClassification.Tru, null, rap, "Grund"));

        Assert.Equal(DocumentClassification.Leadership, Level());
    }

    // ---------- create ----------

    [Fact]
    public async Task Creating_a_sap_record_stores_level_and_list_together()
    {
        var created = await People().CreateAsync(
            new PersonInput { Name = "Neu", SecrecyLevel = DocumentClassification.Sap, SapAgentIds = ["a1"] }, Dsc());

        Assert.Equal(["a1", "dsc"], Listed(created.Id));
    }

    [Fact]
    public async Task Refused_list_leaves_no_record_behind()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => People().CreateAsync(
            new PersonInput { Name = "Neu", SecrecyLevel = DocumentClassification.Sap, SapAgentIds = ["ghost"] }, Dsc()));

        using var db = _ctx.NewContext();
        Assert.Empty(db.People.IgnoreQueryFilters().ToList());
        Assert.Empty(db.SapGrants.ToList());
    }

    // ---------- reading the list ----------

    [Fact]
    public async Task Members_are_shown_only_to_those_who_see_the_record()
    {
        SeedPerson(DocumentClassification.Sap, "a2", "a1");

        Assert.Empty(await Grants().GetAsync(nameof(Person), Id, Dsc()));
        Assert.Empty(await Grants().GetAsync(nameof(Person), "missing", Board()));

        var members = await Grants().GetAsync(nameof(Person), Id, A1());
        // by codename
        Assert.Equal(["a1", "a2"], members.Select(m => m.AgentId));
        Assert.Equal("Codename-a1", members[0].Codename);
        Assert.Equal(2, (await Grants().GetAsync(nameof(Person), Id, Board())).Count);
    }

    [Fact]
    public async Task A_member_who_left_stays_visible_as_such_and_supervision_never_appears()
    {
        SeedPerson(DocumentClassification.Sap, "a1", "blocked", "tl");

        var members = await Grants().GetAsync(nameof(Person), Id, Board());

        Assert.Equal([("a1", true), ("blocked", false)], members.Select(m => (m.AgentId, m.Selectable)));
    }

    // ---------- the list on its own ----------

    [Fact]
    public async Task A_listed_agent_changes_the_list_without_touching_the_record()
    {
        SeedPerson(DocumentClassification.Sap, "a1");

        await Grants().UpdateAsync(nameof(Person), Id, ["a1"], ["a1", "a2"], A1());

        Assert.Equal(["a1", "a2"], Listed());
        Assert.Equal(DocumentClassification.Sap, Level());
        Assert.Single(SapRows());
    }

    [Fact]
    public async Task A_change_made_meanwhile_survives()
    {
        // changed after loading
        SeedPerson(DocumentClassification.Sap, "a1", "ssa");

        await Grants().UpdateAsync(nameof(Person), Id, ["a1", "a2"], ["a1", "a2", "dsc"], Board());

        Assert.Equal(["a1", "dsc", "ssa"], Listed());
    }

    [Fact]
    public async Task Listed_agent_may_leave_the_list()
    {
        SeedPerson(DocumentClassification.Sap, "a1", "a2");

        await Grants().UpdateAsync(nameof(Person), Id, ["a1", "a2"], ["a2"], A1());

        Assert.Equal(["a2"], Listed());
        Assert.Empty(await Grants().GetAsync(nameof(Person), Id, A1()));
    }

    [Theory]
    [InlineData("a1")]
    [InlineData("a1", "blocked")]
    public async Task The_last_active_member_cannot_be_taken_off(params string[] listed)
    {
        SeedPerson(DocumentClassification.Sap, listed);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Grants().UpdateAsync(nameof(Person), Id, listed, listed.Except(["a1"]).ToList(), Board()));

        Assert.Equal(SapGrantService.EmptyList, ex.Message);
        Assert.Equal(listed, Listed());
    }

    [Fact]
    public async Task Only_listed_writers_board_and_admins_change_the_list()
    {
        SeedPerson(DocumentClassification.Sap, "a1", "a2");
        Task Update(ClaimsPrincipal actor) => Grants().UpdateAsync(nameof(Person), Id, ["a1", "a2"], ["a1"], actor);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Update(Dsc()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => Update(ClaimsPrincipalBuilder.Agent("tl").WithRank(Rank.Director).AsTeamLead()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => Update(ClaimsPrincipalBuilder.Agent("a1").WithRank(Rank.SpecialAgent).AsDemo()));
        Assert.Equal(["a1", "a2"], Listed());

        await Update(ClaimsPrincipalBuilder.Agent("x").WithRank(Rank.Trainee).AsAdmin());
        Assert.Equal(["a1"], Listed());
    }

    [Theory]
    [InlineData(DocumentClassification.None)]
    [InlineData(DocumentClassification.Leadership)]
    public async Task A_record_off_sap_takes_no_list(DocumentClassification level)
    {
        SeedPerson(level);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Grants().UpdateAsync(nameof(Person), Id, [], ["a1"], Board()));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Grants().UpdateAsync(nameof(Person), "missing", [], ["a1"], Board()));

        Assert.Empty(Listed());
    }

    [Fact]
    public async Task The_same_member_added_twice_at_once_reads_as_a_change_meanwhile()
    {
        SeedPerson(DocumentClassification.Sap, "a1");
        var log = new RecordingLogger();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Failing(DuplicateKey(), log).UpdateAsync(nameof(Person), Id, ["a1"], ["a1", "a2"], Board()));

        Assert.StartsWith("Die SAP-Liste wurde gerade geändert.", ex.Message);
        Assert.Equal(0, log.Errors);
    }

    [Fact]
    public async Task Any_other_database_error_is_logged_and_thrown_as_it_is()
    {
        SeedPerson(DocumentClassification.Sap, "a1");
        var log = new RecordingLogger();
        var cause = new TimeoutException("db");

        var ex = await Assert.ThrowsAsync<DbUpdateException>(
            () => Failing(cause, log).UpdateAsync(nameof(Person), Id, ["a1"], ["a1", "a2"], Board()));

        Assert.Same(cause, ex.InnerException);
        Assert.Equal(1, log.Errors);
    }

    private SapGrantService Failing(Exception cause, ILogger<SapGrantService> log)
        => new(new TestDbContextFactory(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_ctx.Connection).AddInterceptors(new FailingSave(cause)).Options), log);

    // no public constructor
    private static Exception DuplicateKey() => (Exception)Activator.CreateInstance(typeof(MySqlException),
        BindingFlags.Instance | BindingFlags.NonPublic, null, [MySqlErrorCode.DuplicateKeyEntry, "Duplicate entry"], null)!;

    private sealed class FailingSave(Exception cause) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
            => throw new DbUpdateException("save failed", cause);
    }

    private sealed class RecordingLogger : ILogger<SapGrantService>
    {
        public int Errors { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Errors += logLevel == LogLevel.Error ? 1 : 0;
    }

    [Fact]
    public async Task A_new_member_must_be_selectable()
    {
        SeedPerson(DocumentClassification.Sap, "a1");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Grants().UpdateAsync(nameof(Person), Id, ["a1"], ["a1", "tl"], Board()));

        Assert.Equal(["a1"], Listed());
    }

    [Theory]
    [InlineData("person")]
    [InlineData("Taskforce")]
    [InlineData("Widget")]
    public async Task A_type_without_levels_has_no_list(string type)
    {
        using (var db = _ctx.NewContext())
        {
            // stray row
            db.SapGrants.Add(new SapGrant { EntityType = type, EntityId = "x1", AgentId = "a1" });
            db.Taskforces.Add(new Taskforce { Id = "x1", Name = "TF", CaseNumber = "FIB-TF-2026-0001" });
            db.SaveChanges();
        }

        Assert.Empty(await Grants().GetAsync(type, "x1", Board()));
    }

    // ---------- trash ----------

    [Fact]
    public async Task A_trashed_sap_record_keeps_its_list_and_comes_back_behind_it()
    {
        SeedPerson(DocumentClassification.Sap, "a1");
        // real soft delete
        var options = AuditChain.Options(_ctx, new AuditChain.FixedUser(new CurrentUserInfo("ad", "Codename-ad", false, false, false)));
        var people = People(new TestDbContextFactory(options));

        await people.DeleteAsync(Id, "Dublette", Board());

        using (var db = _ctx.NewContext())
        {
            Assert.True(db.People.IgnoreQueryFilters().Single().IsDeleted);
        }
        Assert.Equal(["a1"], Listed());
        Assert.False(await SeesAsync(A1()));

        await people.RestoreAsync(Id, Board());

        Assert.Equal(["a1"], Listed());
        Assert.True(await SeesAsync(A1()));
        Assert.False(await SeesAsync(Actor("a2", Rank.SpecialAgent)));
        Assert.False(await SeesAsync(Dsc()));
    }

    private async Task<bool> SeesAsync(ClaimsPrincipal viewer)
    {
        await using var db = _ctx.NewContext();
        return await Visibility.IsRecordVisibleAsync(db, nameof(Person), Id, ViewerScope.From(viewer));
    }

    // ---------- change log ----------

    [Fact]
    public async Task Change_log_names_who_joined_and_who_left()
    {
        SeedPerson(DocumentClassification.Sap, "a1", "ssa");

        await SaveAsync(DocumentClassification.Sap, ["a1", "a2"], Board());

        var row = Assert.Single(SapRows());
        Assert.Equal(Id, row.EntityId);
        Assert.Equal("Codename-ad", row.AgentName);
        var changes = AuditDisplay.Parse(row.ChangesJson);
        Assert.Equal("Codename-a2", Assert.Single(changes, c => c.Field == SapGrantService.AddedField).New);
        Assert.Equal("Codename-ssa", Assert.Single(changes, c => c.Field == SapGrantService.RemovedField).Alt);
        // the id alone does not tell the kind of record
        Assert.Equal(AuditEntityDisplay.Label(nameof(Person)), Assert.Single(changes, c => c.Field == SapGrantService.RecordTypeField).New);
    }

    [Fact]
    public async Task History_shows_list_changes_to_members_and_to_nobody_else()
    {
        SeedPerson(DocumentClassification.Sap, "a1");
        await SaveAsync(DocumentClassification.Sap, ["a1", "a2"], Board());
        var timeline = new TimelineService(_ctx.Factory);

        Assert.Contains(await People().GetHistoryAsync(Id, ViewerScope.From(A1())), a => a.EntityType == nameof(SapGrant));
        var line = Assert.Single(await timeline.GetTimelineAsync(nameof(Person), Id, A1()), e => e.Title.Contains("SAP-Liste"));
        Assert.Equal([SapGrantService.AddedField], line.Changes!.Select(c => c.Field));

        Assert.Empty(await People().GetHistoryAsync(Id, ViewerScope.From(Dsc())));
        Assert.Empty(await timeline.GetTimelineAsync(nameof(Person), Id, Dsc()));
    }

    [Fact]
    public async Task Change_log_page_keeps_the_lists_from_leadership_below_the_board()
    {
        SeedPerson(DocumentClassification.Sap, "a1");
        await SaveAsync(DocumentClassification.Sap, ["a1", "a2"], Board());
        var log = new AuditLogQueryService(_ctx.Factory);
        var filter = new AuditLogFilter { EntityId = Id };

        Assert.Contains((await log.QueryChangesAsync(filter, Board())).Rows, r => r.EntityType == nameof(SapGrant));
        Assert.DoesNotContain((await log.QueryChangesAsync(filter, Dsc())).Rows, r => r.EntityType == nameof(SapGrant));
        Assert.DoesNotContain(nameof(SapGrant), (await log.GetFilterOptionsAsync(Dsc())).EntityTypes);
    }

    [Fact]
    public async Task Interceptor_adds_no_nameless_rows()
    {
        SeedPerson(DocumentClassification.Sap, "a1");
        var options = AuditChain.Options(_ctx, new AuditChain.FixedUser(new CurrentUserInfo("ad", "Codename-ad", false, false, false)));
        var people = People(new TestDbContextFactory(options));

        await people.RefreshAsync(Id,
            new PersonInput { Name = "Max", SecrecyLevel = DocumentClassification.Sap, SapAgentIds = ["a2"] }, Board());

        Assert.Equal(["a2"], Listed());
        // only the named one
        var row = Assert.Single(SapRows());
        Assert.Equal(Id, row.EntityId);
        // still stamped
        using var db = _ctx.NewContext();
        Assert.Equal("ad", db.SapGrants.Single().CreatedById);
    }
}

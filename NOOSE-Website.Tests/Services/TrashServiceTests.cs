using System.Security.Claims;
using NSubstitute;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.LeadDesk;
using NOOSE_Website.Models.Regulation;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Changelog;
using NOOSE_Website.Services.Handbook;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Tests.Services;

/// <summary>The registry that fans the global recycle bin out over the record services.</summary>
public class TrashServiceTests
{
    private readonly IPersonService _people = Substitute.For<IPersonService>();
    private readonly ICaseService _cases = Substitute.For<ICaseService>();
    private readonly IChangelogService _changelog = Substitute.For<IChangelogService>();
    private readonly IHandbookService _handbook = Substitute.For<IHandbookService>();
    private readonly IFirearmUseService _firearmUses = Substitute.For<IFirearmUseService>();
    private readonly IRegulationService _regulation = Substitute.For<IRegulationService>();
    private readonly IOperationEvidenceService _evidence = Substitute.For<IOperationEvidenceService>();

    private TrashService Build(IDbContextFactory<AppDbContext>? factory = null) => new(
        _people,
        Substitute.For<IFactionService>(),
        Substitute.For<IPersonGroupService>(),
        Substitute.For<IPartyService>(),
        Substitute.For<IDrugRouteService>(),
        _cases,
        Substitute.For<IOperationService>(),
        _evidence,
        Substitute.For<ITaskforceService>(),
        Substitute.For<IJobService>(),
        Substitute.For<IAnnouncementService>(),
        Substitute.For<IAppointmentService>(),
        Substitute.For<IMeetingService>(),
        Substitute.For<IAgentActivityService>(),
        Substitute.For<IAbsenceService>(),
        Substitute.For<IAbductionService>(),
        Substitute.For<IInformantService>(),
        Substitute.For<IRadioService>(),
        Substitute.For<IEvidenceService>(),
        Substitute.For<IKassenService>(),
        Substitute.For<IFinancingService>(),
        Substitute.For<IFoodService>(),
        Substitute.For<IWarrantService>(),
        Substitute.For<IInvestigationService>(),
        Substitute.For<IFeedbackService>(),
        Substitute.For<IPublicPageService>(),
        Substitute.For<IPublicWantedService>(),
        Substitute.For<IPublicFactionProfileService>(),
        Substitute.For<ITipService>(),
        Substitute.For<ITicketService>(),
        Substitute.For<IObjectionService>(),
        Substitute.For<IPressReleaseService>(),
        Substitute.For<IPublicWarningService>(),
        Substitute.For<IPublicReportService>(),
        _changelog,
        _handbook,
        Substitute.For<ILawService>(),
        Substitute.For<IPresentationService>(),
        _firearmUses,
        Substitute.For<NOOSE_Website.Services.Administration.IDisciplinaryService>(),
        Substitute.For<NOOSE_Website.Services.Administration.IServiceReferenceService>(),
        Substitute.For<NOOSE_Website.Services.Administration.IParliamentService>(),
        _regulation,
        factory ?? Substitute.For<IDbContextFactory<AppDbContext>>());

    [Fact]
    public void Every_kind_stands_in_exactly_one_group_of_the_page()
        => Assert.Equal(MergedPageSections.Trash.Order(StringComparer.Ordinal), TrashRows.Known.Order(StringComparer.Ordinal));

    [Fact]
    public async Task All_kinds_come_together_with_who_deleted_them_in_one_query()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1", configure: a => a.Codename = "Falke"));
            db.Users.Add(Seed.Agent("leitung", configure: a => (a.Codename, a.IsTeamLead) = ("Uhu", true)));
            db.Users.Add(Seed.Agent("buerger", status: AgentStatus.Civilian, configure: a => a.Codename = "Jemand"));
            db.SaveChanges();
        }
        _people.GetTrashAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(
        [
            new Person { Id = "p1", Name = "Alt", DeletedAt = new DateTime(2026, 1, 1), DeletedById = "a1" },
            new Person { Id = "p2", Name = "Neu", DeletedAt = new DateTime(2026, 5, 1), DeletedById = "leitung" },
            new Person { Id = "p3", Name = "Fremd", DeletedAt = new DateTime(2026, 2, 1), DeletedById = "buerger" },
        ]);
        _cases.GetTrashAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(
            [new Case { Id = "v1", Title = "Vorgang", DeletedAt = new DateTime(2026, 3, 1), DeletedById = "a1" }]);
        var counter = new QueryCounter();

        var stock = await Build(counter.FactoryFor(ctx)).GetAllAsync(new ClaimsPrincipal());

        Assert.Equal(["p2", "v1", "p3", "p1"], stock.Items.Select(i => i.Id));
        // the supervision and citizens stay unnamed
        Assert.Equal(new string?[] { null, "Falke", null, "Falke" }, stock.Items.Select(i => i.DeletedBy));
        Assert.Equal(1, counter.Commands);
    }

    [Fact]
    public async Task A_kind_that_cannot_be_read_hides_no_other()
    {
        _people.GetTrashAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<List<Person>>(new InvalidOperationException("kaputt")));
        _cases.GetTrashAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns([new Case { Id = "v1", Title = "Vorgang" }]);

        var stock = await Build().GetAllAsync(new ClaimsPrincipal());

        Assert.Equal("v1", Assert.Single(stock.Items).Id);
        Assert.Contains("personen", stock.Failed);
        Assert.DoesNotContain("vorgaenge", stock.Failed);
    }

    [Fact]
    public void Kind_keys_are_unique()
    {
        var keys = Build().Kinds.Select(k => k.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Kind_keys_match_the_trash_page_sections()
        => Assert.Equal(MergedPageSections.Trash, Build().Kinds.Select(k => k.Key).ToArray());

    [Fact]
    public void Every_kind_carries_a_label_icon_and_list_route()
    {
        foreach (var kind in Build().Kinds)
        {
            Assert.False(string.IsNullOrWhiteSpace(kind.Label));
            Assert.False(string.IsNullOrWhiteSpace(kind.Icon));
            Assert.StartsWith("/", kind.ListRoute);
        }
    }

    [Fact]
    public async Task Unknown_kind_is_rejected_rather_than_silently_empty()
    {
        var service = Build();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetAsync("gibtsnicht", new ClaimsPrincipal()));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => service.RestoreAsync("gibtsnicht", "id", new ClaimsPrincipal()));
    }

    [Fact]
    public async Task Get_projects_the_owning_service_rows_newest_deletion_first()
    {
        _people.GetTrashAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(
        [
            new Person { Id = "old", Name = "Alt", CaseNumber = "A-1", DeletedAt = new DateTime(2026, 1, 1) },
            new Person { Id = "new", Name = "Neu", CaseNumber = "A-2", DeletedAt = new DateTime(2026, 5, 1) },
        ]);

        var rows = await Build().GetAsync("personen", new ClaimsPrincipal());

        Assert.Equal(["new", "old"], rows.Select(r => r.Id));
        Assert.All(rows, r => Assert.Equal("personen", r.Kind));
        Assert.Equal("Neu", rows[0].Title);
    }

    [Fact]
    public async Task Kind_lookup_is_case_insensitive()
    {
        _cases.GetTrashAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns([]);
        var rows = await Build().GetAsync("VORGAENGE", new ClaimsPrincipal());
        Assert.Empty(rows);
    }

    /// <summary>The two handbook sources sit next to each other with the same shape - a classic swap.</summary>
    [Theory]
    [InlineData("neuerungen")]
    [InlineData("handbuch-kapitel")]
    [InlineData("handbuch-artikel")]
    public async Task Restore_of_a_new_source_reaches_its_own_method(string kind)
    {
        var actor = new ClaimsPrincipal();

        await Build().RestoreAsync(kind, "zeile-1", actor);

        switch (kind)
        {
            case "neuerungen":
                await _changelog.Received(1).RestoreAsync("zeile-1", actor, Arg.Any<CancellationToken>());
                break;
            case "handbuch-kapitel":
                await _handbook.Received(1).RestoreChapterAsync("zeile-1", actor, Arg.Any<CancellationToken>());
                await _handbook.DidNotReceive().RestoreArticleAsync(
                    Arg.Any<string>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
                break;
            default:
                await _handbook.Received(1).RestoreArticleAsync("zeile-1", actor, Arg.Any<CancellationToken>());
                await _handbook.DidNotReceive().RestoreChapterAsync(
                    Arg.Any<string>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
                break;
        }
    }

    [Fact]
    public async Task The_firearm_use_kind_loads_and_restores_through_its_own_service()
    {
        var actor = new ClaimsPrincipal();
        _firearmUses.GetTrashAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new FirearmUse
            {
                Id = "w1", AgentId = "a1", Agent = new Agent { Id = "a1", Codename = "Falke" },
                Reason = "geheim", Timestamp = new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc),
                DeletedAt = new DateTime(2026, 10, 2, 8, 0, 0, DateTimeKind.Utc),
            },
        ]);

        var rows = await Build().GetAsync("schusswaffengebrauch", actor);
        await Build().RestoreAsync("schusswaffengebrauch", "w1", actor);

        var row = Assert.Single(rows);
        Assert.Equal("Falke", row.Title);
        // the reason stays out of the bin: it is a list the whole leadership reads
        Assert.DoesNotContain("geheim", row.Title + row.Detail, StringComparison.Ordinal);
        await _firearmUses.Received(1).RestoreAsync("w1", actor, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_regulation_kind_shows_sections_and_paragraphs_and_restores_through_its_own_service()
    {
        var actor = new ClaimsPrincipal();
        _regulation.GetTrashAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new RegulationTrashRow("p1", false, "Funkdisziplin", "Handlungsvorschriften",
                new DateTime(2026, 11, 2, 8, 0, 0, DateTimeKind.Utc), RegulationAudience.Bureau),
            new RegulationTrashRow("s1", true, "Leerer Abschnitt", "Abschnitt",
                new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc), null),
        ]);

        var rows = await Build().GetAsync("dienstverordnung", actor);
        await Build().RestoreAsync("dienstverordnung", "p1", actor);

        Assert.Equal(["p1", "s1"], rows.Select(r => r.Id));
        Assert.Equal("Absatz", rows[0].Reference);
        Assert.Equal("Funkdisziplin", rows[0].Title);
        // a paragraph names its section, a section nothing beside its title
        Assert.Equal("Handlungsvorschriften", rows[0].Detail);
        Assert.Equal("Abschnitt", rows[1].Reference);
        Assert.Null(rows[1].Detail);
        await _regulation.Received(1).RestoreAsync("p1", actor, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_evidence_protocol_kind_loads_and_restores_through_its_own_service()
    {
        var actor = new ClaimsPrincipal();
        _evidence.GetTrashAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(
        [
            new OperationEvidenceProtocol { Id = "p1", Number = 3, Origin = EvidenceOrigin.Person, PersonId = "x", PersonName = "geheim" },
        ]);

        var row = Assert.Single(await Build().GetAsync("beweismittelprotokolle", actor));
        await Build().RestoreAsync("beweismittelprotokolle", "p1", actor);

        Assert.Equal("Beweismittelprotokoll #3", row.Title);
        Assert.Equal("Person", row.Detail);
        await _evidence.Received(1).RestoreAsync("p1", actor, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Restore_delegates_to_the_owning_service_so_guards_and_audit_run()
    {
        var actor = new ClaimsPrincipal();
        await Build().RestoreAsync("vorgaenge", "case-1", actor);

        await _cases.Received(1).RestoreAsync("case-1", actor, Arg.Any<CancellationToken>());
        await _people.DidNotReceive().RestoreAsync(Arg.Any<string>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }
}

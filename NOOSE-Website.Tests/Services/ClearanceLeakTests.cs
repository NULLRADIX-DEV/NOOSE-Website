using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Abductions;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Graph;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Llm.Tools;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Services.Statistics;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>One person per level, and every place that counts, draws or names them for somebody below the Board.</summary>
public sealed class ClearanceLeakTests
{
    private const string OpenName = "Otto Offen";
    private const string FapName = "Frida Fahndung";

    private static readonly (DocumentClassification Level, string Id, string Name)[] Restricted =
    [
        (DocumentClassification.Leadership, "p-eap", "Emil Eapwald"),
        (DocumentClassification.Tru, "p-rap", "Rosa Rapfeld"),
        (DocumentClassification.Hrb, "p-aap", "Anton Aapstein"),
        (DocumentClassification.Sap, "p-sap", "Sven Sapling"),
        (DocumentClassification.DepartmentDoa, "p-doa", "Dora Doatal"),
        (DocumentClassification.DepartmentGiu, "p-giu", "Gustav Giuberg"),
        (DocumentClassification.DepartmentCiu, "p-ciu", "Clara Ciuhof"),
    ];

    /// <summary>Leadership rank, Investigation Division, no grant, no department, on no list.</summary>
    private static ClaimsPrincipal SectionChief()
        => ClaimsPrincipalBuilder.Agent("sc").WithRank(Rank.SectionChief).AsDivision(Division.Id).Build();

    /// <summary>Hostage Rescue Team: holds RAP through the division.</summary>
    private static ClaimsPrincipal HrtOperator()
        => ClaimsPrincipalBuilder.Agent("hrt").WithRank(Rank.SpecialAgent).AsDivision(Division.Hrt).AsTru().Build();

    private static ClaimsPrincipal Board() => ClaimsPrincipalBuilder.Agent("board").WithRank(Rank.Director).Build();

    /// <summary>Everybody is a member of one open faction and linked to the open person.</summary>
    private static void SeedLevels(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        db.Users.AddRange(Seed.Agent("sc", Rank.SectionChief), Seed.Agent("hrt", Rank.SpecialAgent),
            Seed.Agent("board", Rank.Director), Seed.Agent("listed", Rank.SpecialAgent));
        db.Factions.Add(Seed.Faction("fac", "Ballas"));
        db.People.Add(Seed.Person("p-open", OpenName));
        db.People.Add(Seed.Person("p-fap", FapName, p => p.SecrecyLevel = DocumentClassification.Fap));
        foreach (var (level, id, name) in Restricted)
        {
            db.People.Add(Seed.Person(id, name, p => p.SecrecyLevel = level));
            db.Links.Add(new Link
            {
                SourceType = nameof(Person), SourceId = "p-open", TargetType = nameof(Person), TargetId = id, Label = "kennt",
            });
        }
        foreach (var id in Restricted.Select(r => r.Id).Append("p-open").Append("p-fap"))
        {
            db.FactionMembers.Add(new FactionMember { FactionId = "fac", PersonId = id, Rank = "Soldat" });
        }
        db.SapGrants.Add(new SapGrant { EntityType = nameof(Person), EntityId = "p-sap", AgentId = "listed", GrantedAt = DateTime.UtcNow });
        db.SaveChanges();
    }

    private static DashboardService Dashboard(SqliteTestContext ctx, DashboardCache? cache = null)
    {
        var recency = Substitute.For<IRecencyService>();
        var off = new RecencySettings(10, 30, true);
        recency.GetAllSettingsAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            nameof(Person), nameof(Faction), "PersonGroup", "Party", "DrugRoute", nameof(Operation), "Taskforce", "Case",
        }.ToDictionary(t => t, _ => off));
        return new DashboardService(ctx.Factory, Substitute.For<IRequestService>(), recency,
            cache ?? new DashboardCache(new MemoryCache(new MemoryCacheOptions()), TimeProvider.System), DbFanOutGate.Unbounded);
    }

    internal static FilterRecordsTool Filter(SqliteTestContext ctx)
    {
        var threat = Substitute.For<IThreatScoreService>();
        return NooseiToolHost.Filter(people: new PersonService(ctx.Factory, Substitute.For<IFileStorageService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<ICaseNumberService>(), threat,
            Substitute.For<INotificationService>(), Substitute.For<IPublicWantedService>(), Substitute.For<IRecencyService>(),
            new InlineThreatScoreQueue(threat), new SapGrantService(ctx.Factory)));
    }

    /// <summary>Asks every place at once; <paramref name="open"/> are the restricted people the viewer may see.</summary>
    private static async Task AssertSeesOnlyAsync(ClaimsPrincipal viewer, params string[] open)
    {
        using var ctx = new SqliteTestContext();
        SeedLevels(ctx);
        var scope = ViewerScope.From(viewer);
        var dashboard = Dashboard(ctx);
        var visible = 2 + open.Length;
        var closed = Restricted.Where(r => !open.Contains(r.Id)).ToList();

        // dashboard
        Assert.Equal(visible, (await dashboard.GetMetricsAsync(scope)).People);

        // graph
        var graph = await new GraphService(ctx.Factory).GetGraphAsync(new GraphQuery(), viewer);
        foreach (var (_, id, _) in closed)
        {
            Assert.DoesNotContain(graph.Node, n => n.Id == $"Person:{id}");
            Assert.DoesNotContain(graph.Edges, e => e.Source == $"Person:{id}" || e.Target == $"Person:{id}");
        }
        foreach (var id in open)
        {
            Assert.Contains(graph.Node, n => n.Id == $"Person:{id}");
        }

        // statistics
        var report = await new StatisticsService(ctx.Factory, dashboard).GetReportAsync(scope);
        Assert.Equal(visible, report.Metrics.People);
        Assert.Equal(visible, report.PeopleByClassification.Sum(s => s.Count));

        // FIBI dossier, counting
        string dossier;
        await using (var db = ctx.NewContext())
        {
            dossier = (await DossierContextBuilder.BuildAsync(db, nameof(Faction), "fac", scope))!.Value.Text;
        }
        var context = NooseiToolContext.From(viewer);
        var listed = await Filter(ctx).InvokeAsync(Args("""{"typ":"Person"}"""), context);
        var counted = await Filter(ctx).InvokeAsync(Args("""{"typ":"Person","nur_anzahl":true}"""), context);
        var related = await new ListRelatedTool(ctx.Factory).InvokeAsync(Args("""{"typ":"Person","id":"p-open"}"""), context);
        Assert.StartsWith($"{visible} Personen", counted.Text);
        foreach (var text in new[] { dossier, listed.Text, related.Text })
        {
            Assert.All(closed, r => Assert.DoesNotContain(r.Name, text));
            Assert.All(open, id => Assert.Contains(Restricted.Single(r => r.Id == id).Name, text));
            // no hint
            Assert.DoesNotContain(SourceVisibility.HiddenTarget, text);
            Assert.DoesNotContain("(unbekannt)", text);
            Assert.DoesNotContain("(nicht auflösbar)", text);
        }
        // no hidden count
        Assert.Contains($"— Mitglieder ({visible}) —", dossier);
        if (open.Length == 0)
        {
            Assert.DoesNotContain("— Verknüpfungen", related.Text);
        }
        else
        {
            Assert.Contains($"— Verknüpfungen ({open.Length}) —", related.Text);
        }
        Assert.Contains(FapName, dossier);
    }

    private static JsonElement Args(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public Task Leadership_below_board_sees_no_restricted_record_anywhere() => AssertSeesOnlyAsync(SectionChief());

    [Fact]
    public Task An_hrt_operator_sees_the_rap_record_in_the_same_places() => AssertSeesOnlyAsync(HrtOperator(), "p-rap");

    [Fact]
    public Task A_member_of_a_sap_list_sees_that_record_in_the_same_places()
        => AssertSeesOnlyAsync(ClaimsPrincipalBuilder.Agent("listed").WithRank(Rank.SpecialAgent).Build(), "p-sap");

    [Fact]
    public Task The_board_sees_all_of_them() => AssertSeesOnlyAsync(Board(), Restricted.Select(r => r.Id).ToArray());

    // ---- caches ----

    [Fact]
    public async Task A_shared_dashboard_never_hands_a_sap_member_s_figures_to_an_equal_agent()
    {
        using var ctx = new SqliteTestContext();
        SeedLevels(ctx);
        var dashboard = Dashboard(ctx);

        Assert.Equal(3, (await dashboard.GetMetricsAsync(TestScopes.Field("listed"))).People);
        Assert.Equal(2, (await dashboard.GetMetricsAsync(TestScopes.Field("other"))).People);
        Assert.Equal(3, (await dashboard.GetMetricsAsync(TestScopes.Field("listed"))).People);
    }

    [Fact]
    public void The_dashboard_key_parts_every_clearance_and_drops_the_agent_id_without_a_list()
    {
        static string Key(ClaimsPrincipal p, bool listed = false) => DashboardAudience.From(ViewerScope.From(p), listed).Key;
        ClaimsPrincipalBuilder Agent(string id) => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent);

        string[] keys =
        [
            Key(Agent("a").Build()), Key(Agent("a").AsTru().Build()), Key(Agent("a").AsHrb().Build()),
            Key(Agent("a").WithDepartment(Department.Doa).Build()), Key(Agent("a").WithDepartment(Department.Giu).Build()),
            Key(Agent("a").Build(), listed: true), Key(Agent("b").Build(), listed: true), Key(SectionChief()), Key(Board()),
        ];

        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.Equal(Key(Agent("a").Build()), Key(Agent("b").Build()));
    }

    // ---- abductions ----

    private static AbductionService Abductions(SqliteTestContext ctx)
    {
        var caseNumbers = Substitute.For<ICaseNumberService>();
        caseNumbers.NextAsync(Arg.Any<AppDbContext>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("FIB-ENT-2026-0001");
        return new AbductionService(ctx.Factory, caseNumbers, Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>());
    }

    private static void SeedAbduction(SqliteTestContext ctx)
    {
        SeedLevels(ctx);
        using var db = ctx.NewContext();
        db.AgentAbductions.Add(new AgentAbduction
        {
            Id = "ab", CaseNumber = "FIB-ENT-2026-0009", VictimAgentId = "hrt", PerpetratorType = nameof(Person), PerpetratorId = "p-eap",
            Timestamp = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc), InformationLeaked = true,
        });
        db.AbductionCompromises.Add(new AbductionCompromise
        {
            Id = "c-sap", AbductionId = "ab", TargetType = nameof(Person), TargetId = "p-sap", Note = "Sven kennt den Treffpunkt",
        });
        db.AbductionCompromises.Add(new AbductionCompromise { Id = "c-open", AbductionId = "ab", TargetType = nameof(Person), TargetId = "p-open" });
        db.SaveChanges();
    }

    [Fact]
    public async Task An_abduction_names_neither_a_hidden_perpetrator_nor_a_hidden_compromised_record()
    {
        using var ctx = new SqliteTestContext();
        SeedAbduction(ctx);
        var service = Abductions(ctx);
        var chief = ViewerScope.From(SectionChief());

        var display = (await service.GetDisplayAsync("ab", chief))!;
        Assert.True(display.PerpetratorHidden);
        Assert.Equal(SourceVisibility.HiddenTarget, display.PerpetratorName);
        Assert.Null(display.PerpetratorRoute);
        var hidden = (await service.GetCompromisesForAbductionAsync("ab", chief)).Single(c => c.CompromiseId == "c-sap");
        Assert.True(hidden.TargetHidden);
        Assert.DoesNotContain("Sven", JsonSerializer.Serialize(hidden));
        // no confirming
        Assert.Empty(await service.GetForPerpetratorAsync(nameof(Person), "p-eap", chief));

        var board = ViewerScope.From(Board());
        Assert.Contains("Emil Eapwald", (await service.GetDisplayAsync("ab", board))!.PerpetratorName);
        Assert.Contains("Sven Sapling", JsonSerializer.Serialize(await service.GetCompromisesForAbductionAsync("ab", board)));
        Assert.Single(await service.GetForPerpetratorAsync(nameof(Person), "p-eap", board));
    }

    private static AbductionInput Edit(string perpetrator, params string[] compromised)
    {
        var input = new AbductionInput
        {
            VictimAgentId = "hrt", PerpetratorType = nameof(Person), PerpetratorId = perpetrator,
            Timestamp = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc), InformationLeaked = true, Location = "Hafen",
        };
        input.Compromises.AddRange(compromised.Select(id => new CompromiseTargetInput { TargetType = nameof(Person), TargetId = id }));
        return input;
    }

    [Fact]
    public async Task Editing_an_abduction_keeps_what_the_editor_cannot_see()
    {
        using var ctx = new SqliteTestContext();
        SeedAbduction(ctx);

        // never on form
        await Abductions(ctx).UpdateAsync("ab", Edit("p-eap"), SectionChief());

        using var db = ctx.NewContext();
        var stored = db.AgentAbductions.Single();
        Assert.Equal("p-eap", stored.PerpetratorId);
        Assert.Equal("Hafen", stored.Location);
        Assert.Equal("c-sap", Assert.Single(db.AbductionCompromises.ToList()).Id);
    }

    [Fact]
    public async Task A_hidden_record_cannot_be_put_on_an_abduction_and_reads_like_a_missing_one()
    {
        using var ctx = new SqliteTestContext();
        SeedAbduction(ctx);
        var service = Abductions(ctx);

        async Task<string> Refused(Func<Task> act) => (await Assert.ThrowsAsync<InvalidOperationException>(act)).Message;
        var hidden = await Refused(() => service.UpdateAsync("ab", Edit("p-rap"), SectionChief()));
        var missing = await Refused(() => service.UpdateAsync("ab", Edit("gibt-es-nicht"), SectionChief()));
        var compromise = await Refused(() => service.AddCompromiseAsync("ab", nameof(Person), "p-rap", null, SectionChief()));

        Assert.Equal(missing, hidden);
        Assert.Equal(missing, compromise);
    }

    // ---- evidence ----

    private static EvidenceService Evidence(SqliteTestContext ctx) => new(ctx.Factory, Substitute.For<ICaseNumberService>(),
        Substitute.For<IEvidenceImageStorageService>(), Substitute.For<IProfileSuggestionService>(), Substitute.For<IPersonService>());

    private static void SeedEvidence(SqliteTestContext ctx)
    {
        SeedLevels(ctx);
        using var db = ctx.NewContext();
        db.EvidenceItems.Add(new EvidenceItem { Id = "item", Name = "Messer" });
        foreach (var (id, owner) in new[] { ("e-eap", "p-eap"), ("e-open", "p-open") })
        {
            db.EvidenceEntries.Add(new EvidenceEntry
            {
                Id = id, CaseNumber = "FIB-ASV-" + id, Type = EvidenceEntryType.Deposit, OwnerType = nameof(Person), OwnerId = owner,
                HandlerAgentId = "hrt", Timestamp = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc),
                Lines = [new EvidenceEntryLine { ItemId = "item", Quantity = 1 }],
            });
        }
        db.SaveChanges();
    }

    [Fact]
    public async Task An_evidence_entry_hides_the_owner_it_may_not_name()
    {
        using var ctx = new SqliteTestContext();
        SeedEvidence(ctx);
        var service = Evidence(ctx);
        var chief = ViewerScope.From(SectionChief());

        var entry = (await service.GetEntriesAsync(chief)).Single(e => e.Entry.Id == "e-eap");
        Assert.Equal(SourceVisibility.HiddenTarget, entry.OwnerDisplay);
        Assert.Null(entry.OwnerHref);
        Assert.Empty(await service.GetEntriesForOwnerAsync(nameof(Person), "p-eap", chief));
        // member stays secret
        Assert.Equal("e-open", Assert.Single(await service.GetEntriesForFactionMembersAsync("fac", chief)).Entry.Id);

        var board = ViewerScope.From(Board());
        Assert.Contains("Emil Eapwald", (await service.GetEntryDisplayAsync("e-eap", board))!.OwnerDisplay);
        Assert.Equal(2, (await service.GetEntriesForFactionMembersAsync("fac", board)).Count);
    }

    [Fact]
    public async Task Editing_an_evidence_entry_keeps_a_hidden_owner_but_takes_no_new_one()
    {
        using var ctx = new SqliteTestContext();
        SeedEvidence(ctx);
        var service = Evidence(ctx);
        EvidenceEntryInput Input(string owner) => new()
        {
            Type = EvidenceEntryType.Deposit, OwnerType = nameof(Person), OwnerId = owner, HandlerAgentId = "hrt",
            Timestamp = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc), Notes = "geprüft",
            Lines = [new EvidenceLineInput { ItemId = "item", ItemName = "Messer", Quantity = 1 }],
        };

        await service.UpdateEntryAsync("e-eap", Input("p-eap"), SectionChief());
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateEntryAsync("e-open", Input("p-rap"), SectionChief()));
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateEntryAsync("e-open", Input("weg"), SectionChief()));

        using var db = ctx.NewContext();
        var kept = db.EvidenceEntries.Single(e => e.Id == "e-eap");
        Assert.Equal("p-eap", kept.OwnerId);
        Assert.Equal("geprüft", kept.Notes);
        Assert.Equal("p-open", db.EvidenceEntries.Single(e => e.Id == "e-open").OwnerId);
        Assert.Equal(missing.Message, refused.Message);
    }

    // ---- tags, stored text ----

    [Fact]
    public async Task Tag_usage_counts_only_records_the_viewer_may_open()
    {
        using var ctx = new SqliteTestContext();
        SeedLevels(ctx);
        using (var db = ctx.NewContext())
        {
            db.Tags.Add(new Tag { Id = "t1", Name = "Waffen" });
            db.TagMappings.AddRange(new[] { "p-open", "p-eap", "p-rap" }
                .Select(id => new TagMapping { TagId = "t1", EntityType = nameof(Person), EntityId = id }));
            db.SaveChanges();
        }
        var tags = new TagService(ctx.Factory, RareDataTests.Fresh());

        Assert.Equal(1, (await tags.GetWithUsageAsync(ViewerScope.From(SectionChief()))).Single().Count);
        Assert.Equal(2, (await tags.GetWithUsageAsync(ViewerScope.From(HrtOperator()))).Single().Count);
        Assert.Equal(3, (await tags.GetWithUsageAsync(ViewerScope.From(Board()))).Single().Count);
    }

    [Fact]
    public async Task Stored_text_is_checked_for_whole_names_of_hidden_records()
    {
        using var ctx = new SqliteTestContext();
        SeedLevels(ctx);
        await using var db = ctx.NewContext();
        var caseNumber = await db.People.Where(p => p.Id == "p-eap").Select(p => p.CaseNumber).SingleAsync();

        var chief = await HiddenNames.LoadAsync(db, ViewerScope.From(SectionChief()));
        Assert.True(chief.In("Laut Akte trafen sich Emil Eapwald und zwei andere."));
        Assert.True(chief.In($"Siehe {caseNumber}."));
        Assert.False(chief.In("Emil Eapwalder ist jemand anderes."));
        Assert.False(chief.In(OpenName));
        Assert.False(chief.In(FapName));

        var hrt = await HiddenNames.LoadAsync(db, ViewerScope.From(HrtOperator()));
        Assert.False(hrt.In("Rosa Rapfeld"));
        Assert.False((await HiddenNames.LoadAsync(db, ViewerScope.From(Board()))).In("Emil Eapwald"));
    }

    [Fact]
    public async Task A_chat_turn_that_names_a_hidden_record_is_not_replayed()
    {
        using var ctx = new SqliteTestContext();
        SeedLevels(ctx);
        await using var db = ctx.NewContext();
        // pre source list
        var gate = await StoredAnswerGate.LoadAsync(db, ViewerScope.From(SectionChief()), [NooseiSources.Parse(null)]);
        static NooseiHistoryRow Row(string role, string content) => new(role, content, null, null, null, false);
        List<NooseiHistoryRow> rows =
        [
            Row("user", "Wer führt die Ballas?"), Row("assistant", "Emil Eapwald."),
            Row("user", "Kennst du Emil Eapwald?"), Row("assistant", "Dazu liegt mir nichts vor."),
        ];

        var kept = NooseiChatService.WithoutHiddenTurns(rows, gate);

        // own words
        Assert.Equal(rows.Skip(2), kept);
    }
}

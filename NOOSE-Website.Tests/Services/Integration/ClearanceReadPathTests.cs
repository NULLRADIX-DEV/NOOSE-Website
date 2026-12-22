using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Informants;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Informants;
using NOOSE_Website.Models.Leads;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Infrastructure.Storage;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Lists, search, links, logs and timelines show each viewer exactly the levels the clearance rule allows.</summary>
public sealed class ClearanceReadPathTests
{
    private const string OnList = "sap-member";
    private static readonly DateTime Now = DateTime.UtcNow;
    private static readonly DocumentClassification[] Levels = Enum.GetValues<DocumentClassification>();

    private static ClaimsPrincipal Viewer(string name) => name switch
    {
        "dsc" => ClaimsPrincipalBuilder.Agent(name).WithRank(Rank.DeputySectionChief).Build(),
        "sa-giu" => ClaimsPrincipalBuilder.Agent(name).WithRank(Rank.SpecialAgent).WithDepartment(Department.Giu).Build(),
        "hrt" => ClaimsPrincipalBuilder.Agent(name).WithRank(Rank.SpecialAgent).AsDivision(Division.Hrt).AsTru().Build(),
        "ad" => ClaimsPrincipalBuilder.Agent(name).WithRank(Rank.AssistantDirector).Build(),
        OnList => ClaimsPrincipalBuilder.Agent(name).WithRank(Rank.SpecialAgent).Build(),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown viewer."),
    };

    /// <summary>Levels each viewer reads, written out so a wrong rule cannot confirm itself.</summary>
    private static DocumentClassification[] Readable(string viewer) => viewer switch
    {
        "dsc" => [DocumentClassification.None, DocumentClassification.Fap],
        "sa-giu" => [DocumentClassification.None, DocumentClassification.Fap, DocumentClassification.DepartmentGiu],
        "hrt" => [DocumentClassification.None, DocumentClassification.Tru, DocumentClassification.Fap],
        OnList => [DocumentClassification.None, DocumentClassification.Fap, DocumentClassification.Sap],
        _ => Levels,
    };

    public static TheoryData<string> Viewers() => new() { "dsc", "sa-giu", "hrt", "ad", OnList };

    private static string Id(string prefix, DocumentClassification level) => $"{prefix}{(int)level}";

    private static string[] Expected(string viewer, string prefix)
        => Readable(viewer).Select(l => Id(prefix, l)).Order(StringComparer.Ordinal).ToArray();

    private static string[] Sorted(IEnumerable<string> ids) => ids.Order(StringComparer.Ordinal).ToArray();

    /// <summary>One record of every type on every level; the SAP ones carry the list member.</summary>
    private static async Task<SqliteTestContext> SeededAsync(Action<AppDbContext>? extra = null)
    {
        var ctx = new SqliteTestContext();
        await using var db = ctx.NewContext();
        foreach (var level in Levels)
        {
            var n = (int)level;
            db.People.Add(Seed.Person(Id("p", level), $"Nadel Person L{n}", p => p.SecrecyLevel = level));
            db.Factions.Add(Seed.Faction(Id("f", level), $"Nadel Fraktion L{n}", f => f.SecrecyLevel = level));
            db.Cases.Add(Seed.Case(Id("c", level), $"Nadel Vorgang L{n}", c => c.SecrecyLevel = level));
            db.PersonGroups.Add(new PersonGroup { Id = Id("g", level), CaseNumber = $"FIB-G-{n}", Name = $"Nadel Gruppe L{n}", CreatedAt = Now, SecrecyLevel = level });
            db.Parties.Add(new Party { Id = Id("y", level), CaseNumber = $"FIB-Y-{n}", Name = $"Nadel Partei L{n}", CreatedAt = Now, SecrecyLevel = level });
            db.DrugRoutes.Add(new DrugRoute { Id = Id("r", level), CaseNumber = $"FIB-R-{n}", Designation = $"Nadel Route L{n}", CreatedAt = Now, SecrecyLevel = level });
            db.Operations.Add(new Operation { Id = Id("o", level), CaseNumber = $"FIB-O-{n}", Title = $"Nadel Einsatz L{n}", CreatedAt = Now, Start = Now, SecrecyLevel = level });
            db.Documents.Add(new Document { Id = Id("d", level), Title = $"Nadel Dokument L{n}", ContentHtml = "<p>x</p>", CreatedAt = Now, SecrecyLevel = level });
        }
        foreach (var (type, prefix) in Types)
        {
            db.SapGrants.Add(new SapGrant { EntityType = type, EntityId = Id(prefix, DocumentClassification.Sap), AgentId = OnList });
        }
        extra?.Invoke(db);
        await db.SaveChangesAsync();
        return ctx;
    }

    private static readonly (string Type, string Prefix)[] Types =
    [
        (nameof(Person), "p"), (nameof(Faction), "f"), (nameof(Case), "c"), (nameof(PersonGroup), "g"),
        (nameof(Party), "y"), (nameof(DrugRoute), "r"), (nameof(Operation), "o"), (nameof(Document), "d"),
    ];

    // ---- search ----

    [Theory]
    [MemberData(nameof(Viewers))]
    public async Task Search_hides_restricted_levels_per_viewer(string viewer)
    {
        using var ctx = await SeededAsync();

        var results = await SearchTestHost.NewService(ctx).SearchAsync(new SearchCriteria { Text = "Nadel" }, Viewer(viewer));

        var hits = results.Groups.SelectMany(g => g.Hit).ToList();
        foreach (var (type, prefix) in Types)
        {
            Assert.Equal(Expected(viewer, prefix), Sorted(hits.Where(h => h.Category == type).Select(h => h.TargetId)));
        }
        // no other category names a hidden one
        foreach (var level in Levels.Except(Readable(viewer)))
        {
            Assert.DoesNotContain(hits, h => $"{h.Title} {h.Snippet}".Contains($"L{(int)level}", StringComparison.Ordinal));
        }
    }

    // ---- pickers, duplicates, trash ----

    [Theory]
    [MemberData(nameof(Viewers))]
    public async Task Person_picker_duplicates_and_trash_follow_the_level(string viewer)
    {
        using var ctx = await SeededAsync();
        var svc = People(ctx);
        var scope = ViewerScope.From(Viewer(viewer));

        Assert.Equal(Expected(viewer, "p"), Sorted((await svc.SearchAsync("Nadel", scope)).Select(p => p.Id)));
        Assert.Equal(Expected(viewer, "p"), Sorted((await svc.FindByNamesAsync(
            Levels.Select(l => $"Nadel Person L{(int)l}").ToArray(), scope)).Select(p => p.Id)));

        await using (var db = ctx.NewContext())
        {
            foreach (var person in db.People)
            {
                person.IsDeleted = true;
                person.DeletedAt = Now;
            }
            await db.SaveChangesAsync();
        }
        Assert.Equal(Expected(viewer, "p"), Sorted((await svc.GetTrashAsync(scope)).Select(p => p.Id)));
    }

    private static PersonService People(SqliteTestContext ctx)
    {
        var threat = Substitute.For<IThreatScoreService>();
        return new PersonService(ctx.Factory, Substitute.For<IFileStorageService>(), Substitute.For<IProfileSuggestionService>(),
            Substitute.For<ICaseNumberService>(), threat, Substitute.For<INotificationService>(),
            Substitute.For<IPublicWantedService>(), Substitute.For<IRecencyService>(), new InlineThreatScoreQueue(threat),
            new SapGrantService(ctx.Factory));
    }

    // ---- links ----

    [Theory]
    [MemberData(nameof(Viewers))]
    public async Task A_record_lists_only_links_to_readable_records(string viewer)
    {
        using var ctx = await SeededAsync(db =>
        {
            db.Cases.Add(Seed.Case("hub", "Drehscheibe"));
            foreach (var level in Levels)
            {
                foreach (var (type, prefix) in Types)
                {
                    db.Links.Add(new Link { SourceType = nameof(Case), SourceId = "hub", TargetType = type, TargetId = Id(prefix, level), CreatedAt = Now });
                }
                // follows its person
                db.PersonDocs.Add(new PersonDoc { Id = Id("pd", level), PersonId = Id("p", level), Timestamp = Now });
                db.Links.Add(new Link { SourceType = nameof(Case), SourceId = "hub", TargetType = nameof(PersonDoc), TargetId = Id("pd", level), CreatedAt = Now });
            }
        });

        var links = await Links(ctx).GetForRecordAsync(nameof(Case), "hub", ViewerScope.From(Viewer(viewer)));

        foreach (var (type, prefix) in Types)
        {
            Assert.Equal(Expected(viewer, prefix), Sorted(links.Where(l => l.OtherType == type).Select(l => l.OtherId)));
        }
        Assert.Equal(Expected(viewer, "pd"), Sorted(links.Where(l => l.OtherType == nameof(PersonDoc)).Select(l => l.OtherId)));
    }

    [Fact]
    public async Task Linking_refuses_hidden_missing_and_unknown_targets_with_one_message()
    {
        var sap = DocumentClassification.Sap;
        using var ctx = await SeededAsync(db =>
        {
            db.Users.Add(Seed.Agent("colleague", Rank.SpecialAgent));
            db.Laws.Add(new Law { Id = "law", Paragraph = "§ 1", Title = "Grundsatz", LawBook = "StGB" });
            db.PersonDocs.Add(new PersonDoc { Id = "pd-sap", PersonId = Id("p", sap), Timestamp = Now });
            db.Observations.Add(new Observation { Id = "ob-sap", PersonId = Id("p", sap), Start = Now });
        });
        var svc = Links(ctx);
        Task Link(string type, string id, string viewer)
            => svc.CreateAsync(nameof(Person), Id("p", DocumentClassification.None), type, id, null, Viewer(viewer));

        var messages = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (type, id) in new[]
        {
            (nameof(PersonDoc), "pd-sap"), (nameof(PersonDoc), "nope"), (nameof(Observation), "ob-sap"), (nameof(Observation), "nope"),
            (nameof(Agent), "nope"), (nameof(Law), "nope"), (nameof(Faction), Id("f", sap)), (nameof(Faction), "nope"), ("Erfunden", "x"),
        })
        {
            messages.Add((await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Link(type, id, "sa-giu"))).Message);
        }
        Assert.Single(messages);

        // offered ones still work
        await Link(nameof(Agent), "colleague", "sa-giu");
        await Link(nameof(Law), "law", "sa-giu");
        await Link(nameof(PersonDoc), "pd-sap", OnList);
        await Link(nameof(Observation), "ob-sap", OnList);
        await using var check = ctx.NewContext();
        Assert.Equal(4, check.Links.Count());
    }

    private static LinkService Links(SqliteTestContext ctx) => new(ctx.Factory, Substitute.For<IThreatScoreService>());

    // ---- children of a person ----

    [Theory]
    [MemberData(nameof(Viewers))]
    public async Task Docs_observations_and_calendar_follow_their_record(string viewer)
    {
        using var ctx = await SeededAsync(db =>
        {
            foreach (var level in Levels)
            {
                db.PersonDocs.Add(new PersonDoc { Id = Id("pd", level), PersonId = Id("p", level), Timestamp = Now });
                db.Observations.Add(new Observation { Id = Id("ob", level), PersonId = Id("p", level), Start = Now });
            }
        });
        var user = Viewer(viewer);
        var scope = ViewerScope.From(user);
        var docs = new PersonDocService(ctx.Factory, Substitute.For<IPersonService>(), Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>());
        var observations = new ObservationService(ctx.Factory, Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>());

        Assert.Equal(Expected(viewer, "pd"), Sorted((await docs.GetAllAsync(scope)).Select(d => d.Doc.Id)));
        Assert.Equal(Expected(viewer, "ob"), Sorted((await observations.GetAllAsync(scope)).Select(o => o.Obs.Id)));

        var entries = await new CalendarService(ctx.Factory).GetEntriesAsync(Now.AddDays(-1), Now.AddDays(1), user, CalendarMode.Authority);
        var hrefs = string.Join('|', entries.Select(e => $"{e.Title} {e.Href};"));
        foreach (var level in Levels)
        {
            var shown = Readable(viewer).Contains(level);
            Assert.Equal(shown, hrefs.Contains($"/operationen/{Id("o", level)};", StringComparison.Ordinal));
            // an observation shows only the person's address
            Assert.Equal(shown, hrefs.Contains($"/personen/{Id("p", level)};", StringComparison.Ordinal));
            Assert.Equal(shown, hrefs.Contains($"Person L{(int)level}", StringComparison.Ordinal));
        }
    }

    // ---- leads ----

    [Fact]
    public async Task A_predicted_link_counts_only_contacts_the_viewer_may_read()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            foreach (var id in new[] { "a", "b", "c", "d" })
            {
                db.People.Add(Seed.Person(id, id.ToUpperInvariant()));
            }
            db.People.Add(Seed.Person("s", "S", p => p.SecrecyLevel = DocumentClassification.Sap));
            db.People.Add(Seed.Person("x", "X"));
            db.People.Add(Seed.Person("y", "Y"));
            db.SapGrants.Add(new SapGrant { EntityType = nameof(Person), EntityId = "s", AgentId = OnList });
            // a and b share c, d and the hidden s; x and y share c and s
            foreach (var (one, other) in new[] { ("a", "c"), ("a", "d"), ("a", "s"), ("b", "c"), ("b", "d"), ("b", "s"), ("x", "c"), ("x", "s"), ("y", "c"), ("y", "s") })
            {
                db.PersonRelations.Add(new PersonRelation { PersonAId = one, PersonBId = other, CreatedAt = Now });
            }
            db.SaveChanges();
        }
        // one service, so the shared cache serves both
        var svc = new LeadService(ctx.Factory, new MemoryCache(new MemoryCacheOptions()));
        async Task<List<Lead>> For(string viewer) => (await svc.GetFeedAsync(Viewer(viewer))).SelectMany(g => g.Leads)
            .Where(l => l.Kind == LeadKind.LinkPrediction).ToList();
        static Lead? Pair(List<Lead> leads, string one, string other) => leads.SingleOrDefault(l => l.Key == $"LP|{one}|{other}");

        var member = await For(OnList);
        Assert.Equal(3, Pair(member, "a", "b")!.Score);
        Assert.Contains("3 gemeinsame", Pair(member, "a", "b")!.Detail);
        Assert.NotNull(Pair(member, "x", "y"));

        var outsider = await For("dsc");
        Assert.Equal(2, Pair(outsider, "a", "b")!.Score);
        Assert.Contains("2 gemeinsame", Pair(outsider, "a", "b")!.Detail);
        // one visible contact is no lead
        Assert.Null(Pair(outsider, "x", "y"));
        Assert.DoesNotContain(outsider, l => l.PrimaryId == "s" || l.SecondaryId == "s");
    }

    // ---- change log and access log ----

    private static void Log(AppDbContext db, string type, string id)
        => db.AuditLogs.Add(new AuditLog { EntityType = type, EntityId = id, Action = AuditAction.Modified, Timestamp = Now });

    private static void Read(AppDbContext db, string type, string id)
        => db.AccessLogs.Add(new AccessLog { EntityType = type, EntityId = id, Timestamp = Now });

    [Theory]
    [InlineData("dsc")]
    [InlineData("ad")]
    public async Task The_logs_show_rows_of_readable_records_only(string viewer)
    {
        using var ctx = await SeededAsync(db =>
        {
            foreach (var level in Levels)
            {
                foreach (var (type, prefix) in Types)
                {
                    Log(db, type, Id(prefix, level));
                    Read(db, type, Id(prefix, level));
                    Read(db, "Export", $"{type}:{Id(prefix, level)}");
                }
            }
            Read(db, "Statistik", "personen");
        });
        var svc = new AuditLogQueryService(ctx.Factory);

        var changes = await svc.QueryChangesAsync(new AuditLogFilter(), Viewer(viewer));
        var views = await svc.QueryAccessAsync(new AuditLogFilter(), Viewer(viewer));

        foreach (var (type, prefix) in Types)
        {
            Assert.Equal(Expected(viewer, prefix), Sorted(changes.Rows.Where(r => r.EntityType == type).Select(r => r.EntityId)));
            Assert.Equal(Expected(viewer, prefix), Sorted(views.Rows.Where(r => r.EntityType == type).Select(r => r.EntityId)));
            Assert.Equal(Expected(viewer, prefix), Sorted(views.Rows
                .Where(r => r.EntityType == "Export" && r.EntityId.StartsWith(type + ":", StringComparison.Ordinal))
                .Select(r => r.EntityId[(type.Length + 1)..])));
        }
        Assert.Single(views.Rows, r => r.EntityType == "Statistik");
        // the count tells no more
        Assert.Equal(changes.Rows.Count, changes.TotalCount);
        Assert.Equal(views.Rows.Count, views.TotalCount);
    }

    [Fact]
    public async Task A_child_row_in_the_change_log_follows_every_record_it_names()
    {
        var open = DocumentClassification.None;
        var eap = DocumentClassification.Leadership;
        using var ctx = await SeededAsync(db =>
        {
            void Both(string type, Action<string, string> add)
            {
                add($"{type}-open", Id("p", open));
                add($"{type}-eap", Id("p", eap));
                Log(db, type, $"{type}-open");
                Log(db, type, $"{type}-eap");
            }
            Both(nameof(Comment), (id, p) => db.Comments.Add(new Comment { Id = id, EntityType = nameof(Person), EntityId = p, Text = "x" }));
            Both(nameof(PersonDoc), (id, p) => db.PersonDocs.Add(new PersonDoc { Id = id, PersonId = p, Timestamp = Now }));
            Both(nameof(FactionMember), (id, p) => db.FactionMembers.Add(new FactionMember { Id = id, FactionId = Id("f", open), PersonId = p }));
            Both(nameof(CustomFieldValue), (id, p) => db.CustomFieldValues.Add(new CustomFieldValue { Id = id, CustomFieldDefinitionId = "cf", EntityType = nameof(Person), EntityId = p }));
            // either end counts
            Both(nameof(Link), (id, p) => db.Links.Add(new Link { Id = id, SourceType = nameof(Case), SourceId = Id("c", open), TargetType = nameof(Person), TargetId = p }));
            db.Links.Add(new Link { Id = "link-from-eap", SourceType = nameof(Person), SourceId = Id("p", eap), TargetType = nameof(Case), TargetId = Id("c", open) });
            Log(db, nameof(Link), "link-from-eap");
            // a comment on a person entry
            db.Comments.Add(new Comment { Id = "on-doc", EntityType = nameof(PersonDoc), EntityId = "PersonDoc-eap", Text = "x" });
            Log(db, nameof(Comment), "on-doc");
            // purged, so nothing tells whose it was
            Log(db, nameof(CustomFieldValue), "purged");
            // no record behind it
            Log(db, nameof(Agent), "somebody");
            // carries no content
            Log(db, nameof(FactionAgent), "gone");
        });

        var rows = (await new AuditLogQueryService(ctx.Factory).QueryChangesAsync(new AuditLogFilter(), Viewer("dsc"))).Rows;
        var all = (await new AuditLogQueryService(ctx.Factory).QueryChangesAsync(new AuditLogFilter(), Viewer("ad"))).Rows;

        Assert.Equal(
            Sorted(["Comment-open", "PersonDoc-open", "FactionMember-open", "CustomFieldValue-open", "Link-open", "somebody", "gone"]),
            Sorted(rows.Select(r => r.EntityId)));
        Assert.Equal(15, all.Count);
    }

    [Fact]
    public async Task The_change_log_keeps_a_trashed_record_hidden_and_an_open_one_visible()
    {
        using var ctx = await SeededAsync(db =>
        {
            db.People.Add(Seed.Person("bin-open", "Offen", p => p.IsDeleted = true));
            db.People.Add(Seed.Person("bin-eap", "Geheim", p => { p.IsDeleted = true; p.SecrecyLevel = DocumentClassification.Leadership; }));
            Log(db, nameof(Person), "bin-open");
            Log(db, nameof(Person), "bin-eap");
        });

        var rows = (await new AuditLogQueryService(ctx.Factory).QueryChangesAsync(new AuditLogFilter(), Viewer("dsc"))).Rows;

        Assert.Equal("bin-open", Assert.Single(rows).EntityId);
    }

    // ---- timeline and chronicle ----

    [Fact]
    public async Task The_timeline_drops_label_and_note_of_a_hidden_counterpart()
    {
        using var ctx = await SeededAsync(db =>
        {
            db.Links.Add(new Link { SourceType = nameof(Case), SourceId = "c0", TargetType = nameof(Person), TargetId = "p5", Label = "Tarnname Falke", CreatedAt = Now });
            db.PersonRelations.Add(new PersonRelation { PersonAId = "p0", PersonBId = "p5", Note = "Bruder von Falke", CreatedAt = Now });
        });
        var svc = new TimelineService(ctx.Factory);
        static string Text(IEnumerable<TimelineEntry> entries) => string.Join('|', entries.Select(e => $"{e.Title} {e.Detail} {e.Href}"));

        foreach (var (type, id) in new[] { (nameof(Case), "c0"), (nameof(Person), "p0") })
        {
            var hidden = Text(await svc.GetTimelineAsync(type, id, Viewer("dsc")));
            Assert.DoesNotContain("Falke", hidden, StringComparison.Ordinal);
            Assert.DoesNotContain("L5", hidden, StringComparison.Ordinal);
            Assert.DoesNotContain("/personen/p5", hidden, StringComparison.Ordinal);
            Assert.Contains("nicht verfügbare", hidden, StringComparison.Ordinal);

            var shown = Text(await svc.GetTimelineAsync(type, id, Viewer(OnList)));
            Assert.Contains("Falke", shown, StringComparison.Ordinal);
            Assert.Contains("L5", shown, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task The_chronicle_hides_records_and_covers_a_hidden_counterpart()
    {
        using var ctx = await SeededAsync(db =>
        {
            foreach (var level in Levels)
            {
                Log(db, nameof(Document), Id("d", level));
            }
            db.FactionMembers.Add(new FactionMember { Id = "m1", FactionId = "f0", PersonId = "p5" });
            db.AuditLogs.Add(new AuditLog
            {
                EntityType = nameof(FactionMember), EntityId = "m1", Action = AuditAction.Modified, Timestamp = Now,
                ChangesJson = """{"Role":{"alt":"","neu":"Waffenmeister"}}""",
            });
        });
        var svc = new GlobalChronikService(ctx.Factory, DbFanOutGate.Unbounded);
        var window = new ChronikQuery(Now.AddDays(-2), Now.AddDays(1), null, null);

        foreach (var viewer in new[] { "dsc", OnList, "ad" })
        {
            var events = (await svc.GetEventsAsync(window, Viewer(viewer))).Events;

            Assert.Equal(Expected(viewer, "d"), Sorted(events.Where(e => e.EntityType == nameof(Document)).Select(e => e.EntityId)));
            var member = Assert.Single(events, e => e.EntityType == nameof(Faction));
            if (viewer == "dsc")
            {
                Assert.Contains("nicht sichtbare Akte", member.Detail);
                Assert.Null(member.Changes);
            }
            else
            {
                Assert.Contains("Nadel Person L5", member.Detail);
            }
        }
    }

    // ---- informants ----

    [Fact]
    public async Task An_informant_edit_keeps_links_the_editor_cannot_see()
    {
        using var ctx = await SeededAsync(db =>
        {
            db.Users.Add(Seed.Agent("handler", Rank.SpecialAgent));
            db.Informants.Add(new Informant { Id = "i1", CaseNumber = "FIB-VP-1", PersonId = "p5", FactionId = "f5", HandlerId = "handler" });
        });
        var svc = new InformantService(ctx.Factory, Substitute.For<ICaseNumberService>());

        var shown = (await svc.GetDetailAsync("i1", Viewer("dsc")))!;
        Assert.Equal("FIB-VP-1", shown.Name);
        Assert.Null(shown.PersonId);
        Assert.Null(shown.FactionId);

        // the form as this viewer got it
        await svc.UpdateAsync("i1", new InformantInput(shown.Name, shown.PersonId, shown.FactionId, "neu",
            InformantReliability.B, InformantStatus.Active, "handler", null, null), Viewer("dsc"));

        await using (var db = ctx.NewContext())
        {
            var row = db.Informants.Single();
            Assert.Equal(("p5", "f5", "neu"), (row.PersonId, row.FactionId, row.Description));
            Assert.Null(row.RealName);
        }
        Assert.Equal("Nadel Person L5", (await svc.GetDetailAsync("i1", Viewer(OnList)))!.Name);
        // someone who sees them can still take them off
        await svc.UpdateAsync("i1", new InformantInput("Deckname", null, null, "neu",
            InformantReliability.B, InformantStatus.Active, "handler", null, null), Viewer(OnList));
        await using var after = ctx.NewContext();
        Assert.Equal((null, null), (after.Informants.Single().PersonId, after.Informants.Single().FactionId));
    }

    // ---- saved searches ----

    [Fact]
    public void A_changed_clearance_changes_the_stamp_of_a_watch()
    {
        static string Stamp(ClaimsPrincipalBuilder who) => SavedSearchRules.ScopeStamp(ViewerScope.From(who.Build()));
        ClaimsPrincipalBuilder Plain() => ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.SpecialAgent);

        var stamps = new[]
        {
            Stamp(Plain()),
            Stamp(Plain().WithGrant(ClearanceProgram.Rap, null)),
            Stamp(Plain().WithGrant(ClearanceProgram.Aap, null)),
            Stamp(Plain().WithDepartment(Department.Giu)),
            Stamp(Plain().WithDepartment(Department.Ciu)),
        };

        Assert.Equal(stamps.Length, stamps.Distinct(StringComparer.Ordinal).Count());
        // the column holds 64
        Assert.All(stamps, s => Assert.InRange(SavedSearchRules.RetryStamp(s).Length, 1, 64));
    }
}

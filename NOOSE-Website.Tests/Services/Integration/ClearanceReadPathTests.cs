using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Informants;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Data.Entities.Llm;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Data.Entities.Watchlist;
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
            db.LibraryFiles.Add(new LibraryFile
            {
                Id = Id("b", level), Title = $"Nadel Datei L{n}", OriginalName = "x.pdf", FileNameSaved = $"b{n}",
                ContentType = "application/pdf", SizeBytes = 1, CreatedAt = Now, SecrecyLevel = level,
            });
        }
        foreach (var (type, prefix) in AllTypes)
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

    /// <summary>The nine types; a library file cannot be linked.</summary>
    private static readonly (string Type, string Prefix)[] AllTypes = [.. Types, (nameof(LibraryFile), "b")];

    private static Warrant WarrantOn(string id, string personId, string? caseId = null) => new()
    {
        Id = id, CaseNumber = $"FIB-AN-{id}", Type = WarrantType.Arrest, Status = WarrantStatus.Signed,
        PersonId = personId, CaseId = caseId, Subject = "Wohnung", CreatedAt = Now,
    };

    // ---- search ----

    [Theory]
    [MemberData(nameof(Viewers))]
    public async Task Search_hides_restricted_levels_per_viewer(string viewer)
    {
        using var ctx = await SeededAsync();

        var results = await SearchTestHost.NewService(ctx).SearchAsync(new SearchCriteria { Text = "Nadel" }, Viewer(viewer));

        var hits = results.Groups.SelectMany(g => g.Hit).ToList();
        foreach (var (type, prefix) in AllTypes)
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

    [Theory]
    [InlineData(nameof(PersonDoc), "pd-sap")]
    [InlineData(nameof(Observation), "ob-sap")]
    [InlineData(nameof(Warrant), "w-sap")]
    public async Task A_link_cannot_be_made_relabelled_or_removed_from_a_hidden_entry(string type, string id)
    {
        using var ctx = await SeededAsync(db =>
        {
            db.PersonDocs.Add(new PersonDoc { Id = "pd-sap", PersonId = "p5", Timestamp = Now });
            db.Observations.Add(new Observation { Id = "ob-sap", PersonId = "p5", Start = Now });
            db.Warrants.Add(WarrantOn("w-sap", "p5"));
            db.Links.Add(new Link { Id = "l1", SourceType = type, SourceId = id, TargetType = nameof(Case), TargetId = "c0", Label = "alt" });
        });
        var svc = Links(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.CreateAsync(type, id, nameof(Faction), "f0", null, Viewer("sa-giu")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.UpdateLabelAsync("l1", "neu", Viewer("sa-giu")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.RemoveAsync("l1", Viewer("sa-giu")));
        await using (var db = ctx.NewContext())
        {
            Assert.Equal("alt", db.Links.Single().Label);
        }

        await svc.CreateAsync(type, id, nameof(Faction), "f0", null, Viewer(OnList));
        await svc.UpdateLabelAsync("l1", "neu", Viewer(OnList));
        await using var after = ctx.NewContext();
        Assert.Equal("neu", after.Links.Single(l => l.Id == "l1").Label);
        Assert.Equal(2, after.Links.Count());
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

    [Fact]
    public async Task A_followup_on_a_hidden_record_keeps_its_note_to_itself()
    {
        using var ctx = await SeededAsync(db => db.Followups.AddRange(
            new Followup { Id = "w-dsc", EntityType = nameof(Person), EntityId = "p5", ResponsibleAgentId = "dsc", DueAt = Now, Note = "Falke anrufen" },
            new Followup { Id = "w-list", EntityType = nameof(Person), EntityId = "p5", ResponsibleAgentId = OnList, DueAt = Now, Note = "Falke anrufen" }));
        async Task<CalendarEntry> For(string viewer) => Assert.Single(
            await new CalendarService(ctx.Factory).GetEntriesAsync(Now.AddDays(-1), Now.AddDays(1), Viewer(viewer), CalendarMode.My),
            e => e.Source == CalendarSource.Followup);

        Assert.Equal("Wiedervorlage fällig", (await For("dsc")).Title);
        var shown = (await For(OnList)).Title;
        Assert.Contains("Nadel Person L5", shown);
        Assert.Contains("Falke anrufen", shown);
    }

    [Fact]
    public async Task A_followup_keeps_its_note_while_the_record_is_only_unnamed()
    {
        using var ctx = await SeededAsync(db =>
        {
            // a ticket is named to nobody here, a trashed record to nobody at all
            db.Tickets.Add(new Ticket { Id = "t1", CaseNumber = "FIB-T-1", Subject = "Streifenkontrolle" });
            db.People.Add(Seed.Person("bin-sap", "Weg", p => { p.IsDeleted = true; p.SecrecyLevel = DocumentClassification.Sap; }));
            db.SapGrants.Add(new SapGrant { EntityType = nameof(Person), EntityId = "bin-sap", AgentId = OnList });
            foreach (var viewer in new[] { "sa-giu", OnList })
            {
                db.Followups.Add(new Followup { Id = $"t-{viewer}", EntityType = nameof(Ticket), EntityId = "t1", ResponsibleAgentId = viewer, DueAt = Now, Note = "Rückruf Bürger" });
                db.Followups.Add(new Followup { Id = $"p-{viewer}", EntityType = nameof(Person), EntityId = "bin-sap", ResponsibleAgentId = viewer, DueAt = Now, Note = "Falke anrufen" });
            }
        });
        async Task<string[]> For(string viewer) => Sorted(
            (await new CalendarService(ctx.Factory).GetEntriesAsync(Now.AddDays(-1), Now.AddDays(1), Viewer(viewer), CalendarMode.My))
            .Where(e => e.Source == CalendarSource.Followup).Select(e => e.Title));

        Assert.Equal(["Wiedervorlage fällig · Falke anrufen", "Wiedervorlage fällig · Rückruf Bürger"], await For(OnList));
        Assert.Equal(["Wiedervorlage fällig", "Wiedervorlage fällig · Rückruf Bürger"], await For("sa-giu"));
    }

    // ---- sources ----

    [Fact]
    public async Task A_source_keeps_its_title_when_the_target_is_only_in_the_trash()
    {
        using var ctx = await SeededAsync(db =>
        {
            foreach (var (id, level) in new[] { ("open", DocumentClassification.None), ("sap", DocumentClassification.Sap) })
            {
                db.People.Add(Seed.Person($"bin-{id}", id, p => { p.IsDeleted = true; p.SecrecyLevel = level; }));
                db.Sources.Add(new Source { Id = $"s-{id}", EntityType = nameof(Case), EntityId = "c0", Type = SourceType.Internal, TargetType = nameof(Person), TargetId = $"bin-{id}", Title = $"Titel {id}" });
            }
            db.SapGrants.Add(new SapGrant { EntityType = nameof(Person), EntityId = "bin-sap", AgentId = OnList });
        });
        var sources = new SourceService(ctx.Factory, Substitute.For<ISourcesStorageService>(), Substitute.For<INotificationService>());

        foreach (var (viewer, expected) in new[] { ("dsc", "nicht sichtbare Akte"), (OnList, "Titel sap") })
        {
            var scope = ViewerScope.From(Viewer(viewer));
            await using var db = ctx.NewContext();
            var map = await RecordsReference.ResolveAsync(db, [(nameof(Source), "s-open"), (nameof(Source), "s-sap")], viewer: scope);
            var listed = (await sources.GetForRecordAsync(nameof(Case), "c0", scope)).ToDictionary(s => s.Id, s => s.Title);

            // both readers agree
            Assert.Equal(("Titel open", expected), (map[(nameof(Source), "s-open")].Display, map[(nameof(Source), "s-sap")].Display));
            Assert.Equal(("Titel open", expected), (listed["s-open"], listed["s-sap"]));
        }
    }

    [Theory]
    [InlineData(SourceType.Internal, nameof(Person), "p5", "Nadel Person L5")]
    [InlineData(SourceType.Internal, nameof(Case), "c5", "Nadel Vorgang L5")]
    [InlineData(SourceType.Document, nameof(Document), "d5", "Nadel Dokument L5")]
    public async Task A_source_names_its_target_only_to_who_may_open_it(SourceType kind, string type, string id, string title)
    {
        using var ctx = await SeededAsync(db =>
        {
            db.Sources.Add(new Source
            {
                Id = "s1", EntityType = nameof(Case), EntityId = "c0", Type = kind, TargetType = type, TargetId = id,
                Title = title, Description = "Falke", CreatedAt = Now,
            });
            // no target, so nothing to hide
            db.Sources.Add(new Source { Id = "s2", EntityType = nameof(Case), EntityId = "c0", Type = SourceType.FreeText, Title = "Nadel offen", CreatedAt = Now });
            db.AuditLogs.Add(new AuditLog
            {
                EntityType = nameof(Source), EntityId = "s1", Action = AuditAction.Modified, Timestamp = Now,
                ChangesJson = $$"""{"Title":["{{title}}","{{title}} neu"]}""",
            });
            Log(db, nameof(Source), "s2");
        });
        var sources = new SourceService(ctx.Factory, Substitute.For<ISourcesStorageService>(), Substitute.For<INotificationService>());
        var window = new ChronikQuery(Now.AddDays(-2), Now.AddDays(1), null, null);

        foreach (var viewer in new[] { "dsc", OnList })
        {
            var user = Viewer(viewer);
            var sees = viewer == OnList;

            var listed = (await sources.GetForRecordAsync(nameof(Case), "c0", ViewerScope.From(user))).Single(s => s.Id == "s1");
            Assert.Equal(sees ? (title, "Falke", id) : ("nicht sichtbare Akte", null, null), (listed.Title, listed.Description, listed.TargetId));

            await using (var db = ctx.NewContext())
            {
                var map = await RecordsReference.ResolveAsync(db, [(nameof(Source), "s1")], viewer: ViewerScope.From(user));
                Assert.Equal(sees ? title : "nicht sichtbare Akte", map[(nameof(Source), "s1")].Display);
            }

            var timeline = (await new TimelineService(ctx.Factory).GetTimelineAsync(nameof(Case), "c0", user))
                .Where(e => e.Category == TimelineCategory.Source).Select(e => e.Title).ToList();
            Assert.Contains($"Quelle hinzugefügt: {(sees ? title : "nicht sichtbare Akte")}", timeline);
            Assert.Contains("Quelle hinzugefügt: Nadel offen", timeline);

            var events = (await new GlobalChronikService(ctx.Factory, DbFanOutGate.Unbounded).GetEventsAsync(window, user)).Events;
            var told = string.Join('|', events.Select(e => $"{e.Detail} {string.Join(',', (e.Changes ?? []).Select(c => $"{c.Alt} {c.New}"))}"));
            Assert.Equal(sees, told.Contains(title, StringComparison.Ordinal));
            Assert.Equal(!sees, told.Contains("nicht sichtbare Akte", StringComparison.Ordinal));
            Assert.Contains("Nadel offen", told);

            var hits = (await SearchTestHost.NewService(ctx).SearchAsync(new SearchCriteria { Text = "Nadel" }, user))
                .Groups.SelectMany(g => g.Hit).Where(h => h.Category == nameof(Source)).Select(h => h.Snippet).ToList();
            Assert.Equal(sees, hits.Contains(title));
            Assert.Contains("Nadel offen", hits);
        }

        // reading and pinning leave the stored target alone
        await sources.PinSetAsync("s1", true, Viewer("dsc"));
        await using var check = ctx.NewContext();
        var stored = check.Sources.Single(s => s.Id == "s1");
        Assert.Equal((title, "Falke", type, id, true), (stored.Title, stored.Description, stored.TargetType, stored.TargetId, stored.Pinned));
    }

    [Fact]
    public async Task The_change_log_hides_a_source_whose_target_is_hidden()
    {
        using var ctx = await SeededAsync(db =>
        {
            foreach (var (id, target) in new[] { ("to-open", "p0"), ("to-eap", "p1") })
            {
                db.Sources.Add(new Source { Id = id, EntityType = nameof(Case), EntityId = "c0", Type = SourceType.Internal, TargetType = nameof(Person), TargetId = target, Title = target });
                Log(db, nameof(Source), id);
            }
            db.Sources.Add(new Source { Id = "to-nothing", EntityType = nameof(Case), EntityId = "c0", Type = SourceType.FreeText, Title = "x" });
            Log(db, nameof(Source), "to-nothing");
        });

        var rows = (await new AuditLogQueryService(ctx.Factory).QueryChangesAsync(new AuditLogFilter(), Viewer("dsc"))).Rows;

        Assert.Equal(["to-nothing", "to-open"], Sorted(rows.Select(r => r.EntityId)));
    }

    // ---- leads ----

    [Fact]
    public async Task Shared_laws_and_docs_are_checked_in_one_query_each()
    {
        async Task<(int Commands, int Score)> RunAsync(int count)
        {
            using var ctx = new SqliteTestContext();
            using (var db = ctx.NewContext())
            {
                db.People.AddRange(Seed.Person("a", "A"), Seed.Person("b", "B"));
                for (var i = 0; i < count; i++)
                {
                    db.Laws.Add(new Law { Id = $"law{i}", Paragraph = $"§ {i}", Title = "x", LawBook = "StGB" });
                    db.PersonDocs.Add(new PersonDoc { Id = $"doc{i}", PersonId = "a", Timestamp = Now });
                    db.Observations.Add(new Observation { Id = $"ob{i}", PersonId = "a", Start = Now });
                    foreach (var person in new[] { "a", "b" })
                    {
                        db.Links.Add(new Link { SourceType = nameof(Person), SourceId = person, TargetType = nameof(Law), TargetId = $"law{i}" });
                        db.Links.Add(new Link { SourceType = nameof(Person), SourceId = person, TargetType = nameof(PersonDoc), TargetId = $"doc{i}" });
                        db.Links.Add(new Link { SourceType = nameof(Person), SourceId = person, TargetType = nameof(Observation), TargetId = $"ob{i}" });
                    }
                }
                db.SaveChanges();
            }
            var counter = new QueryCounter();
            var svc = new LeadService(counter.FactoryFor(ctx), new MemoryCache(new MemoryCacheOptions()));
            counter.Reset();
            var lead = (await svc.GetFeedAsync(Viewer("dsc"))).SelectMany(g => g.Leads).Single(l => l.Key == "LP|a|b");
            return (counter.Commands, lead.Score);
        }

        var few = await RunAsync(1);
        var many = await RunAsync(4);

        Assert.Equal((3, 12), (few.Score, many.Score));
        Assert.Equal(few.Commands, many.Commands);
    }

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
                foreach (var (type, prefix) in AllTypes)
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

        foreach (var (type, prefix) in AllTypes)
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
    public async Task An_entry_that_points_at_a_hidden_record_is_no_row_in_either_log()
    {
        using var ctx = await SeededAsync(db =>
        {
            void Both(string type, Action<string, string> add)
            {
                foreach (var (suffix, person) in new[] { ("open", "p0"), ("eap", "p1") })
                {
                    add($"{type}-{suffix}", person);
                    Log(db, type, $"{type}-{suffix}");
                    Read(db, type, $"{type}-{suffix}");
                }
            }
            Both(nameof(Informant), (id, p) => db.Informants.Add(new Informant { Id = id, CaseNumber = id, PersonId = p }));
            Both(nameof(InformantMeeting), (id, p) => db.InformantMeetings.Add(new InformantMeeting { Id = id, InformantId = p == "p0" ? "Informant-open" : "Informant-eap" }));
            Both(nameof(EvidenceEntry), (id, p) => db.EvidenceEntries.Add(new EvidenceEntry { Id = id, CaseNumber = id, OwnerType = nameof(Person), OwnerId = p, Timestamp = Now }));
            Both(nameof(AgentAbduction), (id, p) => db.AgentAbductions.Add(new AgentAbduction { Id = id, CaseNumber = id, PerpetratorType = nameof(Person), PerpetratorId = p, Timestamp = Now }));
            Both(nameof(AbductionCompromise), (id, p) => db.AbductionCompromises.Add(new AbductionCompromise { Id = id, AbductionId = "AgentAbduction-open", TargetType = nameof(Person), TargetId = p }));
            Both(nameof(TextImage), (id, p) => db.TextImages.Add(new TextImage { Id = id, EntityType = nameof(Person), EntityId = p, FileNameSaved = id, ContentType = "image/png" }));
            Both(nameof(PartnerShare), (id, p) => db.PartnerShares.Add(new PartnerShare { Id = id, EntityType = nameof(Person), EntityId = p, Agency = PartnerAgency.LSPD }));
            Both(nameof(PartnerUnitShare), (id, p) => db.PartnerUnitShares.Add(new PartnerUnitShare { Id = id, EntityType = nameof(Person), EntityId = p, PartnerUnitId = "u" }));
            Both(nameof(WatchlistEntry), (id, p) => db.Watchlists.Add(new WatchlistEntry { Id = id, AgentId = "x", EntityType = nameof(Person), EntityId = p }));
            Both(nameof(NooseiConversation), (id, p) => db.NooseiConversations.Add(new NooseiConversation { Id = id, AgentId = "x", Title = "x", AnchorEntityType = nameof(Person), AnchorEntityId = p }));
            Both(nameof(InvestigationPerson), (id, p) => db.InvestigationPeople.Add(new InvestigationPerson { Id = id, InvestigationId = "i", Name = p, PersonId = p }));
            Both(nameof(InvestigationInterrogation), (id, p) => db.InvestigationInterrogations.Add(new InvestigationInterrogation { Id = id, InvestigationId = "i", Name = p, InvestigationPersonId = p == "p0" ? "InvestigationPerson-open" : "InvestigationPerson-eap" }));
            Both(nameof(InvestigationLink), (id, p) => db.InvestigationLinks.Add(new InvestigationLink { Id = id, InvestigationId = "i", RecordType = nameof(Person), RecordId = p }));
            Both(nameof(EmergencyAlarm), (id, p) => db.EmergencyAlarms.Add(new EmergencyAlarm { Id = id, Situation = "x", OperationId = p == "p0" ? "o0" : "o1" }));
            Both(nameof(Warrant), (id, p) => db.Warrants.Add(WarrantOn(id, p)));
            // the case hides it as well
            db.Warrants.Add(WarrantOn("w-case", "p0", "c1"));
            Log(db, nameof(Warrant), "w-case");
            // a comment on an entry on a hidden person, a link to one, an export of one
            db.Comments.Add(new Comment { Id = "on-evidence", EntityType = nameof(EvidenceEntry), EntityId = "EvidenceEntry-eap", Text = "x" });
            Log(db, nameof(Comment), "on-evidence");
            db.Links.Add(new Link { Id = "to-warrant", SourceType = nameof(Case), SourceId = "c0", TargetType = nameof(Warrant), TargetId = "Warrant-eap" });
            Log(db, nameof(Link), "to-warrant");
            Read(db, "Export", "Warrant:Warrant-eap");
            // nobody behind them
            db.Informants.Add(new Informant { Id = "nameless", CaseNumber = "nameless", RealName = "x" });
            Log(db, nameof(Informant), "nameless");
            db.EvidenceEntries.Add(new EvidenceEntry { Id = "own-stock", CaseNumber = "own-stock", OwnerType = "NOOSE", Timestamp = Now });
            Log(db, nameof(EvidenceEntry), "own-stock");
            db.EmergencyAlarms.Add(new EmergencyAlarm { Id = "no-operation", Situation = "x" });
            Log(db, nameof(EmergencyAlarm), "no-operation");
        });
        string[] types =
        [
            nameof(Informant), nameof(InformantMeeting), nameof(EvidenceEntry), nameof(AgentAbduction), nameof(AbductionCompromise),
            nameof(TextImage), nameof(PartnerShare), nameof(PartnerUnitShare), nameof(WatchlistEntry), nameof(NooseiConversation),
            nameof(InvestigationPerson), nameof(InvestigationInterrogation), nameof(InvestigationLink), nameof(EmergencyAlarm), nameof(Warrant),
        ];
        var log = new AuditLogQueryService(ctx.Factory);

        var changes = (await log.QueryChangesAsync(new AuditLogFilter(), Viewer("dsc"))).Rows.Select(r => r.EntityId);
        var views = (await log.QueryAccessAsync(new AuditLogFilter(), Viewer("dsc"))).Rows.Select(r => r.EntityId);

        Assert.Equal(Sorted([.. types.Select(t => $"{t}-open"), "nameless", "own-stock", "no-operation"]), Sorted(changes));
        Assert.Equal(Sorted(types.Select(t => $"{t}-open")), Sorted(views));
        // the Board reads them all
        Assert.Equal((types.Length * 2) + 6, (await log.QueryChangesAsync(new AuditLogFilter(), Viewer("ad"))).TotalCount);
    }

    [Fact]
    public async Task What_is_gone_for_good_stays_out_of_the_log_and_the_hidden_list_costs_one_query()
    {
        using var ctx = await SeededAsync(db =>
        {
            // a cancelled food issue removes its entry; the comment and the rows stay behind
            Log(db, nameof(EvidenceEntry), "cancelled");
            db.Comments.Add(new Comment { Id = "on-cancelled", EntityType = nameof(EvidenceEntry), EntityId = "cancelled", Text = "x" });
            Log(db, nameof(Comment), "on-cancelled");
            Read(db, "Export", $"{nameof(EvidenceEntry)}:cancelled");
            Log(db, nameof(Person), "never-stored");
            Log(db, nameof(Person), "p0");
            Read(db, nameof(Person), "p0");
        });
        var counter = new QueryCounter();
        var log = new AuditLogQueryService(counter.FactoryFor(ctx));

        counter.Reset();
        var changes = await log.QueryChangesAsync(new AuditLogFilter(), Viewer("dsc"));
        // hidden ids, count, page
        Assert.Equal(3, counter.Commands);
        Assert.Equal("p0", Assert.Single(changes.Rows).EntityId);
        Assert.Equal("p0", Assert.Single((await log.QueryAccessAsync(new AuditLogFilter(), Viewer("dsc"))).Rows).EntityId);

        counter.Reset();
        Assert.Equal(4, (await log.QueryChangesAsync(new AuditLogFilter(), Viewer("ad"))).TotalCount);
        // nothing to load
        Assert.Equal(2, counter.Commands);
    }

    [Fact]
    public async Task A_record_history_leaves_out_hidden_members_and_links()
    {
        using var ctx = await SeededAsync(db =>
        {
            foreach (var (suffix, person) in new[] { ("open", "p0"), ("eap", "p1") })
            {
                db.PersonGroupMembers.Add(new PersonGroupMember { Id = $"m-{suffix}", PersonGroupId = "g5", PersonId = person });
                Log(db, nameof(PersonGroupMember), $"m-{suffix}");
                db.Links.Add(new Link { Id = $"l-{suffix}", SourceType = nameof(PersonGroup), SourceId = "g5", TargetType = nameof(Person), TargetId = person, Label = "Falke" });
                Log(db, nameof(Link), $"l-{suffix}");
            }
            Log(db, nameof(PersonGroup), "g5");
            // the reader is on the list, so its changes are theirs to see
            Log(db, nameof(SapGrant), "g5");
        });
        var groups = new PersonGroupService(ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IPersonService>(),
            Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>(), Substitute.For<IPersonGroupPhotoStorageService>(),
            Substitute.For<IRecencyService>(), new SapGrantService(ctx.Factory));

        var rows = await groups.GetHistoryAsync("g5", ViewerScope.From(Viewer(OnList)));

        Assert.Equal(["g5", "g5", "l-open", "m-open"], Sorted(rows.Select(r => r.EntityId)));
        Assert.Equal(6, (await groups.GetHistoryAsync("g5", ViewerScope.From(Viewer("ad")))).Count);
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
            // entries on the hidden person
            db.PersonDocs.Add(new PersonDoc { Id = "pd5", PersonId = "p5", Timestamp = Now });
            db.Warrants.Add(WarrantOn("w5", "p5"));
            db.Warrants.Add(WarrantOn("w-case", "p0", "c5"));
            foreach (var (type, id) in new[] { (nameof(PersonDoc), "pd5"), (nameof(Warrant), "w5"), (nameof(Warrant), "w-case") })
            {
                db.Links.Add(new Link { SourceType = nameof(Case), SourceId = "c0", TargetType = type, TargetId = id, Label = $"Falke {id}", CreatedAt = Now });
            }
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
            if (type == nameof(Case))
            {
                Assert.All(new[] { "pd5", "w5", "w-case" }, link => Assert.Contains($"Falke {link}", shown, StringComparison.Ordinal));
            }
        }
    }

    [Theory]
    [InlineData(nameof(Person), "p5")]
    [InlineData(nameof(PersonDoc), "pd5")]
    [InlineData(nameof(Observation), "ob5")]
    [InlineData(nameof(Warrant), "w5")]
    public async Task The_chronicle_and_the_change_log_drop_the_label_of_a_link_to_a_hidden_entry(string type, string id)
    {
        using var ctx = await SeededAsync(db =>
        {
            db.PersonDocs.Add(new PersonDoc { Id = "pd5", PersonId = "p5", Timestamp = Now });
            db.Observations.Add(new Observation { Id = "ob5", PersonId = "p5", Start = Now });
            db.Warrants.Add(WarrantOn("w5", "p5"));
            db.Links.Add(new Link { Id = "l1", SourceType = nameof(Case), SourceId = "c0", TargetType = type, TargetId = id, Label = "Falke" });
            db.AuditLogs.Add(new AuditLog
            {
                EntityType = nameof(Link), EntityId = "l1", Action = AuditAction.Modified, Timestamp = Now,
                ChangesJson = """{"Label":["","Falke"]}""",
            });
        });
        var svc = new GlobalChronikService(ctx.Factory, DbFanOutGate.Unbounded);
        var window = new ChronikQuery(Now.AddDays(-2), Now.AddDays(1), null, null);

        var hidden = Assert.Single((await svc.GetEventsAsync(window, Viewer("dsc"))).Events);
        Assert.Equal("mit nicht sichtbare Akte", hidden.Detail);
        Assert.Null(hidden.Changes);
        Assert.Contains("Falke", Assert.Single((await svc.GetEventsAsync(window, Viewer(OnList))).Events).Detail);

        var log = new AuditLogQueryService(ctx.Factory);
        Assert.Empty((await log.QueryChangesAsync(new AuditLogFilter(), Viewer("dsc"))).Rows);
        Assert.Single((await log.QueryChangesAsync(new AuditLogFilter(), Viewer("ad"))).Rows);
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
                ChangesJson = """{"Rank":["","Waffenmeister"]}""",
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
                Assert.Contains(member.Changes!, c => c.New == "Waffenmeister");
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

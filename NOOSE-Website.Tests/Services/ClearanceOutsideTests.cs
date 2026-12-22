using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NetCord.Rest;
using NOOSE_Website.Authorization;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Informants;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Data.Entities.Llm;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Requests;
using NOOSE_Website.Data.Entities.Watchlist;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services.WebPush;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Discord.Bot;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>What leaves the house: partners and the public read open records, a channel FAP too, a DM what its reader may see.</summary>
public sealed class ClearanceOutsideTests : IDisposable
{
    private const PartnerAgency Agency = PartnerAgency.LSPD;
    private const ulong Guild = 100000000000000001;

    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private static ClaimsPrincipal Board() => ClaimsPrincipalBuilder.Agent("board").WithRank(Rank.Director).WithCodename("Warden").Build();

    private static ClaimsPrincipal Field() => ClaimsPrincipalBuilder.Agent("field").WithRank(Rank.SpecialAgent).Build();

    public static TheoryData<DocumentClassification> Levels => new(Enum.GetValues<DocumentClassification>());

    public static TheoryData<DocumentClassification> EveryLevelButOpen
        => new(Enum.GetValues<DocumentClassification>().Where(l => l != DocumentClassification.None));

    private void AddPerson(string id, DocumentClassification level, string? name = null)
    {
        using var db = _ctx.NewContext();
        db.People.Add(Seed.Person(id, name ?? "Name " + id, p => p.SecrecyLevel = level));
        db.SaveChanges();
    }

    private void Raise(string id, DocumentClassification level)
    {
        using var db = _ctx.NewContext();
        db.People.Single(p => p.Id == id).SecrecyLevel = level;
        db.SaveChanges();
    }

    private void Share(string id, string type = nameof(Person))
    {
        using var db = _ctx.NewContext();
        db.PartnerShares.Add(new PartnerShare { EntityType = type, EntityId = id, Agency = Agency, IncludesChildren = true });
        db.SaveChanges();
    }

    private PartnerShareService Shares() => new(_ctx.Factory, Substitute.For<INotificationService>());

    // ---- partners ----

    [Fact]
    public async Task Partner_never_sees_fap()
    {
        AddPerson("open", DocumentClassification.None);
        AddPerson("fap", DocumentClassification.Fap);
        Share("open");
        Share("fap");
        await using var db = _ctx.NewContext();

        Assert.Equal(["open"], await db.People.OnlyPartnerVisible(db, Agency, "partner").Select(p => p.Id).ToListAsync());
        Assert.False(await PartnerVisibility.IsRecordVisibleToPartnerAsync(db, nameof(Person), "fap", Agency, "partner"));
        Assert.False(await Visibility.IsRecordVisibleAsync(db, nameof(Person), "fap", TestScopes.Partner(Agency)));
        // counts included
        var summary = (await Shares().GetTypeSummariesAsync(Agency)).Single(s => s.TypeKey == nameof(Person));
        Assert.Equal((1, 1), (summary.TotalRecords, summary.SharedRecords));
    }

    [Theory]
    [MemberData(nameof(EveryLevelButOpen))]
    public async Task A_shared_record_leaves_the_partner_the_moment_it_is_raised(DocumentClassification level)
    {
        AddPerson("p", DocumentClassification.None);
        Share("p");
        await using (var before = _ctx.NewContext())
        {
            Assert.True(await PartnerVisibility.IsRecordVisibleToPartnerAsync(before, nameof(Person), "p", Agency, "partner"));
        }

        Raise("p", level);

        await using var db = _ctx.NewContext();
        Assert.False(await PartnerVisibility.IsRecordVisibleToPartnerAsync(db, nameof(Person), "p", Agency, "partner"));
        Assert.Empty(await db.People.OnlyPartnerVisible(db, Agency, "partner").ToListAsync());
        Assert.False(await PartnerVisibility.IsChildVisibleToPartnerAsync(db, nameof(Person), "p", nameof(PersonPhoto), "x", Agency, "partner"));
    }

    [Fact]
    public async Task Partner_rule_release_matches_only_open()
    {
        using (var db = _ctx.NewContext())
        {
            db.PartnerReleaseRules.Add(new PartnerReleaseRule { Agency = Agency, EntityType = nameof(Person), Scope = PartnerRuleScope.BadFactionMembers });
            db.PartnerReleaseRules.Add(new PartnerReleaseRule { Agency = Agency, EntityType = nameof(Faction), Scope = PartnerRuleScope.All });
            db.Factions.Add(Seed.Faction("bad", configure: f => f.IsBadFaction = true));
            db.Factions.Add(Seed.Faction("bad-fap", configure: f => (f.IsBadFaction, f.SecrecyLevel) = (true, DocumentClassification.Fap)));
            db.People.Add(Seed.Person("open"));
            db.People.Add(Seed.Person("fap", configure: p => p.SecrecyLevel = DocumentClassification.Fap));
            db.People.Add(Seed.Person("eap", configure: p => p.SecrecyLevel = DocumentClassification.Leadership));
            db.People.Add(Seed.Person("in-fap-faction"));
            db.FactionMembers.AddRange(
                new FactionMember { FactionId = "bad", PersonId = "open", Rank = "x" },
                new FactionMember { FactionId = "bad", PersonId = "fap", Rank = "x" },
                new FactionMember { FactionId = "bad", PersonId = "eap", Rank = "x" },
                new FactionMember { FactionId = "bad-fap", PersonId = "in-fap-faction", Rank = "x" });
            db.SaveChanges();
        }
        await using var read = _ctx.NewContext();

        Assert.Equal(["open"], await read.People.OnlyPartnerVisible(read, Agency, "partner").Select(p => p.Id).ToListAsync());
        Assert.Equal(["bad"], await read.Factions.OnlyPartnerVisible(read, Agency, "partner").Select(f => f.Id).ToListAsync());
    }

    [Theory]
    [MemberData(nameof(EveryLevelButOpen))]
    public async Task A_record_on_any_level_takes_no_release_and_keeps_its_way_out(DocumentClassification level)
    {
        AddPerson("p", level);
        using (var db = _ctx.NewContext())
        {
            db.PersonDocs.Add(new PersonDoc { Id = "doc", PersonId = "p" });
            db.Comments.Add(new Comment { Id = "c", EntityType = nameof(PersonDoc), EntityId = "doc", Text = "Notiz" });
            db.SaveChanges();
        }
        Share("p");
        var service = Shares();

        foreach (var release in new Func<Task>[]
                 {
                     () => service.SetParentAsync(nameof(Person), "p", PartnerAgency.DoJ, true, false, Board()),
                     () => service.SetUnitAsync(nameof(Person), "p", PartnerUnits.DojSid, true, false, false, null, Board()),
                     () => service.SetValidUntilAsync(nameof(Person), "p", Agency, null, DateTime.UtcNow.AddDays(3), Board()),
                     () => service.SetChildAsync(nameof(PersonDoc), "doc", PartnerAgency.DoJ, true, Board()),
                     // two steps up
                     () => service.SetChildAsync(nameof(Comment), "c", PartnerAgency.DoJ, true, Board()),
                     () => service.RequestPartnerShareAsync(Board(), nameof(Person), "p", PartnerAgency.DoJ, null, false, "Grund"),
                 })
        {
            Assert.Equal(PartnerShareService.NotReleasable, (await Assert.ThrowsAsync<InvalidOperationException>(release)).Message);
        }
        Assert.Equal(0, await service.SetTypeAsync(nameof(Person), PartnerAgency.DoJ, true, true, Board()));

        // withdrawing always works
        await service.SetParentAsync(nameof(Person), "p", Agency, false, false, Board());
        await using var check = _ctx.NewContext();
        Assert.Empty(await check.PartnerShares.ToListAsync());
        Assert.Empty(await check.PartnerUnitShares.ToListAsync());
    }

    [Fact]
    public async Task A_request_for_a_hidden_record_and_for_a_missing_one_are_refused_alike()
    {
        AddPerson("eap", DocumentClassification.Leadership);
        var service = Shares();

        async Task<string> Refusal(string id) => (await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RequestPartnerShareAsync(Field(), nameof(Person), id, Agency, null, false, "Grund"))).Message;

        Assert.Equal(await Refusal("gibt-es-nicht"), await Refusal("eap"));
    }

    [Fact]
    public async Task A_stored_partner_request_follows_its_record_and_cannot_be_approved()
    {
        AddPerson("p", DocumentClassification.None, "Max Muster");
        using (var db = _ctx.NewContext())
        {
            db.Requests.Add(new Request
            {
                Id = "r", Type = RequestType.PartnerFreigabe, Status = RequestStatus.Requested, TargetType = nameof(Person), TargetId = "p",
                TargetDesignation = "Max Muster (FIB-P-1)", FreigabeAgency = Agency, Justification = "Grund",
            });
            db.SaveChanges();
        }
        var service = Shares();
        var requests = new RequestService(_ctx.Factory, Substitute.For<INotificationService>());
        var chief = ViewerScope.From(ClaimsPrincipalBuilder.Agent("sc").WithRank(Rank.SectionChief).Build());
        Assert.Single(await service.GetPendingPartnerShareRequestsAsync(chief));
        Assert.Equal(1, await requests.GetOpenCountAsync(chief));

        Raise("p", DocumentClassification.Leadership);

        Assert.Empty(await service.GetPendingPartnerShareRequestsAsync(chief));
        Assert.Equal(0, await requests.GetOpenCountAsync(chief));
        Assert.Single(await service.GetPendingPartnerShareRequestsAsync(TestScopes.Leader));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ApprovePartnerShareRequestAsync(Board(), "r", null));
        await using var check = _ctx.NewContext();
        Assert.Equal(RequestStatus.Requested, (await check.Requests.SingleAsync()).Status);
        Assert.Empty(await check.PartnerShares.ToListAsync());
    }

    [Fact]
    public async Task A_partners_bell_forgets_the_name_of_a_record_no_longer_released()
    {
        AddPerson("p", DocumentClassification.None, "Max Muster");
        Share("p");
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("partner", configure: a => a.PartnerAgency = Agency));
            db.Notifications.Add(new Notification
            {
                RecipientId = "partner", Type = NotificationType.RequestDecided, Title = "Max Muster ist freigegeben", Href = "/personen/p",
            });
            db.SaveChanges();
        }
        var partner = ClaimsPrincipalBuilder.Agent("partner").AsPartner(Agency, PartnerRank.Member).Build();
        var bell = Bell(out _, out _);
        Assert.Contains("Max Muster", Assert.Single(await bell.GetOwnAsync(partner)).Title);

        Raise("p", DocumentClassification.Fap);

        var line = Assert.Single(await bell.GetOwnAsync(partner));
        Assert.DoesNotContain("Muster", line.Title);
        Assert.Null(line.Href);
        // shown differently, stored as it was
        await using var check = _ctx.NewContext();
        Assert.Contains("Max Muster", (await check.Notifications.SingleAsync()).Title);
    }

    [Fact]
    public async Task A_suspect_above_the_readers_clearance_leaves_the_investigation_for_them()
    {
        AddPerson("open", DocumentClassification.None);
        AddPerson("p", DocumentClassification.Fap);
        using (var db = _ctx.NewContext())
        {
            db.Users.AddRange(Seed.Agent("field", Rank.SpecialAgent), Seed.Agent("sid", configure: a =>
            {
                a.PartnerAgency = PartnerAgency.DoJ;
                a.PartnerUnitId = PartnerUnits.DojSid;
            }));
            db.Investigations.Add(new Investigation { Id = "inv", Title = "Akte", CaseNumber = "FIB-ER-2026-0001" });
            db.InvestigationParticipants.AddRange(
                new InvestigationParticipant { InvestigationId = "inv", AgentId = "field", Role = InvestigationRole.Lead },
                new InvestigationParticipant { InvestigationId = "inv", AgentId = "sid", Role = InvestigationRole.Lead });
            db.InvestigationPeople.AddRange(
                new InvestigationPerson { Id = "s-open", InvestigationId = "inv", Name = "Offen", PersonId = "open" },
                new InvestigationPerson { Id = "s-free", InvestigationId = "inv", Name = "Ohne Akte" },
                new InvestigationPerson { Id = "s-closed", InvestigationId = "inv", Name = "Verdeckt", PersonId = "p" });
            db.InvestigationInterrogations.AddRange(
                new InvestigationInterrogation { Id = "v-closed", InvestigationId = "inv", Name = "Verdeckt", InvestigationPersonId = "s-closed" },
                new InvestigationInterrogation { Id = "v-open", InvestigationId = "inv", Name = "Offen", InvestigationPersonId = "s-open" });
            db.SaveChanges();
        }
        var service = new InvestigationService(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<INotificationService>(),
            Substitute.For<IInvestigationPhotoStorageService>());
        var partner = ClaimsPrincipalBuilder.Agent("sid").AsPartnerUnit(PartnerAgency.DoJ, PartnerUnits.DojSid).Build();

        // FAP: the house reads it, the partner agency does not, not even as lead of the file
        Assert.Equal(3, (await service.GetAsync("inv", Field()))!.People.Count);
        var outside = (await service.GetAsync("inv", partner))!;
        Assert.Equal(["s-free", "s-open"], outside.People.Select(p => p.Id).Order());
        Assert.Equal(["v-open"], outside.Interrogations.Select(v => v.Id));
        await using (var db = _ctx.NewContext())
        {
            // no name oracle in the picker
            Assert.Empty(await InvestigationReferences.CandidatesAsync(db, "Verdeckt", ViewerScope.From(partner), "inv"));
            Assert.NotEmpty(await InvestigationReferences.CandidatesAsync(db, "Verdeckt", ViewerScope.From(Field()), "inv"));
        }
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.DeleteEntryAsync("inv", nameof(InvestigationInterrogation), "v-closed", partner));

        Raise("p", DocumentClassification.Leadership);

        Assert.Equal(2, (await service.GetAsync("inv", Field()))!.People.Count);
    }

    [Fact]
    public async Task Releasing_a_hidden_record_and_a_missing_one_is_refused_alike()
    {
        AddPerson("eap", DocumentClassification.Leadership);
        using (var db = _ctx.NewContext())
        {
            db.PersonDocs.Add(new PersonDoc { Id = "doc", PersonId = "eap" });
            db.SaveChanges();
        }
        var chief = ClaimsPrincipalBuilder.Agent("sc").WithRank(Rank.SectionChief).Build();
        var service = Shares();

        foreach (var release in new Func<Task>[]
                 {
                     () => service.SetParentAsync(nameof(Person), "eap", Agency, true, false, chief),
                     () => service.SetParentAsync(nameof(Person), "gibt-es-nicht", Agency, true, false, chief),
                     () => service.SetChildAsync(nameof(PersonDoc), "doc", Agency, true, chief),
                     () => service.SetChildAsync(nameof(PersonDoc), "gibt-es-nicht", Agency, true, chief),
                     () => service.SetValidUntilAsync(nameof(Person), "eap", Agency, null, null, chief),
                     () => service.SetValidUntilAsync(nameof(Person), "gibt-es-nicht", Agency, null, null, chief),
                 })
        {
            Assert.Equal(PartnerShareService.NotReleasable, (await Assert.ThrowsAsync<InvalidOperationException>(release)).Message);
        }
        await using var check = _ctx.NewContext();
        Assert.Empty(await check.PartnerShares.ToListAsync());
    }

    [Fact]
    public async Task A_partners_bell_asks_once_per_type_however_many_records_it_names()
    {
        using (var db = _ctx.NewContext())
        {
            for (var i = 0; i < 8; i++)
            {
                db.People.Add(Seed.Person($"p{i}"));
                db.Notifications.Add(new Notification
                {
                    RecipientId = "partner", Type = NotificationType.RequestDecided, Title = $"Akte {i}", Href = $"/personen/p{i}",
                });
            }
            db.SaveChanges();
        }
        Share("p0");
        var counter = new CountingCommandInterceptor();
        var bell = Bell(out _, out _, new TestDbContextFactory(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_ctx.Connection).AddInterceptors(counter).Options));

        var lines = await bell.GetOwnAsync(ClaimsPrincipalBuilder.Agent("partner").AsPartner(Agency, PartnerRank.Member).Build());

        Assert.Equal("/personen/p0", Assert.Single(lines, l => l.Href is not null).Href);
        // the list and the people
        Assert.Equal(2, counter.Commands.Count);
    }

    [Fact]
    public async Task Closed_suspects_take_no_slot_in_the_investigation_picker()
    {
        AddPerson("eap", DocumentClassification.Leadership);
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("sc", Rank.SectionChief));
            db.Investigations.Add(new Investigation { Id = "inv", Title = "Akte", CaseNumber = "FIB-ER-2026-0001" });
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            db.InvestigationPeople.Add(new InvestigationPerson { Id = "s-open", InvestigationId = "inv", Name = "Muster offen", CreatedAt = start });
            db.InvestigationInterrogations.Add(new InvestigationInterrogation
            {
                Id = "v-open", InvestigationId = "inv", Name = "Muster offen", InvestigationPersonId = "s-open", CreatedAt = start,
            });
            // newer, and more than one page
            for (var i = 1; i <= 15; i++)
            {
                db.InvestigationPeople.Add(new InvestigationPerson
                {
                    Id = $"s{i}", InvestigationId = "inv", Name = "Muster zu", PersonId = "eap", CreatedAt = start.AddDays(i),
                });
                db.InvestigationInterrogations.Add(new InvestigationInterrogation
                {
                    Id = $"v{i}", InvestigationId = "inv", Name = "Muster zu", InvestigationPersonId = $"s{i}", CreatedAt = start.AddDays(i),
                });
            }
            db.SaveChanges();
        }
        await using var read = _ctx.NewContext();
        var chief = ViewerScope.From(ClaimsPrincipalBuilder.Agent("sc").WithRank(Rank.SectionChief).Build());

        var hits = await InvestigationReferences.CandidatesAsync(read, "Muster", chief, "inv");

        Assert.Equal(["s-open", "v-open"], hits.Select(h => h.Id).Order());
    }

    [Fact]
    public async Task An_own_request_keeps_its_row_but_not_the_name_of_a_record_raised_later()
    {
        AddPerson("p", DocumentClassification.None, "Max Muster");
        using (var db = _ctx.NewContext())
        {
            db.Requests.AddRange(
                new Request
                {
                    Id = "r", Type = RequestType.Upgrade, Status = RequestStatus.Requested, TargetType = nameof(Person), TargetId = "p",
                    TargetDesignation = "Max Muster (FIB-P-1)", Justification = "Grund", CreatedById = "field",
                },
                new Request
                {
                    Id = "own-words", Type = RequestType.PartnerAnfrage, Status = RequestStatus.Approved, TargetType = nameof(Person),
                    TargetId = "p", TargetDesignation = "Wer ist Max?", Justification = "Grund", CreatedById = "field",
                });
            db.SaveChanges();
        }
        var requests = new RequestService(_ctx.Factory, Substitute.For<INotificationService>());
        async Task<string?> Name(string id, ViewerScope scope) => (await requests.GetMyAsync("field", scope)).Single(r => r.Id == id).TargetDesignation;
        Assert.Equal("Max Muster (FIB-P-1)", await Name("r", TestScopes.Field("field")));

        Raise("p", DocumentClassification.Leadership);

        Assert.Equal(SourceVisibility.HiddenTarget, await Name("r", TestScopes.Field("field")));
        Assert.Equal("Wer ist Max?", await Name("own-words", TestScopes.Field("field")));
        Assert.Equal("Max Muster (FIB-P-1)", await Name("r", TestScopes.Leader));
    }

    // ---- public ----

    private PressReleaseService Press(IMemoryCache cache) => new(_ctx.Factory, new PublicModuleService(_ctx.Factory, cache),
        Substitute.For<ICaseNumberService>(), Substitute.For<IDiscordWebhookService>(), cache);

    /// <summary>A captured notice of this person, the release that quotes it, and a citizen's tip and objection to it.</summary>
    private async Task SeedNoticeTrailAsync(string personId)
    {
        await using var db = _ctx.NewContext();
        await PublicModuleSeeder.SeedAsync(db);
        (await db.OeffentlicheModule.SingleAsync(m => m.Key == PublicModules.Press)).IsEnabled = true;
        db.OeffentlicheFahndungen.Add(new OeffentlicheFahndung
        {
            Id = "w", PersonId = personId, CaseNumber = "FIB-FA-2026-0007", DisplayName = "Max Muster", Status = PublicWantedStatus.Gefasst,
        });
        db.Pressemitteilungen.Add(new Pressemitteilung
        {
            Id = "pm", CaseNumber = "FIB-PM-2026-0001", Status = PressReleaseStatus.Veroeffentlicht, PublishedAt = DateTime.UtcNow,
            Title = "Gefasst: Max Muster", ContentTitle = "Gefasst: Max Muster", ContentTeaser = "Zur Ausschreibung FIB-FA-2026-0007.",
        });
        db.BuergerProfile.Add(new BuergerProfil { Id = "cit-p", UserId = "cit", FirstName = "Max", LastName = "Muster" });
        db.Hinweise.Add(new Hinweis { Id = "h", CaseNumber = "FIB-H-2026-0001", CitizenProfileId = "cit-p", WantedId = "w", Text = "Gesehen." });
        db.FahndungEinsprueche.Add(new FahndungEinspruch
        {
            Id = "e", CaseNumber = "FIB-EI-2026-0001", CitizenProfileId = "cit-p", WantedId = "w", Text = "Das bin ich nicht.",
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task A_merge_into_a_restricted_file_closes_what_still_points_at_the_source()
    {
        AddPerson("src", DocumentClassification.None, "Max Muster");
        AddPerson("dst", DocumentClassification.Leadership, "Moritz Muster");
        await SeedNoticeTrailAsync("src");
        var user = Substitute.For<ICurrentUserService>();
        var info = new CurrentUserInfo("board", "Warden", false, false, false);
        user.Get().Returns(info);
        user.GetAsync().Returns(info);
        // the trash instead of a hard delete
        var factory = new TestDbContextFactory(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_ctx.Connection)
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.AmbientTransactionWarning))
            .AddInterceptors(new AuditSaveChangesInterceptor(user)).Options);
        var (wanted, cache) = Wanted(_ctx);
        var press = Press(cache);
        var citizen = ClaimsPrincipalBuilder.Agent("cit").WithStatus(AgentStatus.Civilian).Build();
        var modules = new PublicModuleService(_ctx.Factory, cache);
        var tips = new TipService(_ctx.Factory, modules, new BuergerService(_ctx.Factory), wanted, Substitute.For<ICaseNumberService>(),
            Substitute.For<ITipAttachmentStorageService>(), Substitute.For<INotificationService>(), new TipPriorityService(_ctx.Factory),
            new PublicTemplateService(_ctx.Factory), Substitute.For<IDiscordWebhookService>(), new TipsBroadcaster());
        var objections = new ObjectionService(_ctx.Factory, modules, new BuergerService(_ctx.Factory), Substitute.For<ICaseNumberService>(),
            Substitute.For<INotificationService>(), wanted, Substitute.For<ICaseService>());
        Assert.Single((await press.GetPublishedAsync()).Cards);
        Assert.Equal("Max Muster", Assert.Single(await tips.GetOwnAsync(citizen)).WantedDisplayName);
        Assert.Equal("Max Muster", Assert.Single(await objections.GetOwnAsync(citizen)).WantedDisplayName);

        await new PersonMergeService(factory, wanted, new SapGrantService(factory)).MergeAsync("src", "dst", Board());

        await using (var db = _ctx.NewContext())
        {
            var source = await db.People.IgnoreQueryFilters().SingleAsync(p => p.Id == "src");
            Assert.Equal((true, DocumentClassification.Leadership), (source.IsDeleted, source.SecrecyLevel));
        }
        Assert.Empty((await press.GetPublishedAsync()).Cards);
        Assert.Null(await press.GetByCaseNumberAsync("FIB-PM-2026-0001"));
        Assert.Equal(PublicNoticeNames.ForCitizen, Assert.Single(await tips.GetOwnAsync(citizen)).WantedDisplayName);
        Assert.Equal(PublicNoticeNames.ForCitizen, Assert.Single(await objections.GetOwnAsync(citizen)).WantedDisplayName);
    }

    [Fact]
    public async Task Retracting_for_a_record_drops_the_press_snapshot_too()
    {
        AddPerson("p", DocumentClassification.None, "Max Muster");
        await SeedNoticeTrailAsync("p");
        var (wanted, cache) = Wanted(_ctx);
        var press = Press(cache);
        Assert.Single((await press.GetPublishedAsync()).Cards);

        Raise("p", DocumentClassification.Fap);
        // still the snapshot
        Assert.Single((await press.GetPublishedAsync()).Cards);
        await wanted.RetractForRecordAsync("p", "Akte eingestuft.", Board());

        Assert.Empty((await press.GetPublishedAsync()).Cards);
    }

    private static (PublicWantedService Service, IMemoryCache Cache) Wanted(SqliteTestContext ctx)
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var caseNumbers = Substitute.For<ICaseNumberService>();
        caseNumbers.NextAsync(Arg.Any<NOOSE_Website.Data.AppDbContext>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => $"FIB-{ci.ArgAt<string>(1)}-2026-0001");
        var service = new PublicWantedService(ctx.Factory, new PublicModuleService(ctx.Factory, cache), caseNumbers,
            Substitute.For<IFileStorageService>(), Substitute.For<IPublicWantedPhotoStorageService>(), Substitute.For<INotificationService>(),
            new TipPriorityService(ctx.Factory), Substitute.For<IDiscordWebhookService>(), Substitute.For<IPressReleaseService>(), cache);
        return (service, cache);
    }

    [Fact]
    public async Task Public_wanted_hides_fap()
    {
        using (var db = _ctx.NewContext())
        {
            await PublicModuleSeeder.SeedAsync(db);
            (await db.OeffentlicheModule.SingleAsync(m => m.Key == PublicModules.Wanted)).IsEnabled = true;
            db.People.Add(Seed.Person("p", "Max Muster", p => (p.WantedReason, p.ThreatScore) = ("Verdacht auf Waffenhandel", 80)));
            await db.SaveChangesAsync();
        }
        var (service, cache) = Wanted(_ctx);
        var id = await service.CreateDraftFromPersonAsync("p", Board());
        await service.PublishAsync(id, null, Board());
        // the board is cached now
        Assert.Single((await service.GetBoardAsync()).Cards);

        Raise("p", DocumentClassification.Fap);
        // only the snapshot expires: the notice row is untouched
        cache.Remove("OeffentlicheFahndungen");

        Assert.Empty((await service.GetBoardAsync()).Cards);
        await using (var db = _ctx.NewContext())
        {
            Assert.Equal(PublicWantedStatus.Veroeffentlicht, (await db.OeffentlicheFahndungen.SingleAsync()).Status);
        }
        await service.RetractAsync(id, "Test", Board());
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.PublishAsync(id, null, Board()));
    }

    // ---- channels ----

    [Theory]
    [MemberData(nameof(Levels))]
    public async Task Channel_share_refuses_every_level_but_open_and_fap(DocumentClassification level)
    {
        AddPerson("p", level);
        using (var db = _ctx.NewContext())
        {
            db.SystemSettings.AddRange(
                new SystemSetting { Key = SystemSettingKeys.DiscordEnabled, Value = "true" },
                new SystemSetting
                {
                    Key = SystemSettingKeys.DiscordShareChannels,
                    Value = ChannelShareRules.Serialize([new StoredShareChannel("ch", "Ermittlungen",
                        "https://discord.com/api/webhooks/123456789012345678/abcDEF-ghi_jkl")]),
                });
            db.SaveChanges();
        }
        var discord = Substitute.For<IDiscordWebhookService>();
        discord.PushToShareChannelAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new ChannelShareService(_ctx.Factory, discord, Substitute.For<IAccessLogService>(), cache,
            new ChannelShareQuota(TimeProvider.System));

        Task Post() => service.ShareAsync(new ChannelShareRequest(nameof(Person), "p", "ch", null), Board());

        if (level is DocumentClassification.None or DocumentClassification.Fap)
        {
            await Post();
            await discord.ReceivedWithAnyArgs(1).PushToShareChannelAsync(default!, default!, default);
            return;
        }
        Assert.Equal(ChannelShareRules.Refused, (await Assert.ThrowsAsync<InvalidOperationException>(Post)).Message);
        await discord.DidNotReceiveWithAnyArgs().PushToShareChannelAsync(default!, default!, default);
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public async Task On_a_server_the_bot_reads_open_and_fap_only_even_for_the_board(DocumentClassification level)
    {
        AddPerson("p", level);
        await using var db = _ctx.NewContext();

        var guild = Actor(Board(), Guild);
        var direct = Actor(Board(), null);

        var expected = level is DocumentClassification.None or DocumentClassification.Fap;
        Assert.Equal(expected, await Visibility.IsRecordVisibleAsync(db, nameof(Person), "p", ViewerScope.From(guild.Principal)));
        Assert.True(await Visibility.IsRecordVisibleAsync(db, nameof(Person), "p", ViewerScope.From(direct.Principal)));
    }

    [Fact]
    public async Task On_a_server_an_admin_without_a_rank_keeps_fap()
    {
        AddPerson("fap", DocumentClassification.Fap);
        AddPerson("eap", DocumentClassification.Leadership);
        await using var db = _ctx.NewContext();
        var guild = ViewerScope.From(Actor(ClaimsPrincipalBuilder.Agent("admin").AsAdmin().Build(), Guild).Principal);

        Assert.Equal(["fap"], await db.People.OnlyVisible(db, guild).Select(p => p.Id).ToListAsync());
    }

    /// <summary>One restricted person, and their name in everything the viewer or the house has written about them.</summary>
    private async Task SeedTextsAboutAsync(string name)
    {
        AddPerson("eap", DocumentClassification.Leadership, name);
        await SeedNoticeTrailAsync("eap");
        var now = DateTime.UtcNow;
        await using var db = _ctx.NewContext();
        db.Users.Add(Seed.Agent("board", Rank.Director));
        db.Notifications.AddRange(
            new Notification { RecipientId = "board", Type = NotificationType.RecordModified, Title = $"{name} geändert", Href = "/personen/eap" },
            new Notification
            {
                RecipientId = "board", Type = NotificationType.PublicWantedExpired,
                Title = $"Ausschreibung abgelaufen: {name} (FIB-FA-2026-0007)", Href = "/fahndung?tab=oeffentlich",
            });
        (await db.Pressemitteilungen.SingleAsync()).Title = $"Gefasst: {name}";
        (await db.Pressemitteilungen.SingleAsync()).Teaser = "Zur Ausschreibung FIB-FA-2026-0007.";
        db.NooseiConversations.Add(new NooseiConversation { AgentId = "board", Title = $"Wer ist {name}?", LastMessageAt = now });
        db.LlmRequests.Add(new LlmRequestLog { AgentId = "board", CreatedAt = now, Feature = LlmFeature.Chat, Prompt = $"Wer ist {name}?", Success = true });
        db.SavedSearch.Add(new SavedSearch { AgentId = "board", Name = name, SearchParameterJson = "{}" });
        db.GraphCanvasLayouts.Add(new GraphCanvasLayout { AgentId = "board", Name = name, LayoutJson = "{}" });
        db.Textbausteine.Add(new TextSnippet { AgentId = "board", Name = name, Text = name });
        db.Watchlists.Add(new WatchlistEntry { AgentId = "board", EntityType = nameof(Person), EntityId = "eap" });
        db.Comments.Add(new Comment { EntityType = nameof(Person), EntityId = "eap", Text = name });
        db.Followups.Add(new Followup { EntityType = nameof(Person), EntityId = "eap", Note = name, DueAt = now });
        db.Requests.Add(new Request
        {
            Type = RequestType.Upgrade, Status = RequestStatus.Requested, TargetType = nameof(Person), TargetId = "eap",
            TargetDesignation = name, Justification = name, CreatedById = "board",
        });
        db.Informants.Add(new Informant { Id = "i", CaseNumber = "FIB-VP-1", PersonId = "eap", Description = name });
        db.InformantMeetings.Add(new InformantMeeting { InformantId = "i", Content = name, MeetingDate = now });
        db.EvidenceEntries.Add(new EvidenceEntry { CaseNumber = "FIB-AS-1", OwnerType = nameof(Person), OwnerId = "eap", Notes = name, Timestamp = now });
        db.AgentAbductions.Add(new AgentAbduction
        {
            CaseNumber = "FIB-E-1", PerpetratorType = nameof(Person), PerpetratorId = "eap", Location = "bei " + name, Timestamp = now,
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task A_search_in_a_channel_finds_no_stored_text_about_a_restricted_record()
    {
        await SeedTextsAboutAsync("Emil Eapwald");
        var search = SearchTestHost.NewService(_ctx);
        var criteria = new SearchCriteria { Text = "Eapwald", Fuzzy = true };

        var inDm = await search.SearchAsync(criteria, Actor(Board(), null).Principal);
        var inChannel = await search.SearchAsync(criteria, Actor(Board(), Guild).Principal);

        // each of them does hold the name
        foreach (var category in new[]
                 {
                     nameof(Person), nameof(Notification), nameof(Pressemitteilung), nameof(NooseiConversation), nameof(LlmRequestLog),
                     nameof(SavedSearch), nameof(GraphCanvasLayout), nameof(TextSnippet), nameof(WatchlistEntry), nameof(Comment),
                     nameof(Followup), nameof(Request), nameof(Informant), nameof(InformantMeeting), nameof(EvidenceEntry), nameof(AgentAbduction),
                 })
        {
            Assert.Contains(inDm.Groups, g => g.Category == category && g.Hit.Count > 0);
        }
        Assert.Empty(inChannel.Groups.SelectMany(g => g.Hit).Select(h => $"{h.Category}: {h.Title}"));

        // and the page the bot prints
        var scratch = new BotScratch(new MemoryCache(new MemoryCacheOptions()));
        var call = Call(Board(), Guild);
        var page = await Commands(Substitute.For<IPersonService>(), search, scratch)
            .SearchPageAsync(scratch.Put(new RecordCommands.SearchState(call.AgentId, "Eapwald")), 0, null, call);
        Assert.DoesNotContain("Emil", TextOf(page));
    }

    [Fact]
    public async Task A_notice_of_a_record_raised_later_is_no_hit_on_the_site_either()
    {
        AddPerson("p", DocumentClassification.None, "Max Muster");
        using (var db = _ctx.NewContext())
        {
            // more hidden lines than one page holds
            AddLines(db, "/personen/p", "Max Muster geändert", 120, DateTime.UtcNow);
            AddLines(db, "/aufgaben/1", "Aufgabe Muster", 1, DateTime.UtcNow.AddDays(-1));
            db.SaveChanges();
        }
        Raise("p", DocumentClassification.Leadership);

        var hits = (await SearchTestHost.NewService(_ctx).SearchAsync(new SearchCriteria { Text = "Muster" }, Field()))
            .Groups.Where(g => g.Category == nameof(Notification)).SelectMany(g => g.Hit);

        Assert.Equal("Aufgabe Muster", Assert.Single(hits).Title);

        static void AddLines(AppDbContext db, string href, string title, int count, DateTime at)
        {
            for (var i = 0; i < count; i++)
            {
                db.Notifications.Add(new Notification
                {
                    RecipientId = "field", Type = NotificationType.RecordModified, Title = title, Href = href, CreatedAt = at.AddSeconds(-i),
                });
            }
        }
    }

    [Fact]
    public async Task On_a_server_a_seat_on_the_sap_list_does_not_open_the_record()
    {
        AddPerson("p", DocumentClassification.Sap);
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("field", Rank.SpecialAgent));
            db.SapGrants.Add(new SapGrant { EntityType = nameof(Person), EntityId = "p", AgentId = "field", GrantedAt = DateTime.UtcNow });
            db.SaveChanges();
        }
        await using var read = _ctx.NewContext();
        var guild = ViewerScope.From(Actor(Field(), Guild).Principal);
        var direct = ViewerScope.From(Actor(Field(), null).Principal);

        Assert.False(await Visibility.IsRecordVisibleAsync(read, nameof(Person), "p", guild));
        Assert.Empty(await read.People.OnlyVisible(read, guild).ToListAsync());
        Assert.False(guild.CanSee(DocumentClassification.Sap, onSapList: true));
        Assert.True(await Visibility.IsRecordVisibleAsync(read, nameof(Person), "p", direct));
        // no shared cache row between the two
        Assert.NotEqual(guild.RecordKey, direct.RecordKey);
    }

    [Fact]
    public async Task Link_preview_of_sap_record_shows_only_placeholder()
    {
        AddPerson("p", DocumentClassification.Sap, "Sven Sapling");
        string number;
        using (var db = _ctx.NewContext())
        {
            number = db.People.Single().CaseNumber;
        }
        var people = Substitute.For<IPersonService>();
        var commands = Commands(people, Substitute.For<ISearchService>());

        var reply = await commands.PreviewAsync(nameof(Person), "p", Call(Board(), Guild));

        Assert.False(reply.IsError);
        Assert.Equal("Eingestufte Akte", TextOf(reply).Trim());
        Assert.DoesNotContain(number, TextOf(reply));
        Assert.Empty(reply.Files);
        await people.DidNotReceiveWithAnyArgs().GetDetailAsync(default!, default, default);

        // whoever may not open it gets no preview, as for a link to nothing
        Assert.True((await commands.PreviewAsync(nameof(Person), "p", Call(Field(), Guild))).IsError);
        Assert.True((await commands.PreviewAsync(nameof(Person), "gibt-es-nicht", Call(Board(), Guild))).IsError);
    }

    [Fact]
    public async Task A_result_page_is_searched_again_so_a_raised_record_is_gone_on_the_next_click()
    {
        var search = Substitute.For<ISearchService>();
        var hit = new SearchHit(nameof(Person), "p", "Max Muster", string.Empty, "FIB-P-1");
        search.SearchAsync(Arg.Any<SearchCriteria>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(
            new SearchResults([new SearchResultGroup(nameof(Person), "Personen", [hit])], 1, [], [], 1, TimeSpan.Zero), SearchResults.None);
        var scratch = new BotScratch(new MemoryCache(new MemoryCacheOptions()));
        var commands = Commands(Substitute.For<IPersonService>(), search, scratch);
        var call = Call(Board(), Guild);
        var key = scratch.Put(new RecordCommands.SearchState(call.AgentId, "Muster"));

        Assert.Contains("Max Muster", TextOf(await commands.SearchPageAsync(key, 0, null, call)));
        Assert.DoesNotContain("Max Muster", TextOf(await commands.SearchPageAsync(key, 0, null, call)));
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public async Task A_channel_post_links_a_record_only_on_a_level_the_channel_may_read(DocumentClassification level)
    {
        AddPerson("p", level);
        await using var db = _ctx.NewContext();

        var href = await LinkedRecords.ForChannelAsync(db, "/personen/p?tab=akte");

        Assert.Equal(level is DocumentClassification.None or DocumentClassification.Fap ? "/personen/p?tab=akte" : null, href);
        // anything but a record stays
        Assert.Equal("/aufgaben/1", await LinkedRecords.ForChannelAsync(db, "/aufgaben/1"));
    }

    // ---- direct messages ----

    [Fact]
    public async Task Dm_shows_what_the_recipient_sees()
    {
        AddPerson("p", DocumentClassification.DepartmentGiu);
        using (var db = _ctx.NewContext())
        {
            db.Users.AddRange(
                Seed.Agent("giu", Rank.SpecialAgent, configure: a => (a.Department, a.DiscordId) = (Department.Giu, "111111111111111111")),
                Seed.Agent("ciu", Rank.SpecialAgent, configure: a => (a.Department, a.DiscordId) = (Department.Ciu, "222222222222222222")));
            db.SaveChanges();
        }
        var bell = Bell(out var direct, out _);

        await bell.NotifyManyAsync(["giu", "ciu"], NotificationType.Followup, "Wiedervorlage", "/personen/p", null);

        Assert.Equal(["giu"], direct.ReceivedCalls().SelectMany(c => c.GetArguments()).OfType<DiscordDmJob>().Select(j => j.AgentId));

        // the bot's own answers in a DM follow the same rule
        await using var read = _ctx.NewContext();
        async Task<bool> Shows(Department department) => await Visibility.IsRecordVisibleAsync(read, nameof(Person), "p", ViewerScope.From(
            Actor(ClaimsPrincipalBuilder.Agent("x").WithRank(Rank.SpecialAgent).WithDepartment(department).Build(), null).Principal));
        Assert.True(await Shows(Department.Giu));
        Assert.False(await Shows(Department.Ciu));
    }

    // ---- request log ----

    [Fact]
    public async Task A_log_search_weighs_only_the_newest_matches()
    {
        using (var db = _ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("field", Rank.SpecialAgent));
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            for (var i = 0; i < RequestLogText.MaxMatches + 5; i++)
            {
                db.LlmRequests.Add(new LlmRequestLog
                {
                    Id = $"r-{i:0000}", AgentId = "field", CreatedAt = start.AddMinutes(i), Feature = LlmFeature.LegalChat,
                    Prompt = "Ballas", Answer = "Antwort", Success = true,
                });
            }
            db.SaveChanges();
        }
        await using var read = _ctx.NewContext();

        var ids = await RequestLogText.MatchesAsync(read, read.LlmRequests.AsNoTracking(), "Ballas", TestScopes.Field("field"));

        Assert.Equal(RequestLogText.MaxMatches, ids.Count);
        Assert.Contains($"r-{RequestLogText.MaxMatches + 4:0000}", ids);
        Assert.DoesNotContain("r-0004", ids);
    }

    // ---- helpers ----

    private static BotContext Place(ulong? guild) => new(300000000000000001, "tester", guild, 5);

    private static DiscordActor Actor(ClaimsPrincipal principal, ulong? guild)
        => DiscordActor.For(Seed.Agent(principal.GetAgentId()!), principal, Place(guild));

    private static BotCall Call(ClaimsPrincipal principal, ulong? guild) => new()
    {
        Context = Place(guild),
        Actor = Actor(principal, guild),
        Options = new BotOptions(new Dictionary<string, string>()),
    };

    private RecordCommands Commands(IPersonService people, ISearchService search, BotScratch? scratch = null)
    {
        var webhook = Substitute.For<IDiscordWebhookService>();
        webhook.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(new DiscordWebhookConfig(true, "https://fib.test",
            new Dictionary<NotificationType, string?>(), new Dictionary<NotificationType, string?>(), false));
        people.GetDetailAsync(Arg.Any<string>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns((Person?)null);
        return new RecordCommands(new BotRecords(search, webhook, Substitute.For<IAccessLogService>(), _ctx.Factory),
            scratch ?? new BotScratch(new MemoryCache(new MemoryCacheOptions())), people, Substitute.For<IFactionService>(),
            Substitute.For<IDrugRouteService>(), search, Substitute.For<IPublicWantedService>(), Substitute.For<ISystemSettingService>(),
            Substitute.For<IFileStorageService>());
    }

    private NotificationService Bell(out IDiscordDmQueue direct, out IDiscordWebhookService discord, TestDbContextFactory? factory = null)
    {
        direct = Substitute.For<IDiscordDmQueue>();
        discord = Substitute.For<IDiscordWebhookService>();
        discord.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(new DiscordWebhookConfig(true, DiscordWebhookConfig.DefaultBaseUrl,
            new Dictionary<NotificationType, string?>(), new Dictionary<NotificationType, string?>(), IncludeHeadline: true));
        var dm = Substitute.For<IDiscordDmService>();
        dm.PersonalActiveAsync(Arg.Any<CancellationToken>()).Returns(true);
        return new NotificationService(factory ?? _ctx.Factory, new NotificationBroadcaster(), discord, dm, direct, Substitute.For<IWebPushQueue>(),
            DbFanOutGate.Unbounded, TestCache.Empty());
    }

    private static string TextOf(BotReply reply)
    {
        static IEnumerable<string> Texts(IEnumerable<object> items) => items.SelectMany(i => i switch
        {
            TextDisplayProperties text => [text.Content],
            ComponentContainerProperties container => Texts(container.Components),
            ComponentSectionProperties section => Texts(section.Components),
            _ => Enumerable.Empty<string>(),
        });
        return string.Join("\n", Texts(reply.Components));
    }
}

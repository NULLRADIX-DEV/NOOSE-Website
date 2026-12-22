using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Account;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Agents;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>List gate, point check and recipient filter all agree with ClearanceScope.CanSee.</summary>
/// <remarks>Every principal comes from the login claims factory over the stored row, as at sign-in.</remarks>
public class ClearanceVisibilityMatrixTests
{
    private const string SapMember = "sap-member";
    private const string PartnerId = "partner";
    private const DocumentClassification Undefined = (DocumentClassification)99;

    private static readonly DateTime Now = DateTime.UtcNow;

    private static readonly DocumentClassification[] Levels = [.. Enum.GetValues<DocumentClassification>(), Undefined];

    private static readonly string[] Viewers =
    [
        "trainee", "sa-giu", "hrt", "administration", "dsc", "sc", "ad", "admin", "supervision",
        PartnerId, SapMember, "rap-grant", "aap-expired",
        "stale-tru", "hrt-unflagged", "legacy-tru", "trainee-legacy-tru",
    ];

    public static TheoryData<string> Types() => new()
    {
        nameof(Person), nameof(Faction), nameof(PersonGroup), nameof(Party), nameof(DrugRoute),
        nameof(Operation), nameof(Case), nameof(Document), nameof(LibraryFile),
    };

    private static readonly DateTime Created = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>An account row the identity stack can sign in.</summary>
    private static Agent Member(string id, Rank? rank, Action<Agent>? configure = null)
        => Seed.Agent(id, rank ?? Rank.Trainee, configure: a =>
        {
            a.Rank = rank;
            a.SecurityStamp = Guid.NewGuid().ToString();
            configure?.Invoke(a);
        });

    private static Agent Row(string viewer) => viewer switch
    {
        "trainee" => Member(viewer, Rank.Trainee),
        "sa-giu" => Member(viewer, Rank.SpecialAgent, a => a.Department = Department.Giu),
        "hrt" => Member(viewer, Rank.SpecialAgent, a => { a.Division = Division.Hrt; a.IsTRU = true; }),
        "administration" => Member(viewer, Rank.SpecialAgent, a => a.IsHRB = true),
        "dsc" => Member(viewer, Rank.DeputySectionChief),
        "sc" => Member(viewer, Rank.SectionChief),
        "ad" => Member(viewer, Rank.AssistantDirector),
        "admin" => Member(viewer, Rank.SpecialAgent, a => a.IsAdmin = true),
        "supervision" => Member(viewer, Rank.SpecialAgent, a => a.IsTeamLead = true),
        PartnerId => Member(viewer, null, a =>
        {
            a.PartnerAgency = PartnerAgency.LSPD;
            a.PartnerRank = PartnerRank.Member;
        }),
        // stored flag says TRU, division says no
        "stale-tru" => Member(viewer, Rank.SpecialAgent, a => { a.Division = Division.Id; a.IsTRU = true; }),
        "hrt-unflagged" => Member(viewer, Rank.SpecialAgent, a => { a.Division = Division.Hrt; a.IsTRU = false; }),
        // pre-division rows
        "legacy-tru" => Member(viewer, Rank.SpecialAgent, a => { a.Division = null; a.IsTRU = true; }),
        "trainee-legacy-tru" => Member(viewer, Rank.Trainee, a => { a.Division = null; a.IsTRU = true; }),
        _ => Member(viewer, Rank.SpecialAgent),
    };

    /// <summary>Principals as the production claims factory writes them for every stored row.</summary>
    private static async Task<Dictionary<string, ClaimsPrincipal>> PrincipalsAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        var users = new UserManager<Agent>(new UserStore<Agent>(db), Options.Create(new IdentityOptions()),
            new PasswordHasher<Agent>(), [], [], new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), null!, NullLogger<UserManager<Agent>>.Instance);
        var roles = new RoleManager<IdentityRole>(new RoleStore<IdentityRole>(db), [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            NullLogger<RoleManager<IdentityRole>>.Instance);
        var factory = new AgentClaimsPrincipalFactory(users, roles, Options.Create(new IdentityOptions()),
            new ConfigurationBuilder().Build(), ctx.Factory);
        var principals = new Dictionary<string, ClaimsPrincipal>(StringComparer.Ordinal);
        foreach (var agent in await db.Users.ToListAsync())
        {
            principals[agent.Id] = await factory.CreateAsync(agent);
        }
        return principals;
    }

    private static string RecordId(DocumentClassification level) => $"r{(int)level}";

    private static void AddRecord(AppDbContext db, string type, DocumentClassification level)
    {
        var id = RecordId(level);
        var number = $"{type}-{id}";
        switch (type)
        {
            case nameof(Person):
                db.People.Add(Seed.Person(id, configure: p => p.SecrecyLevel = level));
                break;
            case nameof(Faction):
                db.Factions.Add(Seed.Faction(id, configure: f => f.SecrecyLevel = level));
                break;
            case nameof(Case):
                db.Cases.Add(Seed.Case(id, configure: c => c.SecrecyLevel = level));
                break;
            case nameof(PersonGroup):
                db.PersonGroups.Add(new PersonGroup { Id = id, CaseNumber = number, Name = id, CreatedAt = Created, SecrecyLevel = level });
                break;
            case nameof(Party):
                db.Parties.Add(new Party { Id = id, CaseNumber = number, Name = id, CreatedAt = Created, SecrecyLevel = level });
                break;
            case nameof(DrugRoute):
                db.DrugRoutes.Add(new DrugRoute { Id = id, CaseNumber = number, Designation = id, CreatedAt = Created, SecrecyLevel = level });
                break;
            case nameof(Operation):
                db.Operations.Add(new Operation { Id = id, CaseNumber = number, Title = id, CreatedAt = Created, SecrecyLevel = level });
                break;
            case nameof(Document):
                db.Documents.Add(Doc(id, d => d.SecrecyLevel = level));
                break;
            case nameof(LibraryFile):
                db.LibraryFiles.Add(new LibraryFile
                {
                    Id = id, Title = id, OriginalName = id + ".pdf", FileNameSaved = id, ContentType = "application/pdf",
                    SizeBytes = 1, CreatedAt = Created, SecrecyLevel = level,
                });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown type.");
        }
    }

    private static Document Doc(string id, Action<Document>? configure = null)
    {
        var d = new Document { Id = id, Title = id, ContentHtml = "<p>x</p>", CreatedAt = Created };
        configure?.Invoke(d);
        return d;
    }

    private static Task<List<string>> Ids<T>(IQueryable<T> set, AppDbContext db, ClearanceScope scope)
        where T : class, IClassifiableRecord
        => set.OnlyVisible(db, scope).Select(x => x.Id).ToListAsync();

    private static Task<List<string>> VisibleIdsAsync(AppDbContext db, string type, ClearanceScope scope) => type switch
    {
        nameof(Person) => Ids(db.People, db, scope),
        nameof(Faction) => Ids(db.Factions, db, scope),
        nameof(PersonGroup) => Ids(db.PersonGroups, db, scope),
        nameof(Party) => Ids(db.Parties, db, scope),
        nameof(DrugRoute) => Ids(db.DrugRoutes, db, scope),
        nameof(Operation) => Ids(db.Operations, db, scope),
        nameof(Case) => Ids(db.Cases, db, scope),
        nameof(Document) => db.Documents.OnlyVisible(db, scope).Select(x => x.Id).ToListAsync(),
        nameof(LibraryFile) => Ids(db.LibraryFiles, db, scope),
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown type."),
    };

    /// <summary>One seeded database and the principals of its viewers.</summary>
    private sealed class Seeded(SqliteTestContext ctx, Dictionary<string, ClaimsPrincipal> principals) : IDisposable
    {
        public SqliteTestContext Ctx { get; } = ctx;

        public ViewerScope Login(string viewer) => ViewerScope.From(principals[viewer]);

        public ClearanceScope Scope(string viewer) => ClearanceScope.From(principals[viewer], Now);

        public bool Expected(string viewer, DocumentClassification level)
            => Scope(viewer).CanSee(level, onSapList: viewer == SapMember);

        public void Dispose() => Ctx.Dispose();
    }

    private static async Task<Seeded> SeededAsync(string type)
    {
        var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            foreach (var level in Levels)
            {
                AddRecord(db, type, level);
            }
            var sapId = RecordId(DocumentClassification.Sap);
            db.SapGrants.Add(new SapGrant { EntityType = type, EntityId = sapId, AgentId = SapMember });
            // decoy grant
            db.SapGrants.Add(new SapGrant { EntityType = "Elsewhere", EntityId = sapId, AgentId = "trainee" });
            foreach (var viewer in Viewers)
            {
                db.Users.Add(Row(viewer));
            }
            db.AgentClearanceGrants.Add(new AgentClearanceGrant
            {
                AgentId = "rap-grant", Program = ClearanceProgram.Rap, GrantedAt = Now.AddDays(-1), ValidUntil = Now.AddDays(30),
            });
            db.AgentClearanceGrants.Add(new AgentClearanceGrant
            {
                AgentId = "aap-expired", Program = ClearanceProgram.Aap, GrantedAt = Now.AddDays(-10), ValidUntil = Now.AddDays(-1),
            });
            await db.SaveChangesAsync();
        }
        return new Seeded(ctx, await PrincipalsAsync(ctx));
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task OnlyVisible_agrees_with_CanSee(string type)
    {
        using var s = await SeededAsync(type);
        await using var db = s.Ctx.NewContext();
        foreach (var viewer in Viewers)
        {
            var visible = (await VisibleIdsAsync(db, type, s.Scope(viewer))).ToHashSet();
            foreach (var level in Levels)
            {
                Assert.True(s.Expected(viewer, level) == visible.Contains(RecordId(level)), $"{type} {level} {viewer}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task IsVisibleAsync_agrees_with_CanSee(string type)
    {
        using var s = await SeededAsync(type);
        await using var db = s.Ctx.NewContext();
        foreach (var viewer in Viewers)
        {
            foreach (var level in Levels)
            {
                var seen = await RecordVisibility.IsVisibleAsync(db, type, RecordId(level), s.Scope(viewer));
                Assert.True(s.Expected(viewer, level) == seen, $"{type} {level} {viewer}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task VisibleIds_batches_agree_with_CanSee(string type)
    {
        using var s = await SeededAsync(type);
        await using var db = s.Ctx.NewContext();
        var ids = Levels.Select(RecordId).ToList();
        var rows = Levels.Select(l => (RecordId(l), l)).ToList();
        foreach (var viewer in Viewers)
        {
            var scope = s.Scope(viewer);
            var loaded = await RecordVisibility.VisibleLoadedIdsAsync(db, type, rows, scope);
            foreach (var level in Levels)
            {
                Assert.True(s.Expected(viewer, level) == loaded.Contains(RecordId(level)), $"{type} {level} {viewer}");
            }
            if (type == nameof(Person))
            {
                Assert.True(loaded.SetEquals(await RecordVisibility.VisibleIdsAsync<Person>(db, ids, scope)), viewer);
            }
            if (type == nameof(Document))
            {
                Assert.True(loaded.SetEquals(await RecordVisibility.VisibleIdsAsync<Document>(db, ids, scope)), viewer);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task WhoMaySee_agrees_with_CanSee(string type)
    {
        using var s = await SeededAsync(type);
        await using var db = s.Ctx.NewContext();
        foreach (var level in Levels)
        {
            var recipients = (await db.Users.WhoMaySee(db, type, RecordId(level), level, Now)
                .Select(a => a.Id).ToListAsync()).ToHashSet();
            foreach (var viewer in Viewers)
            {
                // partners never notified
                var expected = s.Expected(viewer, level) && viewer != PartnerId;
                Assert.True(expected == recipients.Contains(viewer), $"{type} {level} {viewer}");
            }
        }
    }

    [Fact]
    public async Task Anchors_hold_whatever_the_scope_says()
    {
        using var s = await SeededAsync(nameof(Person));
        await using var db = s.Ctx.NewContext();

        async Task<bool> Sees(string viewer, DocumentClassification level)
            => (await VisibleIdsAsync(db, nameof(Person), s.Scope(viewer))).Contains(RecordId(level));

        Assert.True(await Sees(SapMember, DocumentClassification.Sap));
        Assert.False(await Sees("trainee", DocumentClassification.Sap));
        Assert.True(await Sees("ad", DocumentClassification.Sap));
        Assert.True(await Sees("hrt", DocumentClassification.Tru));
        Assert.True(await Sees("rap-grant", DocumentClassification.Tru));
        Assert.False(await Sees("aap-expired", DocumentClassification.Hrb));
        Assert.False(await Sees("stale-tru", DocumentClassification.Tru));
        Assert.True(await Sees("hrt-unflagged", DocumentClassification.Tru));
        Assert.True(await Sees("legacy-tru", DocumentClassification.Tru));
        Assert.False(await Sees("trainee-legacy-tru", DocumentClassification.Tru));
        Assert.True(await Sees("sa-giu", DocumentClassification.DepartmentGiu));
        Assert.False(await Sees("sa-giu", DocumentClassification.DepartmentCiu));
        Assert.False(await Sees("dsc", DocumentClassification.Leadership));
        Assert.True(await Sees("trainee", DocumentClassification.Fap));
        Assert.False(await Sees(PartnerId, DocumentClassification.Fap));
        Assert.True(await Sees(PartnerId, DocumentClassification.None));
        Assert.False(await Sees("ad", Undefined));
        Assert.False(await Sees("admin", Undefined));
    }

    [Fact]
    public async Task Tru_recipients_follow_the_division_like_the_login_claim()
    {
        using var ctx = new SqliteTestContext();
        Division?[] divisions = [null, .. Enum.GetValues<Division>().Select(d => (Division?)d)];
        await using (var db = ctx.NewContext())
        {
            foreach (var rank in Enum.GetValues<Rank>())
            {
                foreach (var division in divisions)
                {
                    foreach (var isTru in new[] { false, true })
                    {
                        db.Users.Add(Member($"a{(int)rank}-{(int?)division ?? 0}-{isTru}", rank, a =>
                        {
                            a.Division = division;
                            a.IsTRU = isTru;
                        }));
                    }
                }
            }
            await db.SaveChangesAsync();
        }
        var principals = await PrincipalsAsync(ctx);

        await using var read = ctx.NewContext();
        var recipients = (await read.Users.WhoMaySee(read, nameof(Person), "p", DocumentClassification.Tru, Now)
            .Select(a => a.Id).ToListAsync()).ToHashSet();
        foreach (var (id, principal) in principals)
        {
            Assert.True(ClearanceScope.From(principal, Now).CanSee(DocumentClassification.Tru) == recipients.Contains(id), id);
        }
        // both legacy directions
        Assert.DoesNotContain($"a{(int)Rank.SpecialAgent}-{(int)Division.Id}-True", recipients);
        Assert.Contains($"a{(int)Rank.SpecialAgent}-{(int)Division.Hrt}-False", recipients);
        Assert.DoesNotContain($"a{(int)Rank.Trainee}-0-True", recipients);
    }

    [Fact]
    public async Task Document_recipients_keep_the_taskforce_and_exclusion_layers()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.Documents.Add(Doc("tf-doc", d => d.OwnerTaskforceId = "t1"));
            db.Documents.Add(Doc("excl-doc"));
            db.TaskforceAgents.Add(new TaskforceAgent { TaskforceId = "t1", AgentId = "member" });
            db.DocumentAccessExclusions.Add(new DocumentAccessExclusion { DocumentId = "excl-doc", AgentId = "excluded" });
            db.DocumentAccessExclusions.Add(new DocumentAccessExclusion { DocumentId = "excl-doc", AgentId = "admin" });
            db.Users.Add(Member("member", Rank.SpecialAgent));
            db.Users.Add(Member("outsider", Rank.SpecialAgent));
            db.Users.Add(Member("excluded", Rank.SpecialAgent));
            db.Users.Add(Member("dsc", Rank.DeputySectionChief));
            db.Users.Add(Member("ad", Rank.AssistantDirector));
            db.Users.Add(Member("admin", Rank.SpecialAgent, a => a.IsAdmin = true));
            db.Users.Add(Member("supervision", Rank.SpecialAgent, a => a.IsTeamLead = true));
            await db.SaveChangesAsync();
        }
        var principals = await PrincipalsAsync(ctx);

        await using var read = ctx.NewContext();
        async Task<HashSet<string>> RecipientsAsync(string documentId)
            => (await read.Users.WhoMaySee(read, nameof(Document), documentId, DocumentClassification.None, Now)
                .Select(a => a.Id).ToListAsync()).ToHashSet();

        var taskforce = await RecipientsAsync("tf-doc");
        var excluded = await RecipientsAsync("excl-doc");
        foreach (var (documentId, recipients) in new[] { ("tf-doc", taskforce), ("excl-doc", excluded) })
        {
            foreach (var (id, principal) in principals)
            {
                var reads = await DocumentVisibility.IsVisibleAsync(read, documentId, DocumentViewerScope.From(principal));
                Assert.True(reads == recipients.Contains(id), $"{documentId} {id}");
            }
        }
        Assert.DoesNotContain("outsider", taskforce);
        Assert.Contains("member", taskforce);
        Assert.Contains("dsc", taskforce);
        Assert.DoesNotContain("excluded", excluded);
        Assert.Contains("admin", excluded);
        Assert.Contains("outsider", excluded);
        Assert.Empty(await RecipientsAsync("missing"));
    }

    [Fact]
    public async Task Child_of_sap_parent_hidden_without_membership()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("sap-person", configure: p => p.SecrecyLevel = DocumentClassification.Sap));
            db.SapGrants.Add(new SapGrant { EntityType = nameof(Person), EntityId = "sap-person", AgentId = SapMember });
            db.PersonDocs.Add(new PersonDoc { Id = "doc1", PersonId = "sap-person", Timestamp = Created, CreatedAt = Created });
            db.Observations.Add(new Observation { Id = "obs1", PersonId = "sap-person", Start = Created, CreatedAt = Created });
            foreach (var viewer in new[] { "trainee", SapMember, "ad" })
            {
                db.Users.Add(Row(viewer));
            }
            await db.SaveChangesAsync();
        }
        var principals = await PrincipalsAsync(ctx);

        await using var read = ctx.NewContext();
        var outsider = ViewerScope.From(principals["trainee"]);
        var listed = ViewerScope.From(principals[SapMember]);
        var board = ViewerScope.From(principals["ad"]);

        Assert.False(await Visibility.IsRecordVisibleAsync(read, nameof(PersonDoc), "doc1", outsider));
        Assert.False(await Visibility.IsRecordVisibleAsync(read, nameof(Observation), "obs1", outsider));
        Assert.True(await Visibility.IsRecordVisibleAsync(read, nameof(PersonDoc), "doc1", listed));
        Assert.True(await Visibility.IsRecordVisibleAsync(read, nameof(Observation), "obs1", listed));
        Assert.True(await Visibility.IsRecordVisibleAsync(read, nameof(PersonDoc), "doc1", board));
        Assert.True(await Visibility.IsRecordVisibleAsync(read, nameof(Observation), "obs1", board));
    }

    [Fact]
    public async Task Text_image_on_giu_record_hidden_from_ciu()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.Factions.Add(Seed.Faction("giu-faction", configure: f => f.SecrecyLevel = DocumentClassification.DepartmentGiu));
            db.TextImages.Add(new TextImage
            {
                Id = "img1", EntityType = nameof(Faction), EntityId = "giu-faction", FileNameSaved = "img1.png",
                ContentType = "image/png", SizeBytes = 1, CreatedAt = Created,
            });
            db.Users.Add(Member("ciu-dsc", Rank.DeputySectionChief, a => a.Department = Department.Ciu));
            db.Users.Add(Row("sa-giu"));
            await db.SaveChangesAsync();
        }
        var principals = await PrincipalsAsync(ctx);

        await using var read = ctx.NewContext();
        var forCiu = await RecordsReference.ResolveAsync(read, [(nameof(TextImage), "img1")], viewer: ViewerScope.From(principals["ciu-dsc"]));
        var forGiu = await RecordsReference.ResolveAsync(read, [(nameof(TextImage), "img1")], viewer: ViewerScope.From(principals["sa-giu"]));

        Assert.False(forCiu.ContainsKey((nameof(TextImage), "img1")));
        Assert.False(forCiu.ContainsKey((nameof(Faction), "giu-faction")));
        Assert.True(forGiu.TryGetValue((nameof(TextImage), "img1"), out var image));
        Assert.Equal(DocumentClassification.DepartmentGiu, image.Level);
        Assert.True(image.Classified);
    }

    [Fact]
    public async Task An_absent_account_is_judged_by_the_scope_its_login_gives()
    {
        using var seeded = await SeededAsync(nameof(Person));
        await using var db = seeded.Ctx.NewContext();

        var recipients = await RecipientScopes.LoadAsync(db, Viewers);

        Assert.Equal(Viewers.Order(StringComparer.Ordinal), recipients.Select(r => r.Id).Order(StringComparer.Ordinal));
        Assert.All(recipients, r => Assert.Equal(seeded.Login(r.Id), r.Scope));
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task Whoever_is_told_about_a_record_is_whoever_may_open_it(string type)
    {
        using var seeded = await SeededAsync(type);
        await using var db = seeded.Ctx.NewContext();

        foreach (var level in Levels)
        {
            var expected = new List<string>();
            foreach (var viewer in Viewers)
            {
                if (await Visibility.IsRecordVisibleAsync(db, type, RecordId(level), seeded.Login(viewer)))
                {
                    expected.Add(viewer);
                }
            }

            var told = await RecipientScopes.WhoMaySeeAsync(db, type, RecordId(level), Viewers, Now);

            Assert.Equal(expected.Order(StringComparer.Ordinal), told.Order(StringComparer.Ordinal));
        }
        Assert.Empty(await RecipientScopes.WhoMaySeeAsync(db, type, "gibt-es-nicht", Viewers, Now));
    }
}

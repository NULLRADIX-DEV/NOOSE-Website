using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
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
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>List gate, point check and recipient filter all agree with ClearanceScope.CanSee.</summary>
public class ClearanceVisibilityMatrixTests
{
    private const string SapMember = "sap-member";
    private const string PartnerId = "partner";

    private static readonly DateTime Now = DateTime.UtcNow;

    private static readonly DocumentClassification[] Levels = Enum.GetValues<DocumentClassification>();

    private static readonly string[] Viewers =
    [
        "trainee", "sa-giu", "hrt", "administration", "dsc", "sc", "ad", "admin", "supervision",
        PartnerId, SapMember, "rap-grant", "aap-expired",
    ];

    public static TheoryData<string> Types() => new()
    {
        nameof(Person), nameof(Faction), nameof(PersonGroup), nameof(Party), nameof(DrugRoute),
        nameof(Operation), nameof(Case), nameof(Document), nameof(LibraryFile),
    };

    private static ClaimsPrincipalBuilder Member(string id, Rank rank) => ClaimsPrincipalBuilder.Agent(id).WithRank(rank);

    private static ClaimsPrincipal Principal(string viewer) => viewer switch
    {
        "trainee" => Member(viewer, Rank.Trainee),
        "sa-giu" => Member(viewer, Rank.SpecialAgent).WithDepartment(Department.Giu),
        "hrt" => Member(viewer, Rank.SpecialAgent).AsTru().AsDivision(Division.Hrt),
        "administration" => Member(viewer, Rank.SpecialAgent).AsHrb(),
        "dsc" => Member(viewer, Rank.DeputySectionChief),
        "sc" => Member(viewer, Rank.SectionChief),
        "ad" => Member(viewer, Rank.AssistantDirector),
        "admin" => Member(viewer, Rank.SpecialAgent).AsAdmin(),
        "supervision" => Member(viewer, Rank.SpecialAgent).AsTeamLead(),
        PartnerId => ClaimsPrincipalBuilder.Agent(viewer).AsPartner(PartnerAgency.LSPD, PartnerRank.Member),
        SapMember => Member(viewer, Rank.SpecialAgent),
        "rap-grant" => Member(viewer, Rank.SpecialAgent).WithGrant(ClearanceProgram.Rap, Now.AddDays(30)),
        "aap-expired" => Member(viewer, Rank.SpecialAgent).WithGrant(ClearanceProgram.Aap, Now.AddDays(-1)),
        _ => throw new ArgumentOutOfRangeException(nameof(viewer), viewer, "Unknown viewer."),
    };

    /// <summary>The same viewer as a stored agent row, for the recipient filter.</summary>
    private static Agent Row(string viewer) => viewer switch
    {
        "trainee" => Seed.Agent(viewer, Rank.Trainee),
        "sa-giu" => Seed.Agent(viewer, Rank.SpecialAgent, configure: a => a.Department = Department.Giu),
        "hrt" => Seed.Agent(viewer, Rank.SpecialAgent, configure: a => { a.IsTRU = true; a.Division = Division.Hrt; }),
        "administration" => Seed.Agent(viewer, Rank.SpecialAgent, configure: a => a.IsHRB = true),
        "dsc" => Seed.Agent(viewer, Rank.DeputySectionChief),
        "sc" => Seed.Agent(viewer, Rank.SectionChief),
        "ad" => Seed.Agent(viewer, Rank.AssistantDirector),
        "admin" => Seed.Agent(viewer, Rank.SpecialAgent, configure: a => a.IsAdmin = true),
        "supervision" => Seed.Agent(viewer, Rank.SpecialAgent, configure: a => a.IsTeamLead = true),
        PartnerId => Seed.Agent(viewer, configure: a =>
        {
            a.Rank = null;
            a.PartnerAgency = PartnerAgency.LSPD;
            a.PartnerRank = PartnerRank.Member;
        }),
        _ => Seed.Agent(viewer, Rank.SpecialAgent),
    };

    private static string RecordId(DocumentClassification level) => $"r{(int)level}";

    private static void AddRecord(AppDbContext db, string type, DocumentClassification level)
    {
        var id = RecordId(level);
        var number = $"{type}-{id}";
        var created = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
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
                db.PersonGroups.Add(new PersonGroup { Id = id, CaseNumber = number, Name = id, CreatedAt = created, SecrecyLevel = level });
                break;
            case nameof(Party):
                db.Parties.Add(new Party { Id = id, CaseNumber = number, Name = id, CreatedAt = created, SecrecyLevel = level });
                break;
            case nameof(DrugRoute):
                db.DrugRoutes.Add(new DrugRoute { Id = id, CaseNumber = number, Designation = id, CreatedAt = created, SecrecyLevel = level });
                break;
            case nameof(Operation):
                db.Operations.Add(new Operation { Id = id, CaseNumber = number, Title = id, CreatedAt = created, SecrecyLevel = level });
                break;
            case nameof(Document):
                db.Documents.Add(new Document { Id = id, Title = id, ContentHtml = "<p>x</p>", CreatedAt = created, SecrecyLevel = level });
                break;
            case nameof(LibraryFile):
                db.LibraryFiles.Add(new LibraryFile
                {
                    Id = id, Title = id, OriginalName = id + ".pdf", FileNameSaved = id, ContentType = "application/pdf",
                    SizeBytes = 1, CreatedAt = created, SecrecyLevel = level,
                });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown type.");
        }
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

    private static async Task<SqliteTestContext> SeededAsync(string type)
    {
        var ctx = new SqliteTestContext();
        await using var db = ctx.NewContext();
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
        return ctx;
    }

    private static bool Expected(string viewer, DocumentClassification level)
        => ClearanceScope.From(Principal(viewer), Now).CanSee(level, onSapList: viewer == SapMember);

    [Theory]
    [MemberData(nameof(Types))]
    public async Task OnlyVisible_agrees_with_CanSee(string type)
    {
        using var ctx = await SeededAsync(type);
        await using var db = ctx.NewContext();
        foreach (var viewer in Viewers)
        {
            var visible = (await VisibleIdsAsync(db, type, ClearanceScope.From(Principal(viewer), Now))).ToHashSet();
            foreach (var level in Levels)
            {
                Assert.True(Expected(viewer, level) == visible.Contains(RecordId(level)), $"{type} {level} {viewer}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task IsVisibleAsync_agrees_with_CanSee(string type)
    {
        using var ctx = await SeededAsync(type);
        await using var db = ctx.NewContext();
        foreach (var viewer in Viewers)
        {
            var scope = ClearanceScope.From(Principal(viewer), Now);
            foreach (var level in Levels)
            {
                var seen = await RecordVisibility.IsVisibleAsync(db, type, RecordId(level), scope);
                Assert.True(Expected(viewer, level) == seen, $"{type} {level} {viewer}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task VisibleIds_batches_agree_with_CanSee(string type)
    {
        using var ctx = await SeededAsync(type);
        await using var db = ctx.NewContext();
        var ids = Levels.Select(RecordId).ToList();
        var rows = Levels.Select(l => (RecordId(l), l)).ToList();
        foreach (var viewer in Viewers)
        {
            var scope = ClearanceScope.From(Principal(viewer), Now);
            var loaded = await RecordVisibility.VisibleLoadedIdsAsync(db, type, rows, scope);
            foreach (var level in Levels)
            {
                Assert.True(Expected(viewer, level) == loaded.Contains(RecordId(level)), $"{type} {level} {viewer}");
            }
            if (type == nameof(Person))
            {
                Assert.True(loaded.SetEquals(await RecordVisibility.VisibleIdsAsync<Person>(db, ids, scope)), viewer);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task WhoMaySee_agrees_with_CanSee(string type)
    {
        using var ctx = await SeededAsync(type);
        await using var db = ctx.NewContext();
        foreach (var level in Levels)
        {
            var recipients = (await db.Users.WhoMaySee(db, type, RecordId(level), level, Now)
                .Select(a => a.Id).ToListAsync()).ToHashSet();
            foreach (var viewer in Viewers)
            {
                // partners never notified
                var expected = Expected(viewer, level) && viewer != PartnerId;
                Assert.True(expected == recipients.Contains(viewer), $"{type} {level} {viewer}");
            }
        }
    }

    [Fact]
    public async Task Anchors_hold_whatever_the_scope_says()
    {
        using var ctx = await SeededAsync(nameof(Person));
        await using var db = ctx.NewContext();

        async Task<bool> Sees(string viewer, DocumentClassification level)
            => (await VisibleIdsAsync(db, nameof(Person), ClearanceScope.From(Principal(viewer), Now))).Contains(RecordId(level));

        Assert.True(await Sees(SapMember, DocumentClassification.Sap));
        Assert.False(await Sees("trainee", DocumentClassification.Sap));
        Assert.True(await Sees("ad", DocumentClassification.Sap));
        Assert.True(await Sees("rap-grant", DocumentClassification.Tru));
        Assert.False(await Sees("aap-expired", DocumentClassification.Hrb));
        Assert.True(await Sees("sa-giu", DocumentClassification.DepartmentGiu));
        Assert.False(await Sees("sa-giu", DocumentClassification.DepartmentCiu));
        Assert.False(await Sees("dsc", DocumentClassification.Leadership));
        Assert.True(await Sees("trainee", DocumentClassification.Fap));
        Assert.False(await Sees(PartnerId, DocumentClassification.Fap));
        Assert.True(await Sees(PartnerId, DocumentClassification.None));
    }

    [Fact]
    public async Task Child_of_sap_parent_hidden_without_membership()
    {
        using var ctx = new SqliteTestContext();
        var created = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("sap-person", configure: p => p.SecrecyLevel = DocumentClassification.Sap));
            db.SapGrants.Add(new SapGrant { EntityType = nameof(Person), EntityId = "sap-person", AgentId = SapMember });
            db.PersonDocs.Add(new PersonDoc { Id = "doc1", PersonId = "sap-person", Timestamp = created, CreatedAt = created });
            db.Observations.Add(new Observation { Id = "obs1", PersonId = "sap-person", Start = created, CreatedAt = created });
            await db.SaveChangesAsync();
        }

        await using var read = ctx.NewContext();
        var outsider = ViewerScope.From(Principal("trainee"));
        var listed = ViewerScope.From(Principal(SapMember));
        var board = ViewerScope.From(Principal("ad"));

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
                ContentType = "image/png", SizeBytes = 1, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            });
            await db.SaveChangesAsync();
        }
        var ciuLead = ClearanceScope.From(Member("ciu-dsc", Rank.DeputySectionChief).WithDepartment(Department.Ciu));
        var giuAgent = ClearanceScope.From(Principal("sa-giu"));

        await using var read = ctx.NewContext();
        var forCiu = await RecordsReference.ResolveAsync(read, [(nameof(TextImage), "img1")], clearance: ciuLead);
        var forGiu = await RecordsReference.ResolveAsync(read, [(nameof(TextImage), "img1")], clearance: giuAgent);

        Assert.False(forCiu.ContainsKey((nameof(TextImage), "img1")));
        Assert.False(forCiu.ContainsKey((nameof(Faction), "giu-faction")));
        Assert.True(forGiu.TryGetValue((nameof(TextImage), "img1"), out var image));
        Assert.Equal(DocumentClassification.DepartmentGiu, image.Level);
        Assert.True(image.Classified);
    }
}

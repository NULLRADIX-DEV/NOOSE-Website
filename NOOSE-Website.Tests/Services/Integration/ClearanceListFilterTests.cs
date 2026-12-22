using System.Security.Claims;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>The level filter of the seven server-paged lists: inside the visibility rule, before count and page.</summary>
public sealed class ClearanceListFilterTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static readonly RecencyCutoffs Cutoffs = RecencyCutoffs.From(new RecencySettings(30, 90, false), false, Now);

    private static readonly ListRequest Request = new(0, 25, [], null);

    // listed on sap1
    private static ClaimsPrincipal Giu()
        => ClaimsPrincipalBuilder.Agent("g1").WithRank(Rank.SpecialAgent).WithDepartment(Department.Giu);

    private static readonly (string Id, DocumentClassification Level)[] Rows =
    [
        ("open", DocumentClassification.None), ("fap", DocumentClassification.Fap), ("giu1", DocumentClassification.DepartmentGiu),
        ("giu2", DocumentClassification.DepartmentGiu), ("eap", DocumentClassification.Leadership),
        ("sap1", DocumentClassification.Sap), ("sap2", DocumentClassification.Sap),
    ];

    private sealed record Page(string[] Ids, int Total, int SecondPage);

    private static Page Read<T>(IQueryable<T> rows) where T : class, IClassifiableRecord
        => new(rows.AsEnumerable().Select(r => r.Id).Order(StringComparer.Ordinal).ToArray(), rows.Count(),
            rows.Skip(1).Take(1).AsEnumerable().Count());

    private static Page List(AppDbContext db, string type, ViewerScope scope, DocumentClassification? level)
        => type switch
        {
            nameof(Person) => Read(PersonService.ListQuery(db,
                new PersonListQuery(Request, ArchiveFilter.Active, null, null, null, null, level), scope, Cutoffs, Now)),
            nameof(Faction) => Read(FactionService.ListQuery(db,
                new FactionListQuery(Request, ArchiveFilter.Active, null, null, false, level), scope, Cutoffs)),
            nameof(PersonGroup) => Read(PersonGroupService.ListQuery(db,
                new GroupListQuery(Request, ArchiveFilter.Active, null, level), scope, Cutoffs)),
            nameof(Party) => Read(PartyService.ListQuery(db, new PartyListQuery(Request, ArchiveFilter.Active, level), scope, Cutoffs)),
            nameof(Case) => Read(CaseService.ListQuery(db,
                new CaseListQuery(Request, ArchiveFilter.Active, null, null, null, level), scope, Cutoffs)),
            nameof(Operation) => Read(OperationService.ListQuery(db,
                new OperationListQuery(Request, ArchiveFilter.Active, null, null, null, level), scope, Cutoffs, [])),
            nameof(DrugRoute) => Read(DrugRouteService.ListQuery(db,
                new DrugRouteListQuery(Request, ArchiveFilter.Active, level), scope, PartnerContent.None)),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };

    private static void SeedRows(SqliteTestContext ctx, string type)
    {
        using var db = ctx.NewContext();
        db.Users.AddRange(Seed.Agent("g1", Rank.SpecialAgent), Seed.Agent("x1", Rank.SpecialAgent));
        foreach (var (id, level) in Rows)
        {
            object row = type switch
            {
                nameof(Person) => Seed.Person(id, id, p => p.SecrecyLevel = level),
                nameof(Faction) => Seed.Faction(id, id, f => f.SecrecyLevel = level),
                nameof(PersonGroup) => new PersonGroup { Id = id, Name = id, CaseNumber = id, SecrecyLevel = level },
                nameof(Party) => new Party { Id = id, Name = id, CaseNumber = id, SecrecyLevel = level },
                nameof(Case) => Seed.Case(id, id, c => { c.CaseNumber = id; c.SecrecyLevel = level; }),
                nameof(Operation) => new Operation { Id = id, Title = id, CaseNumber = id, SecrecyLevel = level },
                _ => new DrugRoute { Id = id, Designation = id, CaseNumber = id, SecrecyLevel = level },
            };
            db.Add(row);
        }
        db.SapGrants.AddRange(
            new SapGrant { EntityType = type, EntityId = "sap1", AgentId = "g1" },
            new SapGrant { EntityType = type, EntityId = "sap2", AgentId = "x1" });
        db.SaveChanges();
    }

    [Theory]
    [InlineData(nameof(Person))]
    [InlineData(nameof(Faction))]
    [InlineData(nameof(PersonGroup))]
    [InlineData(nameof(Party))]
    [InlineData(nameof(Case))]
    [InlineData(nameof(Operation))]
    [InlineData(nameof(DrugRoute))]
    public void The_filter_narrows_what_the_viewer_sees_and_never_widens_it(string type)
    {
        using var ctx = new SqliteTestContext();
        SeedRows(ctx, type);
        using var db = ctx.NewContext();
        var scope = ViewerScope.From(Giu());
        string[] Ids(DocumentClassification? level) => List(db, type, scope, level).Ids;

        Assert.Equal(["fap", "giu1", "giu2", "open", "sap1"], Ids(null));
        Assert.Equal(["giu1", "giu2"], Ids(DocumentClassification.DepartmentGiu));
        Assert.Equal(["sap1"], Ids(DocumentClassification.Sap));
        Assert.Equal(["open"], Ids(DocumentClassification.None));
        // forced by address
        Assert.Empty(Ids(DocumentClassification.Leadership));

        // count precedes paging
        var giu = List(db, type, scope, DocumentClassification.DepartmentGiu);
        Assert.Equal((2, 1), (giu.Total, giu.SecondPage));
    }
}

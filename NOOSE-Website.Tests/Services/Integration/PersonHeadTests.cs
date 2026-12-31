using System.Reflection;
using System.Text.Json;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Threat;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for the person head and part loaders on SQLite.</summary>
public sealed class PersonHeadTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private PersonService NewService()
    {
        var threat = Substitute.For<IThreatScoreService>();
        return new PersonService(_ctx.Factory, Substitute.For<IFileStorageService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<ICaseNumberService>(), threat,
            Substitute.For<INotificationService>(), Substitute.For<IPublicWantedService>(),
            Substitute.For<IRecencyService>(), new InlineThreatScoreQueue(threat), new SapGrantService(_ctx.Factory));
    }

    private static readonly string DetailJson = JsonSerializer.Serialize(new ThreatScoreDetail
    {
        PartialScores =
        [
            new ThreatPartialScore(ThreatDetailRedaction.PersonDocHeat, 3, 12, 20, ["doc"]),
            new ThreatPartialScore("Einstufung", 1, 5, 10, ["stufe"]),
        ],
        Score = 17,
        Confidence = 60,
    }, ThreatScoreService.JsonOptions);

    private void Seed(params Person[] people)
    {
        using var db = _ctx.NewContext();
        db.People.AddRange(people);
        db.SaveChanges();
    }

    private void SeedFull(string id, Action<Person>? configure = null)
        => Seed(Infrastructure.Seed.Person(id, "Full Person", p =>
        {
            p.Description = "Lange Beschreibung";
            p.ThreatScore = 17;
            p.ThreatConfidence = 60;
            p.ThreatDetailJson = DetailJson;
            p.Classification = Classification.SuspicionCase;
            p.IsWanted = true;
            p.WantedReason = "Raub";
            p.KeeperId = "k-1";
            p.Aliases.Add(new PersonAlias { Id = id + "-al", PersonId = id, AliasName = "Schatten" });
            p.PhoneNumbers.Add(new PersonPhone { Id = id + "-ph", PersonId = id, Number = "555-01", Designation = "Handy" });
            p.Vehicles.Add(new PersonVehicle { Id = id + "-v", PersonId = id, Designation = "Sultan", LicensePlate = "AB 12" });
            p.Weapons.Add(new PersonWeapon { Id = id + "-w", PersonId = id, Text = "Pistole" });
            p.Locations.Add(new PersonLocation { Id = id + "-l", PersonId = id, Text = "Vinewood", Note = "nachts" });
            p.Photos.Add(new PersonPhoto { Id = id + "-f1", PersonId = id, FileNameSaved = "a.png", OriginalName = "a.png", ContentType = "image/png", SizeBytes = 10, CreatedAt = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), FocalPointX = 40, PhotoMarks = "{}", CreatedById = "creator", ModifiedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc), ModifiedById = "modifier" });
            p.Photos.Add(new PersonPhoto { Id = id + "-f2", PersonId = id, FileNameSaved = "b.png", OriginalName = "b.png", ContentType = "image/png", SizeBytes = 20, CreatedAt = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc) });
            p.Photos.Add(new PersonPhoto { Id = id + "-f3", PersonId = id, FileNameSaved = "c.png", OriginalName = "c.png", ContentType = "image/png", SizeBytes = 30, IsDeleted = true });
            configure?.Invoke(p);
        }));

    private static void Everything(Person p)
    {
        p.LifeStatus = LifeStatus.Dead;
        p.Look = """{"bart":"voll"}""";
        p.DeadUntil = new DateTime(2099, 7, 1, 0, 0, 0, DateTimeKind.Utc);
        p.SecrecyLevel = DocumentClassification.Tru;
        p.AgingDisabled = true;
        p.ScoreCalculatedAt = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        p.DeputyId = "deputy";
        p.CreatedById = "creator";
        p.ModifiedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
        p.ModifiedById = "modifier";
        p.IsArchived = true;
        p.ArchivedAt = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        p.ArchivedById = "archiver";
        p.ArchiveReason = "Grund";
    }

    private void SeedShare(string personId, PartnerAgency agency)
    {
        using var db = _ctx.NewContext();
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = personId, Agency = agency });
        db.SaveChanges();
    }

    private void SeedBlockedDocs(PartnerAgency agency)
    {
        using var db = _ctx.NewContext();
        db.PartnerAgencyProfiles.Add(new PartnerAgencyProfile { Agency = agency, BlockedContent = PartnerContent.Docs });
        db.SaveChanges();
    }

    private static ViewerScope Rank2() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("r2").WithRank(Rank.SpecialAgent).Build());
    private static ViewerScope Leadership() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());
    private static ViewerScope Aufsicht() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("sup").AsTeamLead().WithRank(Rank.Trainee).Build());
    private static ViewerScope Partner() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("pa").AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build());
    private static ViewerScope Tru() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("tru").WithRank(Rank.Trainee).AsTru().Build());
    private static ViewerScope Hrb() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("hrb").WithRank(Rank.Trainee).AsHrb().Build());

    public static TheoryData<string, string> Matrix()
    {
        var data = new TheoryData<string, string>();
        foreach (var viewer in new[] { "rank2", "leadership", "aufsicht", "partner-released", "partner-unreleased", "tru", "hrb" })
        {
            foreach (var kind in new[] { "visible", "vs", "vs-tru", "vs-hrb", "deleted", "unknown" })
            {
                data.Add(viewer, kind);
            }
        }
        return data;
    }

    private (ViewerScope Scope, string Id) Arrange(string viewer, string kind)
    {
        SeedFull("p-visible");
        SeedFull("p-vs", p => p.SecrecyLevel = DocumentClassification.Leadership);
        SeedFull("p-vs-tru", p => p.SecrecyLevel = DocumentClassification.Tru);
        SeedFull("p-vs-hrb", p => p.SecrecyLevel = DocumentClassification.Hrb);
        SeedFull("p-deleted", p => p.IsDeleted = true);
        SeedShare("p-visible", PartnerAgency.LSPD);
        SeedShare("p-vs", PartnerAgency.LSPD);
        SeedShare("p-deleted", PartnerAgency.LSPD);
        var scope = viewer switch
        {
            "rank2" => Rank2(),
            "leadership" => Leadership(),
            "aufsicht" => Aufsicht(),
            "tru" => Tru(),
            "hrb" => Hrb(),
            _ => Partner(),
        };
        if (viewer == "partner-unreleased")
        {
            scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent("pb").AsPartner(PartnerAgency.LSMD, PartnerRank.Member).Build());
        }
        return (scope, kind == "unknown" ? "p-missing" : "p-" + kind);
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Head_is_null_exactly_when_detail_is_null(string viewer, string kind)
    {
        var (scope, id) = Arrange(viewer, kind);
        var svc = NewService();

        var detail = await svc.GetDetailAsync(id, scope);
        var head = await svc.GetHeadAsync(id, scope);

        Assert.Equal(detail is null, head is null);
        if (head is not null)
        {
            Assert.Equal(detail!.Id, head.Id);
        }
    }

    [Theory]
    [InlineData("leadership", "visible", true)]
    [InlineData("leadership", "vs", true)]
    [InlineData("aufsicht", "vs", true)]
    [InlineData("rank2", "vs", false)]
    [InlineData("rank2", "vs-tru", false)]
    [InlineData("tru", "vs-tru", true)]
    [InlineData("tru", "vs-hrb", false)]
    [InlineData("hrb", "vs-hrb", true)]
    [InlineData("partner-released", "visible", true)]
    [InlineData("partner-unreleased", "visible", false)]
    [InlineData("partner-released", "vs", false)]
    [InlineData("leadership", "deleted", false)]
    [InlineData("leadership", "unknown", false)]
    public async Task Head_visibility_follows_the_role(string viewer, string kind, bool visible)
    {
        var (scope, id) = Arrange(viewer, kind);

        Assert.Equal(visible, await NewService().GetHeadAsync(id, scope) is not null);
    }

    [Theory]
    [InlineData("vs")]
    [InlineData("deleted")]
    [InlineData("unknown")]
    [InlineData("partner-unreleased")]
    public async Task Hidden_person_yields_nothing_from_every_part(string kind)
    {
        SeedFull("p-vs", p => p.SecrecyLevel = DocumentClassification.Leadership);
        SeedFull("p-deleted", p => p.IsDeleted = true);
        SeedFull("p-open");
        using (var db = _ctx.NewContext())
        {
            db.ClassificationHistory.Add(new ClassificationHistory { EntityType = nameof(Person), EntityId = "p-vs", Timestamp = DateTime.UtcNow });
            db.ClassificationHistory.Add(new ClassificationHistory { EntityType = nameof(Person), EntityId = "p-deleted", Timestamp = DateTime.UtcNow });
            db.ClassificationHistory.Add(new ClassificationHistory { EntityType = nameof(Person), EntityId = "p-open", Timestamp = DateTime.UtcNow });
            db.FactionMembers.Add(new NOOSE_Website.Data.Entities.Factions.FactionMember { Id = "m-vs", PersonId = "p-vs", FactionId = "f-1" });
            db.FactionMembers.Add(new NOOSE_Website.Data.Entities.Factions.FactionMember { Id = "m-del", PersonId = "p-deleted", FactionId = "f-1" });
            db.FactionMembers.Add(new NOOSE_Website.Data.Entities.Factions.FactionMember { Id = "m-open", PersonId = "p-open", FactionId = "f-1" });
            db.Factions.Add(Infrastructure.Seed.Faction("f-1"));
            db.SaveChanges();
        }
        var (scope, id) = kind switch
        {
            "vs" => (Rank2(), "p-vs"),
            "deleted" => (Leadership(), "p-deleted"),
            "unknown" => (Leadership(), "p-missing"),
            _ => (Partner(), "p-open"),
        };
        var svc = NewService();

        Assert.Null(await svc.GetHeadAsync(id, scope));
        Assert.Null(await svc.GetProfileAsync(id, scope));
        Assert.Null(await svc.GetThreatDetailJsonAsync(id, scope));
        Assert.Null(await svc.GetScoreAsync(id, scope));
        Assert.Empty(await svc.GetClassificationHistoryAsync(id, scope));
        Assert.Empty(await svc.GetAffiliationsAsync(id, scope));
    }

    [Fact]
    public async Task Visible_person_yields_every_part()
    {
        SeedFull("p-open");
        var svc = NewService();

        Assert.NotNull(await svc.GetHeadAsync("p-open", Leadership()));
        Assert.NotNull(await svc.GetProfileAsync("p-open", Leadership()));
        Assert.Equal(DetailJson, await svc.GetThreatDetailJsonAsync("p-open", Leadership()));
        Assert.Equal(new PersonScore(17, 60), await svc.GetScoreAsync("p-open", Leadership()));
    }

    [Fact]
    public async Task Partner_threat_detail_is_redacted_like_detail()
    {
        SeedFull("p-open");
        SeedShare("p-open", PartnerAgency.LSPD);
        SeedBlockedDocs(PartnerAgency.LSPD);
        var svc = NewService();

        var json = await svc.GetThreatDetailJsonAsync("p-open", Partner());
        var detail = await svc.GetDetailAsync("p-open", Partner());

        Assert.Equal(detail!.ThreatDetailJson, json);
        Assert.NotEqual(DetailJson, json);
        Assert.DoesNotContain(ThreatDetailRedaction.PersonDocHeat, json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Internal_threat_detail_is_unredacted()
    {
        SeedFull("p-open");

        Assert.Equal(DetailJson, await NewService().GetThreatDetailJsonAsync("p-open", Leadership()));
    }

    [Fact]
    public async Task Head_carries_no_long_text()
    {
        SeedFull("p-open");

        var head = await NewService().GetHeadAsync("p-open", Leadership());

        Assert.NotNull(head);
        Assert.Null(head.Description);
        Assert.Null(head.ThreatDetailJson);
        Assert.Empty(head.Vehicles);
        Assert.Empty(head.Weapons);
        Assert.Empty(head.Locations);
        Assert.Single(head.Aliases);
        Assert.Single(head.PhoneNumbers);
        Assert.Equal(2, head.Photos.Count);
        Assert.Equal("Full Person", head.Name);
    }

    [Fact]
    public async Task Head_plus_profile_equals_detail()
    {
        SeedFull("p-open", Everything);
        var svc = NewService();
        var scope = Leadership();

        var detail = (await svc.GetDetailAsync("p-open", scope))!;
        HeadAsserts.AllScalarsSeeded(detail, nameof(Person.IsDeleted), nameof(Person.DeletedAt), nameof(Person.DeletedById), nameof(Person.Docs), nameof(Person.Observations));
        var head = (await svc.GetHeadAsync("p-open", scope))!;
        var profile = (await svc.GetProfileAsync("p-open", scope))!;
        var threat = await svc.GetThreatDetailJsonAsync("p-open", scope);
        head.Description = profile.Description;
        head.Vehicles = profile.Vehicles;
        head.Weapons = profile.Weapons;
        head.Locations = profile.Locations;
        head.ThreatDetailJson = threat;

        AssertSameProperties(detail, head);
        Assert.NotEmpty(detail.Vehicles);
    }

    private const string IncludeFixUpBackReference = "Person";

    private static void AssertSameProperties(object expected, object actual)
    {
        foreach (var prop in expected.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.GetIndexParameters().Length > 0 || (prop.Name == IncludeFixUpBackReference && expected is not Person))
            {
                continue;
            }
            var left = prop.GetValue(expected);
            var right = prop.GetValue(actual);
            if (left is System.Collections.IEnumerable lists && left is not string)
            {
                var a = lists.Cast<object>().ToList();
                var b = ((System.Collections.IEnumerable)right!).Cast<object>().ToList();
                Assert.True(a.Count == b.Count, $"{expected.GetType().Name}.{prop.Name} count {a.Count} vs {b.Count}");
                for (var i = 0; i < a.Count; i++)
                {
                    AssertSameProperties(a[i], b[i]);
                }
            }
            else
            {
                Assert.True(Equals(left, right), $"{expected.GetType().Name}.{prop.Name}: {left} vs {right}");
            }
        }
    }

    [Fact]
    public async Task Detail_runs_one_query_for_a_hidden_person()
    {
        SeedFull("p-vs", p => p.SecrecyLevel = DocumentClassification.Leadership);
        var counter = new QueryCounter();
        var threat = Substitute.For<IThreatScoreService>();
        var svc = new PersonService(counter.FactoryFor(_ctx), Substitute.For<IFileStorageService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<ICaseNumberService>(), threat,
            Substitute.For<INotificationService>(), Substitute.For<IPublicWantedService>(),
            Substitute.For<IRecencyService>(), new InlineThreatScoreQueue(threat), new SapGrantService(_ctx.Factory));

        Assert.Null(await svc.GetDetailAsync("p-vs", Rank2()));

        Assert.Equal(1, counter.Commands);
    }
}

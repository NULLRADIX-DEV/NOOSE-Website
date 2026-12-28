using System.Security.Claims;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Informants;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Rows, overview and pictures of informants carry nothing the service did not return to this viewer.</summary>
public sealed class FieldworkRecordAccessTests : IDisposable
{
    private const string Hidden = "Klara Verschluss";

    private readonly SqliteTestContext _ctx = new();
    private readonly InformantService _informants;
    private readonly string _person;
    private int _number;

    public FieldworkRecordAccessTests()
    {
        var numbers = Substitute.For<ICaseNumberService>();
        numbers.NextAsync(Arg.Any<AppDbContext>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult($"FIB-VP-2026-{++_number:0000}"));
        _informants = new InformantService(_ctx.Factory, numbers);

        using var db = _ctx.NewContext();
        db.Users.Add(Seed.Agent("handler1"));
        var person = Seed.Person(name: Hidden, configure: p => p.SecrecyLevel = DocumentClassification.Leadership);
        db.People.Add(person);
        db.SaveChanges();
        _person = person.Id;
    }

    public void Dispose() => _ctx.Dispose();

    private static ClaimsPrincipal Lead() => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();
    private static ClaimsPrincipal Junior() => ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build();
    private static ClaimsPrincipal Reader() => ClaimsPrincipalBuilder.Agent("tl").AsTeamLead().Build();
    private static ClaimsPrincipal Partner()
        => ClaimsPrincipalBuilder.Agent("p").AsPartner(PartnerAgency.DoJ, PartnerRank.Chief).Build();

    private Task<string> CreateAsync()
        => _informants.CreateAsync(new InformantInput(null, _person, null, "Fährt für die Gruppe.", InformantReliability.B,
            InformantStatus.Active, "handler1", null, null), Lead());

    private static string EverythingShown(InformantDisplay row)
    {
        // a drawable look, as if someone had passed one in
        var look = new PersonLook { Hair = default(HairStyle) };
        var view = InformantRules.View(row, look, null);
        var overview = InformantRules.Overview(row, look, null);
        var chapters = InformantRules.Chapters(row, look, null, null, [], InformantRules.Sections(row.Id));
        return string.Join('|',
            view.Name, view.Place, view.Side, view.Scene.ToAttribute(), view.Preview.ToAttribute(),
            overview.Alias, overview.Summary, overview.Scene.ToAttribute(),
            string.Join('|', overview.Facts.Select(f => $"{f.Value} {f.Href}")),
            string.Join('|', chapters.SelectMany(c => c.Entries ?? []).Select(e => $"{e.Title} {e.Meta} {e.Sub} {e.More} {e.Href} {e.Scene?.ToAttribute()}")));
    }

    [Fact]
    public async Task A_partner_gets_no_informant_at_all()
    {
        var id = await CreateAsync();

        Assert.Empty(await _informants.GetListAsync(Partner()));
        Assert.Null(await _informants.GetDetailAsync(id, Partner()));
    }

    [Fact]
    public async Task A_person_the_agent_may_not_see_is_nowhere()
    {
        var id = await CreateAsync();

        var row = Assert.Single(await _informants.GetListAsync(Junior()));
        var detail = await _informants.GetDetailAsync(id, Junior());

        Assert.NotNull(detail);
        foreach (var shown in new[] { EverythingShown(row), EverythingShown(detail!) })
        {
            Assert.DoesNotContain(Hidden, shown, StringComparison.Ordinal);
            Assert.DoesNotContain(_person, shown, StringComparison.Ordinal);
            Assert.DoesNotContain("profil\"", shown, StringComparison.Ordinal);
        }
        Assert.False(InformantRules.Matches(row, new InformantFilter(), "Klara"));
    }

    [Fact]
    public async Task A_reader_sees_the_source_and_may_not_change_it()
    {
        await CreateAsync();

        var row = Assert.Single(await _informants.GetListAsync(Reader()));

        Assert.False(row.MayEdit);
    }

    [Fact]
    public async Task Who_may_see_the_person_finds_the_source_by_its_name()
    {
        await CreateAsync();

        var row = Assert.Single(await _informants.GetListAsync(Lead()));

        Assert.Contains(Hidden, EverythingShown(row), StringComparison.Ordinal);
        Assert.True(InformantRules.Matches(row, new InformantFilter(), "Klara"));
    }
}

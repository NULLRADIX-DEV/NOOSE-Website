using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Factions;
using NOOSE_Website.Models.People;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Saving person and faction records field by field.</summary>
public sealed class InlineRecordTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private static ClaimsPrincipal Agent(Rank rank = Rank.SpecialAgent) => ClaimsPrincipalBuilder.Agent("me").WithRank(rank).Build();

    private static ClaimsPrincipal Reader() => ClaimsPrincipalBuilder.Agent("tl").AsTeamLead().Build();

    private PersonService People(IPublicWantedService? wanted = null)
    {
        var threat = Substitute.For<IThreatScoreService>();
        return new PersonService(_ctx.Factory, Substitute.For<IFileStorageService>(), Substitute.For<IProfileSuggestionService>(),
            Substitute.For<ICaseNumberService>(), threat, Substitute.For<INotificationService>(), wanted ?? Substitute.For<IPublicWantedService>(),
            Substitute.For<IRecencyService>(), new InlineThreatScoreQueue(threat), new SapGrantService(_ctx.Factory));
    }

    private FactionService Factions()
        => new(_ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IProfileSuggestionService>(), Substitute.For<IPersonService>(),
            Substitute.For<IFactionPhotoStorageService>(), Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>(),
            Substitute.For<IPublicFactionProfileService>(), Substitute.For<IRecencyService>(), Substitute.For<IDrugRouteService>(),
            new SapGrantService(_ctx.Factory));

    private void SeedPerson(Action<Person>? configure = null)
    {
        using var db = _ctx.NewContext();
        var person = Seed.Person(id: "p", name: "Max");
        person.SecrecyLevel = DocumentClassification.Fap;
        person.Aliases = [new PersonAlias { Id = "a1", PersonId = "p", AliasName = "Blitz" }];
        person.PhoneNumbers = [new PersonPhone { Id = "t1", PersonId = "p", Number = "555-1", Designation = "privat" }];
        configure?.Invoke(person);
        db.People.Add(person);
        db.SaveChanges();
    }

    private void SeedFaction(Action<Faction>? configure = null)
    {
        using var db = _ctx.NewContext();
        db.People.Add(Seed.Person(id: "p", name: "Max"));
        var faction = Seed.Faction(id: "f");
        faction.SecrecyLevel = DocumentClassification.Fap;
        faction.Ranks =
        [
            new FactionRank { Id = "r1", FactionId = "f", Designation = "Boss", Order = 0 },
            new FactionRank { Id = "r2", FactionId = "f", Designation = "Läufer", Order = 1 },
        ];
        faction.WeaponStock = [new FactionWeaponStock { Id = "w1", FactionId = "f", Designation = "Pistole", Quantity = "3" }];
        faction.Inventory = [new FactionInventory { Id = "i1", FactionId = "f", Designation = "Weste", Quantity = null }];
        faction.Members = [new FactionMember { Id = "m1", FactionId = "f", PersonId = "p", Rank = "Läufer" }];
        configure?.Invoke(faction);
        db.Factions.Add(faction);
        db.SaveChanges();
    }

    private Person Person()
    {
        using var db = _ctx.NewContext();
        return db.People.Include(p => p.Aliases).Include(p => p.PhoneNumbers).Single(p => p.Id == "p");
    }

    private Faction Faction()
    {
        using var db = _ctx.NewContext();
        return db.Factions.Include(f => f.Ranks).Include(f => f.WeaponStock).Include(f => f.Inventory).Include(f => f.Members)
            .Single(f => f.Id == "f");
    }

    private Task<FieldPatchResult<PersonField>> PatchAsync(PersonField field, string? expected, string? value, ClaimsPrincipal? actor = null)
        => People().PatchFieldAsync("p", new FieldPatch<PersonField>(field, expected, value), null, actor ?? Agent());

    private Task<FieldPatchResult<FactionField>> PatchAsync(FactionField field, string? expected, string? value, ClaimsPrincipal? actor = null)
        => Factions().PatchFieldAsync("f", new FieldPatch<FactionField>(field, expected, value), null, actor ?? Agent());

    [Fact]
    public async Task A_person_field_leaves_every_list_row_alone()
    {
        SeedPerson();

        Assert.True((await PatchAsync(PersonField.Name, "Max", "Moritz")).Saved);

        var person = Person();
        Assert.Equal("Moritz", person.Name);
        Assert.Equal("a1", Assert.Single(person.Aliases).Id);
        Assert.Equal("t1", Assert.Single(person.PhoneNumbers).Id);
    }

    [Fact]
    public async Task A_person_list_replaces_only_itself()
    {
        SeedPerson();
        var before = FieldList.Pack([("Blitz", null)]);

        Assert.True((await PatchAsync(PersonField.Aliases, before, FieldList.Pack([("Blitz", null), ("Donner", null)]))).Saved);

        var person = Person();
        Assert.Equal(["Blitz", "Donner"], person.Aliases.Select(a => a.AliasName).Order());
        Assert.Equal("t1", Assert.Single(person.PhoneNumbers).Id);
    }

    [Fact]
    public async Task A_field_changed_meanwhile_is_reported_and_kept()
    {
        SeedPerson();

        var result = await PatchAsync(PersonField.Name, "Alt", "Neu");

        Assert.False(result.Saved);
        Assert.Equal("Max", Assert.Single(result.Conflicts).Current);
        Assert.Equal("Max", Person().Name);
    }

    [Fact]
    public async Task The_form_keeps_what_someone_else_changed_elsewhere()
    {
        SeedPerson();
        var loaded = PersonInput.From(Person());
        var input = PersonInput.From(Person());
        await PatchAsync(PersonField.PhoneNumbers, PersonFieldFormat.Of(PersonField.PhoneNumbers, loaded), FieldList.Pack([("555-2", null)]));
        input.Description = "neu";

        Assert.True((await People().RefreshAsync("p", input, loaded, Agent())).Saved);

        var person = Person();
        Assert.Equal("neu", person.Description);
        Assert.Equal("555-2", Assert.Single(person.PhoneNumbers).Number);
    }

    [Fact]
    public async Task The_form_saves_nothing_when_one_field_collides()
    {
        SeedPerson();
        var loaded = PersonInput.From(Person());
        var input = PersonInput.From(Person());
        await PatchAsync(PersonField.Name, "Max", "Moritz");
        input.Name = "Mia";
        input.Description = "neu";

        var result = await People().RefreshAsync("p", input, loaded, Agent());

        Assert.Equal(PersonField.Name, Assert.Single(result.Conflicts).Field);
        Assert.Null(Person().Description);
    }

    [Fact]
    public void Rebase_takes_foreign_changes_and_keeps_own_ones()
    {
        var loaded = new PersonInput { Name = "Max", Description = "alt" };
        var input = new PersonInput { Name = "Mia", Description = "alt" };
        var fresh = new PersonInput { Name = "Moritz", Description = "frisch", Aliases = [new AliasInput { AliasName = "Blitz" }] };

        PersonFieldFormat.Rebase(input, loaded, fresh);

        Assert.Equal("Mia", input.Name);
        Assert.Equal("frisch", input.Description);
        Assert.Equal("Blitz", Assert.Single(input.Aliases).AliasName);
    }

    [Fact]
    public async Task A_running_death_window_is_not_restarted()
    {
        var until = DateTime.UtcNow.AddMinutes(5);
        SeedPerson(p => { p.LifeStatus = LifeStatus.Dead; p.DeadUntil = until; });

        await PatchAsync(PersonField.Name, "Max", "Moritz");

        Assert.Equal(until, Person().DeadUntil!.Value, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Dying_starts_the_window_and_reviving_ends_it()
    {
        SeedPerson();
        var status = Person().LifeStatus.ToString();

        await PatchAsync(PersonField.LifeStatus, status, nameof(LifeStatus.Dead));
        Assert.NotNull(Person().DeadUntil);

        await PatchAsync(PersonField.LifeStatus, nameof(LifeStatus.Dead), status);
        Assert.Null(Person().DeadUntil);
    }

    [Fact]
    public async Task A_second_death_after_the_window_starts_a_new_one()
    {
        SeedPerson(p => { p.LifeStatus = LifeStatus.Dead; p.DeadUntil = DateTime.UtcNow.AddDays(-1); });
        var effective = PersonInput.From(Person()).LifeStatus.ToString();

        Assert.True((await PatchAsync(PersonField.LifeStatus, effective, nameof(LifeStatus.Dead))).Saved);

        Assert.True(Person().DeadUntil > DateTime.UtcNow);
    }

    [Fact]
    public async Task Supervision_and_unknown_levels_are_refused()
    {
        SeedPerson();
        SeedFactionOnly();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => PatchAsync(PersonField.Name, "Max", "X", Reader()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => PatchAsync(FactionField.Radio, null, "X", Reader()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => PatchAsync(PersonField.SecrecyLevel, "Fap", "Leadership"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => PatchAsync(FactionField.SecrecyLevel, "Fap", "Leadership"));
    }

    [Fact]
    public async Task A_record_above_the_clearance_stays_closed()
    {
        SeedPerson(p => p.SecrecyLevel = DocumentClassification.Leadership);
        SeedFactionOnly(f => f.SecrecyLevel = DocumentClassification.Leadership);

        await Assert.ThrowsAnyAsync<Exception>(() => PatchAsync(PersonField.Name, "Max", "X"));
        await Assert.ThrowsAnyAsync<Exception>(() => PatchAsync(FactionField.Radio, null, "X"));
        Assert.Equal("Max", Person().Name);
        Assert.Null(Faction().Radio);
    }

    [Fact]
    public async Task Closing_a_person_takes_the_public_notice_down()
    {
        SeedPerson(p => p.SecrecyLevel = DocumentClassification.None);
        var wanted = Substitute.For<IPublicWantedService>();

        await People(wanted).PatchFieldAsync("p", new FieldPatch<PersonField>(PersonField.SecrecyLevel, "None", "Fap"), null, Agent());

        await wanted.Received(1).RetractForRecordAsync("p", Arg.Any<string>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(PersonField.Name, "Max", " ")]
    [InlineData(PersonField.LifeStatus, null, "Unfug")]
    [InlineData(PersonField.Aliases, null, "kein json")]
    public async Task Broken_person_values_are_refused(PersonField field, string? expected, string? value)
    {
        SeedPerson(p => p.Aliases = []);
        expected ??= PersonFieldFormat.Of(field, PersonInput.From(Person()));

        await Assert.ThrowsAsync<ArgumentException>(() => PatchAsync(field, expected, value));
    }

    [Theory]
    [InlineData(FactionField.RecognitionColor, "red;background:url(x)")]
    [InlineData(FactionField.EstimatedMemberCount, "-3")]
    [InlineData(FactionField.EstimatedMemberCount, "viele")]
    public async Task Broken_faction_values_are_refused(FactionField field, string value)
    {
        SeedFaction();

        await Assert.ThrowsAsync<ArgumentException>(() => PatchAsync(field, null, value));
    }

    [Fact]
    public async Task An_old_colour_does_not_block_other_fields()
    {
        SeedFaction(f => f.RecognitionColor = "rot");

        Assert.True((await PatchAsync(FactionField.Radio, null, "44.1")).Saved);
    }

    [Fact]
    public async Task A_faction_field_leaves_lists_and_freshness_alone()
    {
        SeedFaction();

        Assert.True((await PatchAsync(FactionField.Radio, null, "44.1")).Saved);

        var faction = Faction();
        Assert.Equal(["r1", "r2"], faction.Ranks.OrderBy(r => r.Order).Select(r => r.Id));
        Assert.Equal("w1", Assert.Single(faction.WeaponStock).Id);
        Assert.Equal("i1", Assert.Single(faction.Inventory).Id);
        Assert.Null(faction.StockRefreshedAt);
    }

    [Fact]
    public async Task Changed_stock_refreshes_the_freshness()
    {
        SeedFaction();

        await PatchAsync(FactionField.WeaponStock, FieldList.Pack([("Pistole", "3")]), FieldList.Pack([("Pistole", "5")]));

        var faction = Faction();
        Assert.Equal("5", Assert.Single(faction.WeaponStock).Quantity);
        Assert.NotNull(faction.StockRefreshedAt);
    }

    [Fact]
    public async Task A_renamed_and_moved_rank_keeps_its_row_and_its_members()
    {
        SeedFaction();
        var before = FactionFieldFormat.Of(FactionField.Ranks, FactionInput.From(Faction()));

        var after = FieldList.Pack([("Runner", "r2"), ("Boss", "r1"), ("Neuling", null)], ordered: true);
        Assert.True((await PatchAsync(FactionField.Ranks, before, after)).Saved);

        var faction = Faction();
        Assert.Equal(["Runner", "Boss", "Neuling"], faction.Ranks.OrderBy(r => r.Order).Select(r => r.Designation));
        Assert.Equal("Runner", faction.Ranks.Single(r => r.Id == "r2").Designation);
        Assert.Equal("Runner", Assert.Single(faction.Members).Rank);
    }

    [Fact]
    public async Task A_removed_rank_goes_and_the_rest_stays()
    {
        SeedFaction();
        var before = FactionFieldFormat.Of(FactionField.Ranks, FactionInput.From(Faction()));

        await PatchAsync(FactionField.Ranks, before, FieldList.Pack([("Läufer", "r2")], ordered: true));

        var rank = Assert.Single(Faction().Ranks);
        Assert.Equal(("r2", 0), (rank.Id, rank.Order));
    }

    [Fact]
    public async Task The_flag_is_one_choice()
    {
        SeedFaction(f => f.IsStateFaction = true);

        await PatchAsync(FactionField.Standing, nameof(FactionStanding.State), nameof(FactionStanding.Bad));

        var faction = Faction();
        Assert.False(faction.IsStateFaction);
        Assert.True(faction.IsBadFaction);
    }

    [Fact]
    public void Every_field_survives_a_round_trip()
    {
        SeedPerson(p => p.Vehicles = [new PersonVehicle { PersonId = "p", Designation = "Sultan", LicensePlate = "LS 1" }]);
        SeedFactionOnly(f => { f.Kind = "Gang"; f.EstimatedMemberCount = 12; f.RecognitionColor = "#B22222"; f.IsBadFaction = true; });
        var person = PersonInput.From(Person());
        var faction = FactionInput.From(Faction());
        var emptyPerson = new PersonInput();
        var emptyFaction = new FactionInput();

        foreach (var field in PersonFieldFormat.All)
        {
            PersonFieldFormat.Set(emptyPerson, field, PersonFieldFormat.Of(field, person));
            Assert.Equal(PersonFieldFormat.Of(field, person), PersonFieldFormat.Of(field, emptyPerson));
        }
        foreach (var field in FactionFieldFormat.All)
        {
            FactionFieldFormat.Set(emptyFaction, field, FactionFieldFormat.Of(field, faction));
            Assert.Equal(FactionFieldFormat.Of(field, faction), FactionFieldFormat.Of(field, emptyFaction));
        }
    }

    [Fact]
    public void A_list_compares_by_content()
    {
        Assert.Equal(FieldList.Pack([("b", null), (" a ", "x")]), FieldList.Pack([("a", " x "), ("b", " "), (" ", null)]));
        Assert.NotEqual(FieldList.Pack([("a", null), ("b", null)], ordered: true), FieldList.Pack([("b", null), ("a", null)], ordered: true));
        Assert.Null(FieldList.Pack([(" ", null)]));
    }

    // person already seeded
    private void SeedFactionOnly(Action<Faction>? configure = null)
    {
        using var db = _ctx.NewContext();
        var faction = Seed.Faction(id: "f");
        faction.SecrecyLevel = DocumentClassification.Fap;
        configure?.Invoke(faction);
        db.Factions.Add(faction);
        db.SaveChanges();
    }
}

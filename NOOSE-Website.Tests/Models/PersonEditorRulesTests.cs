using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Tests.Models;

/// <summary>The pure helpers of the person editor.</summary>
public sealed class PersonEditorRulesTests
{
    private static PersonInput Filled() => new()
    {
        Name = "Milo Varga",
        Aliases = [new() { AliasName = "Der Lotse" }],
        Vehicles = [new() { Designation = "Sultan" }],
    };

    [Fact]
    public void The_alias_line_drops_blanks_and_trims()
    {
        var aliases = AliasLine.Split(" Der Lotse ,, Milo ,");

        Assert.Equal(["Der Lotse", "Milo"], aliases.Select(a => a.AliasName));
        Assert.Equal("Der Lotse, Milo", AliasLine.Join(aliases));
        Assert.Empty(AliasLine.Split(null));
    }

    [Fact]
    public void A_name_with_a_comma_does_not_fit_the_line()
    {
        Assert.True(AliasLine.Fits([new() { AliasName = "Der \"Lotse\" <1>" }]));
        Assert.False(AliasLine.Fits([new() { AliasName = "Varga, Milo" }]));
    }

    [Fact]
    public void A_name_is_the_only_thing_a_record_needs()
    {
        var problem = Assert.Single(PersonEditorRules.Problems(new PersonInput { Name = "  " }, new PersonInput()));

        Assert.Equal(PersonEditorRules.NameMissing, problem.Message);
        Assert.Empty(PersonEditorRules.Problems(new PersonInput { Name = "Milo" }, new PersonInput()));
    }

    [Fact]
    public void Rows_that_would_be_dropped_are_named_in_page_order()
    {
        var input = new PersonInput
        {
            PhoneNumbers = [new() { Designation = "privat" }, new()],
            Locations = [new() { Note = "abends" }],
        };

        var problems = PersonEditorRules.Problems(input, new PersonInput());

        Assert.Equal(
            [PersonEditorRules.NameMissing, PersonEditorRules.NumberMissing, PersonEditorRules.PlaceMissing],
            problems.Select(p => p.Message));
        Assert.Same(input, problems[0].Row);
        Assert.Same(input.PhoneNumbers[0], problems[1].Row);
        Assert.Same(input.Locations[0], problems[2].Row);
    }

    [Fact]
    public void Only_a_new_double_is_refused()
    {
        var start = new PersonInput { Name = "Milo", Weapons = [new() { Text = "Pistole" }, new() { Text = "Pistole" }] };
        var input = new PersonInput
        {
            Name = "Milo",
            Weapons = [new() { Text = "Pistole" }, new() { Text = "Pistole" }],
            Vehicles = [new() { Designation = "Sultan" }, new() { Designation = " sultan " }],
        };

        var problem = Assert.Single(PersonEditorRules.Problems(input, start));

        Assert.Same(input.Vehicles[1], problem.Row);
        Assert.Equal(PersonEditorRules.Repeated, problem.Message);
    }

    [Fact]
    public void An_untouched_form_is_clean()
    {
        Assert.False(PersonEditorRules.IsDirty(new PersonInput(), new PersonInput()));
        Assert.False(PersonEditorRules.IsDirty(Filled(), Filled()));
    }

    [Fact]
    public void Every_kind_of_input_makes_the_form_dirty()
    {
        Action<PersonInput>[] changes =
        [
            i => i.Name = "Milo",
            i => i.Description = "Neu",
            i => i.LifeStatus = LifeStatus.Dead,
            i => i.Classification = Classification.SuspicionCase,
            i => i.SecrecyLevel = DocumentClassification.Sap,
            i => i.Aliases = [],
            i => i.PhoneNumbers.Add(new() { Designation = "privat" }),
            i => i.Vehicles.Add(new() { Designation = "Tornado" }),
            i => i.Weapons.Add(new() { Text = "Messer" }),
            i => i.Locations.Add(new() { Note = "abends" }),
        ];

        foreach (var change in changes)
        {
            var input = Filled();
            change(input);
            Assert.True(PersonEditorRules.IsDirty(input, Filled()));
        }
    }

    [Fact]
    public void An_empty_row_loses_nothing()
    {
        var input = Filled();
        input.Weapons.Add(new());

        Assert.False(PersonEditorRules.IsDirty(input, Filled()));
    }

    [Fact]
    public void The_pen_stands_where_nothing_shows_the_person()
    {
        SectionLink[] links = [new("fotos", "Fotos", "", "", "")];
        var bare = new Person { Name = "Milo" };

        Assert.Equal("stift", PersonEditorRules.Picture(null).Kind);
        Assert.Equal("stift", PersonEditorRules.Picture(PersonPicture.For(bare, links, profileLoaded: true)).Kind);

        bare.Photos = [new PersonPhoto { Id = "f1", OriginalName = "a.png" }];
        Assert.Equal("vorschau", PersonEditorRules.Picture(PersonPicture.For(bare, links, profileLoaded: true)).Kind);
        // without the section the photo stays away
        Assert.Equal("stift", PersonEditorRules.Picture(PersonPicture.For(bare, [], profileLoaded: true)).Kind);
    }
}

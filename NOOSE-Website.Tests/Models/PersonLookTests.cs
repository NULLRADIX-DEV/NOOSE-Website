using NOOSE_Website.Models.People;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>The look as a searchable, audited person field.</summary>
public sealed class PersonLookTests
{
    [Fact]
    public void Search_words_become_stored_fragments()
    {
        Assert.Equal(["\"bart\":\"voll\""], PersonLook.FragmentsFor("Vollbart"));
        Assert.Equal(["\"narbe\"", "\"braue\""], PersonLook.FragmentsFor("narbe"));
    }

    [Fact]
    public void No_beard_is_found_only_by_asking_for_none()
    {
        var beards = PersonLook.FragmentsFor("Bart");

        Assert.Contains("\"bart\":\"voll\"", beards);
        Assert.DoesNotContain("\"bart\":\"keiner\"", beards);
        Assert.Equal(["\"bart\":\"keiner\""], PersonLook.FragmentsFor("kein Bart"));
    }

    // key names are no words
    [Theory]
    [InlineData("maske")]
    [InlineData("blond")]
    [InlineData("rothaarig")]
    [InlineData("gefärbt")]
    [InlineData("merkmale")]
    [InlineData("Alpha")]
    [InlineData("ab")]
    [InlineData(null)]
    public void A_word_naming_no_part_adds_nothing(string? search)
        => Assert.Empty(PersonLook.FragmentsFor(search));

    [Fact]
    public void Nothing_chosen_is_not_stored()
    {
        Assert.Null(PersonLook.Stored(null));
        Assert.Null(PersonLook.Stored(new PersonLook()));
    }

    [Fact]
    public void The_field_round_trips_through_its_text_form()
    {
        var input = new PersonInput { Name = "A", Look = new PersonLook { Beard = BeardStyle.Full } };
        var text = PersonFieldFormat.Of(PersonField.Look, input);

        var other = new PersonInput();
        PersonFieldFormat.Set(other, PersonField.Look, text);

        Assert.Equal(text, PersonFieldFormat.Of(PersonField.Look, other));
        Assert.Equal("Aussehen", PersonFieldDisplay.Label(PersonField.Look));
    }

    [Fact]
    public void The_history_never_says_the_hair_colour()
    {
        var change = Assert.Single(AuditDisplay.Parse(
            """{"Look":["{\"farbe\":\"rot\"}","{\"farbe\":\"blond\",\"bart\":\"voll\"}"]}""", entityType: "Person"));

        Assert.Equal("—", change.Alt);
        Assert.Equal("Vollbart", change.New);
        Assert.Empty(AuditDisplay.Parse("""{"Look":["{\"farbe\":\"rot\"}","{\"farbe\":\"blond\"}"]}""", entityType: "Person"));
    }

    [Fact]
    public void The_history_shows_words_under_Aussehen()
    {
        var change = Assert.Single(AuditDisplay.Parse("""{"Look":[null,"{\"bart\":\"voll\"}"]}""", entityType: "Person"));

        Assert.Equal("Aussehen", change.Field);
        Assert.Equal("—", change.Alt);
        Assert.Equal("Vollbart", change.New);
    }
}

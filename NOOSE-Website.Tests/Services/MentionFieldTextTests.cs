using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>A field shows names, the stored text keeps the tokens, whatever is typed around them.</summary>
public sealed class MentionFieldTextTests
{
    private static readonly string Anna = MentionParser.Token("Person", "11111111-1111-1111-1111-111111111111");
    private static readonly string Ben = MentionParser.Token("Person", "22222222-2222-2222-2222-222222222222");

    private static MentionFieldText Field(string stored)
    {
        var field = new MentionFieldText();
        field.Load(stored, t => t.Id.StartsWith('1') ? "@Anna Berg" : "@Ben");
        return field;
    }

    [Fact]
    public void A_name_stands_where_the_token_is()
    {
        var field = Field($"Mit {Anna} und {Ben}.");

        Assert.Equal("Mit @Anna Berg und @Ben.", field.Shown);
        Assert.Equal($"Mit {Anna} und {Ben}.", field.Stored);
    }

    [Fact]
    public void An_unknown_name_never_shows_its_token()
    {
        var field = new MentionFieldText();
        field.Load(Anna, _ => null);

        Assert.Equal(MentionFieldText.Pending, field.Shown);
        Assert.Equal(Anna, field.Stored);
    }

    [Theory]
    [InlineData("Heute mit @Anna Berg und @Ben.", "Heute mit {a} und {b}.")]
    [InlineData("Mit @Anna Berg und @Ben. Ende", "Mit {a} und {b}. Ende")]
    [InlineData("Mit @Anna Bergs Wagen und @Ben.", "Mit {a}s Wagen und {b}.")]
    [InlineData("Mit @@Anna Berg und @Ben.", "Mit @{a} und {b}.")]
    [InlineData("Mit @Anna Berg, @Ben.", "Mit {a}, {b}.")]
    [InlineData("Mit @Anna Ber und @Ben.", "Mit @Anna Ber und {b}.")]
    [InlineData("Mit @AnXna Berg und @Ben.", "Mit @AnXna Berg und {b}.")]
    [InlineData("Mit und @Ben.", "Mit und {b}.")]
    [InlineData("", "")]
    public void Typing_keeps_every_name_it_does_not_change(string shown, string stored)
    {
        var field = Field($"Mit {Anna} und {Ben}.");

        Assert.True(field.Edit(shown));

        Assert.Equal(shown, field.Shown);
        Assert.Equal(stored.Replace("{a}", Anna, StringComparison.Ordinal).Replace("{b}", Ben, StringComparison.Ordinal), field.Stored);
    }

    [Fact]
    public void Two_people_of_one_name_keep_their_own_token()
    {
        var field = new MentionFieldText();
        field.Load($"{Anna} {Ben}", _ => "@Ben");

        field.Edit("@Ben und @Ben");

        Assert.Equal($"{Anna} und {Ben}", field.Stored);
    }

    [Fact]
    public void Other_line_endings_are_no_change()
    {
        var field = Field($"Eins\r\n{Anna}");

        Assert.False(field.Edit("Eins\n@Anna Berg"));
        Assert.True(field.Edit("Eins\n@Anna Berg\nZwei"));
        Assert.Equal($"Eins\n{Anna}\nZwei", field.Stored);
    }

    [Fact]
    public void A_place_on_the_screen_leads_to_the_stored_text()
    {
        var field = Field($"Mit {Anna}.");

        Assert.Equal(4, field.StoredIndex(4));
        // within the name counts as behind it
        Assert.Equal(4 + Anna.Length, field.StoredIndex(7));
        Assert.Equal(field.Stored.Length, field.StoredIndex(field.Shown.Length));
        Assert.True(field.Covers(4));
        Assert.False(field.Covers(3));
    }

    [Fact]
    public void A_kept_draft_gets_its_tokens_back()
    {
        var field = Field($"Mit {Anna} und {Ben}.");

        Assert.Equal(field.Stored, MentionFieldText.Restore(field.Shown, field.References));
        Assert.Equal($"Nur {Ben}.", MentionFieldText.Restore("Nur @Ben.", field.References));
        // a draft from before this
        Assert.Equal($"Mit {Anna}", MentionFieldText.Restore($"Mit {Anna}", null));
    }

    [Fact]
    public void A_pasted_picture_is_named_without_an_at_sign()
        => Assert.Equal("[Bild]", MentionFieldText.LabelOf(nameof(TextImage), "Bild"));
}

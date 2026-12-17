using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Tests.Services.Public;

/// <summary>Desk lines to a citizen: what is stored, what the editor gets, what readers see.</summary>
public sealed class CitizenMessageFormatTests
{
    [Fact]
    public void Clean_keeps_formatting_and_drops_scripts()
        => Assert.Equal("<p><strong>Hallo</strong> <a href=\"https://fibhq.com\">Link</a></p>",
            CitizenMessageFormat.CleanHtml(
                "<p><strong>Hallo</strong> <a href=\"https://fibhq.com\" onclick=\"x()\">Link</a></p><script>x()</script>",
                100));

    [Theory]
    [InlineData("")]
    [InlineData("<p><br></p>")]
    [InlineData("<p>   </p><p><br></p>")]
    public void Clean_refuses_an_empty_message(string html)
        => Assert.Throws<InvalidOperationException>(() => CitizenMessageFormat.CleanHtml(html, 100));

    [Fact]
    public void Clean_refuses_an_inline_picture()
        => Assert.Throws<InvalidOperationException>(() =>
            CitizenMessageFormat.CleanHtml("<p>Bild <img src=\"data:image/png;base64,AAAA\"></p>", 100));

    [Fact]
    public void The_limit_counts_visible_text_not_markup()
    {
        var bold = "<p><strong>" + new string('a', 10) + "</strong></p>";
        Assert.Equal(bold, CitizenMessageFormat.CleanHtml(bold, 10));
        Assert.Throws<InvalidOperationException>(() =>
            CitizenMessageFormat.CleanHtml("<p>" + new string('a', 11) + "</p>", 10));
    }

    [Fact]
    public void Plain_text_becomes_paragraphs_with_blank_lines_kept_and_escaped()
        => Assert.Equal("<p>Sehr geehrter Herr A &amp; B,</p><p><br></p><p>&lt;bitte&gt; melden.</p>",
            CitizenMessageFormat.FromPlain("Sehr geehrter Herr A & B,\r\n\r\n<bitte> melden.\n"));

    [Fact]
    public void A_plain_line_reaches_the_editor_as_paragraphs_and_a_rich_one_unchanged()
    {
        Assert.Equal("<p>a</p><p>b</p>", CitizenMessageFormat.ToEditor("a\nb", isHtml: false));
        Assert.Equal("<p>a</p>", CitizenMessageFormat.ToEditor("<p>a</p>", isHtml: true));
    }

    [Fact]
    public void Plain_reading_keeps_lines_lists_and_decodes_entities()
        => Assert.Equal("Hallo A & B,\n\n• eins\n• zwei\nGruß",
            CitizenMessageFormat.ToPlain(
                "<p>Hallo A &amp; B,</p><p><br></p><ol><li>eins</li><li>zwei</li></ol><p>Gruß</p>", isHtml: true));

    [Fact]
    public void Plain_reading_leaves_a_plain_line_alone()
        => Assert.Equal("a <b> c", CitizenMessageFormat.ToPlain("  a <b> c ", isHtml: false));

    [Fact]
    public void Plain_text_survives_the_round_trip()
    {
        const string letter = "Sehr geehrte Frau X,\n\nwir prüfen <Ihr> Anliegen.\nGruß";
        Assert.Equal(letter, CitizenMessageFormat.ToPlain(CitizenMessageFormat.FromPlain(letter), isHtml: true));
    }
}

using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Handbook;
using NOOSE_Website.Services.Handbook;

namespace NOOSE_Website.Tests.Services.Handbook;

/// <summary>The glossary pass is remembered per text and generation, and must equal the uncached pass.</summary>
public sealed class GlossaryAnnotateCacheTests
{
    private static GlossaryTermView Term(string id, string term, string definition, string? synonyms = null)
        => new(id, term, synonyms, definition, null, null, null);

    private static readonly GlossaryMatcher Standard = GlossaryMatcher.Build(
    [
        Term("t-vs", "Verschlusssache", "Ein Inhalt, den nur die Führung sieht.", "VS"),
        Term("t-fahndung", "Fahndung", "Die öffentliche Ausschreibung einer Person."),
        Term("t-agent", "Agent", "Ein Mitglied des FIB."),
        Term("t-senior", "Senior Special Agent", "Der dritte Dienstgrad."),
    ]);

    /// <summary>The inputs of <c>GlossaryHtmlTests</c>, so the cached and the plain pass are compared on the same cases.</summary>
    public static TheoryData<string> Inputs =>
    [
        "<p>Eine Fahndung ist eine Fahndung.</p>",
        "<p>eine fahndung läuft</p>",
        "<p>Eine Verschlusssache ist eine VS.</p>",
        "<p>Ein Agent legt eine Fahndung an.</p>",
        "<p>Ein Senior Special Agent entscheidet.</p>",
        "<p>Senior Special Agent und noch ein Senior Special Agent.</p>",
        "<p><a href=\"/x\">Zur Fahndung</a></p>",
        "<p><span class=\"erwaehnung erwaehnung-vs\">Verschlusssache</span></p>",
        "<p><img src=\"/bilder/fahndung.png\" alt=\"Fahndung\" /></p>",
        "<p>a &lt; b, eine Fahndung &amp; mehr</p>",
        "<p>Die Überprüfung einer Fahndung in Köln.</p>",
        "<p>Ein Senior Special Agent.</p>",
        "<p>Die Fahndung<b>sliste</b> ist lang.</p>",
        "<p>Die <b>Sonder</b>fahndung läuft.</p>",
        "<p>Die Fahndung<b> läuft</b>.</p>",
        "<p>Die Fahndung</p><p>sliste</p>",
        "<p>Die Fahndung<br>sliste</p>",
        "<p>Nichts zu markieren.</p>",
        "",
    ];

    [Fact]
    public void Same_html_same_generation_parses_once()
    {
        using var cache = new GlossaryAnnotateCache();

        var first = cache.Annotate("<p>Eine Fahndung.</p>", Standard, 1);
        var second = cache.Annotate("<p>Eine Fahndung.</p>", Standard, 1);

        Assert.Equal(1, cache.Misses);
        Assert.Equal(first, second);
    }

    [Fact]
    public void New_generation_annotates_again()
    {
        using var cache = new GlossaryAnnotateCache();

        cache.Annotate("<p>Eine Fahndung.</p>", Standard, 1);
        cache.Annotate("<p>Eine Fahndung.</p>", Standard, 2);

        Assert.Equal(2, cache.Misses);
    }

    [Fact]
    public void Another_text_is_its_own_entry()
    {
        using var cache = new GlossaryAnnotateCache();

        cache.Annotate("<p>Eine Fahndung.</p>", Standard, 1);
        cache.Annotate("<p>Ein Agent.</p>", Standard, 1);

        Assert.Equal(2, cache.Misses);
    }

    [Theory]
    [MemberData(nameof(Inputs))]
    public void Output_equals_uncached_Annotate_for_the_existing_GlossaryHtmlTests_cases(string html)
    {
        using var cache = new GlossaryAnnotateCache();
        var expected = GlossaryHtml.Annotate(html, Standard);

        Assert.Equal(expected, cache.Annotate(html, Standard, 1));
        Assert.Equal(expected, cache.Annotate(html, Standard, 1));
    }

    [Fact]
    public void Oversized_html_is_not_cached()
    {
        using var cache = new GlossaryAnnotateCache();
        var html = "<p>" + new string('x', GlossaryAnnotateCache.MaxLength) + " Fahndung</p>";

        var first = cache.Annotate(html, Standard, 1);
        cache.Annotate(html, Standard, 1);

        Assert.Equal(2, cache.Misses);
        Assert.Equal(GlossaryHtml.Annotate(html, Standard), first);
    }

    [Fact]
    public void An_empty_glossary_passes_the_text_through()
    {
        using var cache = new GlossaryAnnotateCache();

        Assert.Equal("<p>Fahndung</p>", cache.Annotate("<p>Fahndung</p>", GlossaryMatcher.Empty, 1));
    }
}

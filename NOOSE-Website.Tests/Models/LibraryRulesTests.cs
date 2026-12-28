using System.Runtime.CompilerServices;
using System.Text.Json;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Library;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Models;

/// <summary>Rows, filters and pages of the library.</summary>
public sealed class LibraryRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

    private static DocumentListItem Item(string id, string? category = "Leitfaden", int days = 0, bool pinned = false,
        DocumentClassification level = DocumentClassification.None)
        => new(id, $"Titel {id}", category, level, Now.AddDays(-days), pinned);

    private static LibraryFile File(string id, string type, string name = "plan.pdf", long size = 2048) => new()
    {
        Id = id, Title = $"Datei {id}", ContentType = type, OriginalName = name, SizeBytes = size, CreatedAt = Now,
    };

    [Fact]
    public void Pinned_documents_lead_only_the_newest_order()
    {
        var items = new[] { Item("a", days: 1), Item("b", days: 9, pinned: true), Item("c") };

        Assert.Equal(["b", "c", "a"], DocumentRules.Ordered(items, DocumentRules.Newest).Select(i => i.Id));
        Assert.Equal(["a", "b", "c"], DocumentRules.Ordered(items, DocumentRules.ByTitle).Select(i => i.Id));
        Assert.Equal("Angepinnt", DocumentRules.View(items[1], DocumentRules.Newest, null, partner: false).Group);
        Assert.Null(DocumentRules.View(items[1], DocumentRules.ByTitle, null, partner: false).Group);
    }

    [Theory]
    [InlineData(null, null, "formular", "f")]
    [InlineData("angepinnt", null, null, "p")]
    [InlineData(null, "leitfaden", null, "a,p")]
    [InlineData(null, null, "titel", "a,f,p")]
    public void Filters_and_search_work_together(string? show, string? category, string? search, string expected)
    {
        var items = new[] { Item("a"), Item("f", "Formular"), Item("p", pinned: true) };

        Assert.Equal(expected.Split(','), items.Where(i => DocumentRules.Matches(i, new(show, category), search)).Select(i => i.Id));
    }

    [Fact]
    public void Partners_never_read_a_level_nor_our_records()
    {
        var item = Item("a", level: DocumentClassification.Tru);

        var row = DocumentRules.View(item, DocumentRules.Newest, null, partner: true);

        Assert.Null(row.Status);
        Assert.DoesNotContain(row.Preview.Facts, f => f.Label == "Freigabe" && f.Value.Length > 0);
        Assert.Equal(["Alle Dokumente", "Lesen", "Angaben"], DocumentRules.Sections("a", partner: true, readers: false).Select(l => l.Name));
        Assert.Contains(DocumentRules.Sections("a", partner: false, readers: true), l => l.Slug == DocumentRules.Readers);
        Assert.DoesNotContain(DocumentRules.Sections("a", partner: false, readers: false), l => l.Slug == DocumentRules.Readers);
        Assert.Null(DocumentRules.Facts(new Document { Title = "x", SecrecyLevel = DocumentClassification.Tru }, partner: true, tags: null)
            .Single(f => f.Label == "Freigabe").Value);
    }

    [Fact]
    public void An_unknown_page_reads_the_document()
    {
        var links = DocumentRules.Sections("a", partner: false, readers: false);

        // closed pages too
        Assert.Equal("Lesen", DocumentRules.Find(links, DocumentRules.Readers).Name);
        Assert.Equal("Lesen", DocumentRules.Find(links, null).Name);
        Assert.Equal("Akten", DocumentRules.Find(links, DocumentRules.Records).Name);
    }

    [Theory]
    [InlineData("<p>Ganz</p>", "<p>Ganz</p>")]
    [InlineData("<p>Halb</p><img src=\"data:abc", "<p>Halb</p>")]
    [InlineData("<p>Frag @{Person:abc", "<p>Frag ")]
    [InlineData(" ", null)]
    [InlineData(null, null)]
    public void A_cut_text_ends_before_the_broken_part(string? html, string? expected)
        => Assert.Equal(expected, DocumentRules.Opening(html));

    [Fact]
    public void A_picture_opens_large_and_another_file_is_downloaded()
    {
        var picture = FileRules.View(File("b", "image/png", "foto.png"), DocumentRules.Newest);
        var paper = FileRules.View(File("p", "application/pdf"), DocumentRules.Newest);

        Assert.Equal("/dateien/bibliothek/b?inline=true", picture.Picture);
        Assert.Null(paper.Picture);
        Assert.Equal("/dateien/bibliothek/p", paper.Href);
        // a look at the file is on record, so pointing at a row must not load it
        Assert.All(new[] { picture, paper }, row => Assert.DoesNotContain("/dateien/", row.Scene.ToAttribute(), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("image/png", "a.png", "Bild")]
    [InlineData("application/pdf", "a.pdf", "PDF")]
    [InlineData("application/vnd.ms-excel", "a.xlsx", "XLSX")]
    [InlineData("application/octet-stream", "ohne", "Datei")]
    public void A_file_is_named_by_its_kind(string type, string name, string expected)
        => Assert.Equal(expected, FileRules.Word(File("x", type, name)));

    [Fact]
    public void Sizes_read_german()
    {
        Assert.Equal("512 B", FileRules.Size(512));
        Assert.Equal("1,5 KB", FileRules.Size(1536));
        Assert.Equal("2,5 MB", FileRules.Size(5 * 512 * 1024));
    }

    [Fact]
    public void The_sheet_beside_a_text_carries_no_words_of_it()
    {
        var scene = Scenes.Follow("Leitfaden", "Vernehmung", "Entwurf");
        using var json = JsonDocument.Parse(scene.ToAttribute());

        Assert.True(json.RootElement.GetProperty("data").GetProperty("folgt").GetBoolean());
        Assert.False(json.RootElement.GetProperty("data").TryGetProperty("text", out _));
        var script = Script("buehne.js");
        Assert.Contains("[data-mitlesen]", script, StringComparison.Ordinal);
        foreach (var page in new[] { "Documents/DocumentView", "Documents/DocumentEditor", "Regulation/RegulationEditor", "Regulation/RegulationParagraphDetail" })
        {
            Assert.Contains("<div data-mitlesen>", System.IO.File.ReadAllText(Path.Combine(Project(), "Components", "Pages", $"{page}.razor")), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_card_index_is_known_to_the_stage()
    {
        Assert.Contains("...NACHSCHLAGEN,", Script("buehne.js"), StringComparison.Ordinal);
        Assert.Contains("kartei", Script("nachschlage-bilder.js"), StringComparison.Ordinal);
        Assert.Contains("\"karten\":18", ReferenceScenes.Cards(90, 80, [3, 70]).ToAttribute(), StringComparison.Ordinal);
        Assert.Contains("\"offen\":[3]", ReferenceScenes.Cards(90, 80, [3, 70]).ToAttribute(), StringComparison.Ordinal);
    }

    private static string Script(string name) => System.IO.File.ReadAllText(Path.Combine(Project(), "wwwroot", "nr", name));

    private static string Project([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));
}

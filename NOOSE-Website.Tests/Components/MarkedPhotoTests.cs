using Bunit;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Components;

/// <summary>Photos with marks in lists and on paper.</summary>
public sealed class MarkedPhotoTests
{
    private static PhotoMarkSet Marks(string? text)
        => PhotoMarkRules.Apply(PhotoMarkSet.Empty, [new(null, "kreis", [0.2, 0.2, 0.6, 0.6], text)], 1.5, "falke", DateTime.UtcNow);

    [Fact]
    public async Task A_line_shows_the_photo_and_its_marks()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;

        var line = context.Render<Entry>(p => p.Add(e => e.Item, new EntryView("Hof.png") { Thumb = new ThumbView("/dateien/personen/foto/1", Marks(null)) }));

        Assert.Equal("0 0 72 48", line.Find(".bildchen svg").GetAttribute("viewBox"));
        Assert.Equal("lazy", line.Find(".bildchen img").GetAttribute("loading"));
    }

    [Fact]
    public async Task Without_marks_there_is_no_layer()
    {
        await using var context = new BunitContext();

        var photo = context.Render<MarkedPrint>(p => p.Add(m => m.Url, "/dateien/personen/foto/1").Add(m => m.Name, "Hof.png").Add(m => m.Marks, PhotoMarkSet.Empty));

        Assert.Empty(photo.FindAll("svg"));
        Assert.Equal("Hof.png", photo.Find("figcaption").TextContent);
    }

    [Fact]
    public async Task Paper_shows_the_words_of_a_mark_as_text()
    {
        await using var context = new BunitContext();

        var photo = context.Render<MarkedPrint>(p => p.Add(m => m.Url, "/dateien/personen/foto/1").Add(m => m.Name, "Hof.png").Add(m => m.Marks, Marks("<b>Narbe")));

        Assert.Equal("<b>Narbe", photo.Find(".druck-foto-text").TextContent);
        Assert.Contains("left:40%;top:60%", photo.Find(".druck-foto-text").GetAttribute("style"), StringComparison.Ordinal);
        Assert.Equal(2, photo.FindAll("svg path").Count);
    }
}

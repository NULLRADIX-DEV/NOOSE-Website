using Bunit;
using Microsoft.AspNetCore.Components.Web;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Components;

/// <summary>The overview shows one topic at a time and says which.</summary>
public sealed class RecordOverviewTests
{
    private static readonly Scene Picture = Scenes.Figure("schrift");

    private static IRenderedComponent<RecordOverview> Render(BunitContext context, IReadOnlyList<OverviewTopic> topics)
        => context.Render<RecordOverview>(p => p.Add(o => o.Name, "Milo Varga")
            .Add(o => o.Facts, new List<FactView> { new("Lage", "Zur Fahndung", Urgent: true) })
            .Add(o => o.Scene, Picture)
            .Add(o => o.Topics, topics)
            .Add(o => o.Loaded, true));

    private static readonly IReadOnlyList<OverviewTopic> Topics =
    [
        OverviewTopics.Happened(Enumerable.Range(0, 8).Select(i => new EntryView($"Ereignis {i}", "26.12.", More: "Mehr dazu")).ToList(), "Nichts",
            Picture, new SectionLink("historie", "Ganzer Zeitstrahl", "Verlauf", "Was?", "/personen/p1?tab=historie")),
        OverviewTopics.Waiting([new UrgentView("Frist", "läuft ab", null, true)], [], null),
        new("umfeld", "Umfeld", [], "Noch keine Verbindungen.", Picture),
        new("unterlagen", "Unterlagen", null, "Leer", Picture),
    ];

    [Fact]
    public async Task The_first_topic_is_open_and_cut_short()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;

        var overview = Render(context, Topics);

        Assert.Equal("Zuletzt passiert", overview.Find("[aria-selected=true]").TextContent.Trim());
        Assert.Equal(OverviewTopics.RowLimit, overview.FindAll("#sicht .eintrag").Count);
        Assert.Equal("/personen/p1?tab=historie", overview.Find("a.ganz").GetAttribute("href"));
        Assert.Contains("Mehr dazu", overview.Find(".kapitel").GetAttribute("data-vorschau"), StringComparison.Ordinal);
        Assert.Equal("1 dringend", overview.Find(".sichten b").TextContent.Trim());
    }

    [Fact]
    public async Task A_click_and_the_arrow_keys_change_the_topic()
    {
        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var overview = Render(context, Topics);

        await overview.FindAll("[role=tab]")[2].ClickAsync(new MouseEventArgs());
        Assert.Equal("Umfeld", overview.Find("[aria-selected=true]").TextContent.Trim());
        Assert.Equal("Noch keine Verbindungen.", overview.Find("#sicht .lead").TextContent);
        Assert.Null(overview.Find(".kapitel").GetAttribute("data-vorschau"));
        Assert.Empty(overview.FindAll("a.ganz"));

        await overview.Find(".sichten").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowRight" });
        Assert.Equal("Unterlagen", overview.Find("[aria-selected=true]").TextContent.Trim());
        // still loading: no sentence that nothing is there
        Assert.Empty(overview.FindAll("#sicht .lead"));

        await overview.Find(".sichten").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowRight" });
        Assert.Equal("Zuletzt passiert", overview.Find("[aria-selected=true]").TextContent.Trim());
    }
}

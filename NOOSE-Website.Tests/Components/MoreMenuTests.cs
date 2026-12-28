using Bunit;
using Microsoft.AspNetCore.Components;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Components;

/// <summary>The one menu and the closer filter of the side list.</summary>
public sealed class MoreMenuTests
{
    private static RenderFragment Entry(string text) => b => b.AddMarkupContent(0, $"<button type=\"button\">{text}</button>");

    [Theory]
    [InlineData("Mehr", true)]
    [InlineData("Verschieben", false)]
    public async Task Only_Mehr_may_give_way_to_its_single_entry(string title, bool expected)
    {
        await using var context = new BunitContext();

        var menu = context.Render<MoreMenu>(p => p.Add(m => m.Title, title).Add(m => m.ChildContent, Entry("Entfernen")));

        Assert.Equal(expected, menu.Find("details.menu").HasAttribute("data-mehr"));
        Assert.Equal(title, menu.Find("summary").TextContent.Trim());
        // opened by the script, above everything else
        Assert.Equal("manual", menu.Find("details.menu > div").GetAttribute("popover"));
    }

    [Fact]
    public async Task A_group_names_itself_and_what_removes_stands_apart()
    {
        await using var context = new BunitContext();

        var group = context.Render<MenuGroup>(p => p.Add(g => g.Title, "Entfernen").Add(g => g.Apart, true).Add(g => g.ChildContent, Entry("Löschen")));

        Assert.Equal("Entfernen", group.Find("section.weg[role=group]").GetAttribute("aria-label"));
        Assert.Equal("Entfernen", group.Find("h3").TextContent);
    }

    private static async Task<string?> CloserAsync(string preset, params (string Name, string? Value)[] details)
    {
        await using var context = new BunitContext();
        var shell = new ShellPageState();
        IReadOnlyList<ListPreset> presets = [new("alle", "Alle")];
        context.Render<ListFilters>(p => p.AddCascadingValue(shell)
            .Add(f => f.Presets, presets)
            .Add(f => f.Preset, preset)
            .Add(f => f.OpenDetailed, () => { })
            .Add(f => f.Details, details));
        var side = context.Render(shell.Side!);

        // an action of its own, not one of the filters
        Assert.DoesNotContain(side.FindAll("li"), li => li.TextContent.Contains("Genauer", StringComparison.Ordinal));
        Assert.StartsWith("Genauer filtern", side.Find(".genauer button").TextContent.Trim(), StringComparison.Ordinal);
        return side.FindAll(".genauer b").SingleOrDefault()?.TextContent;
    }

    [Fact]
    public async Task The_closer_filter_says_how_much_is_set()
    {
        (string, string?)[] details = [("q", "varga"), ("status", "Offen"), ("archiv", null), ("freigabe", "VsNfd"), ("ordnung", "name")];

        Assert.Equal("2 gesetzt", await CloserAsync(ListFilters.CustomKey, details));
        Assert.Null(await CloserAsync("alle", details));
    }
}

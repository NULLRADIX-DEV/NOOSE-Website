using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.LeadDesk;

namespace NOOSE_Website.Tests.Models;

/// <summary>The bin by day and kind.</summary>
public sealed class TrashRowsTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private static readonly IReadOnlyList<TrashKind> Kinds =
    [
        new("personen", "Personen", "", "/personen"), new("aufgaben", "Aufgaben", "", "/aufgaben"), new("tickets", "Tickets", "", "/tickets"), new("neuland", "Neuland", "", "/"),
    ];

    private static TrashItem Item(string id, string kind, double daysAgo, string? by = null, string? byId = null)
        => new(kind, id, $"Titel {id}", $"X-{id}", "Einzelheit · mehr", Now.AddDays(-daysAgo)) { DeletedBy = by, DeletedById = byId };

    private static readonly TrashItem[] Items = [Item("a", "personen", 0.1, "Falke", "f"), Item("b", "aufgaben", 1, "Luchs", "l"), Item("c", "personen", 12)];

    [Fact]
    public void Full_kinds_stand_in_their_group_with_their_number()
    {
        var blocks = TrashRows.Blocks(Kinds, Items, null, allKinds: false);

        Assert.Equal(new string?[] { null, "Akten", "Dienst", "Arten" }, blocks.Select(b => b.Title));
        Assert.Equal(3, blocks[0].Links[0].Count);
        Assert.True(blocks[0].Links[0].Current);
        Assert.Equal(("Personen", 2, "/papierkorb?tab=personen"), (blocks[1].Links[0].Label, blocks[1].Links[0].Count!.Value, blocks[1].Links[0].Href));
    }

    [Fact]
    public void Empty_kinds_show_on_demand_or_when_opened_and_a_new_one_is_never_lost()
    {
        var all = TrashRows.Blocks(Kinds, Items, null, allKinds: true).SelectMany(b => b.Links).Select(l => l.Label).ToList();

        Assert.Contains("Tickets", all);
        Assert.Contains("Neuland", all);
        Assert.Contains(TrashRows.Blocks(Kinds, Items, "tickets", allKinds: false).SelectMany(b => b.Links), l => l is { Label: "Tickets", Current: true });
    }

    [Theory]
    [InlineData("PERSONEN", "personen")]
    [InlineData("gibtsnicht", null)]
    [InlineData(null, null)]
    public void An_old_address_opens_its_kind_and_anything_else_all(string? tab, string? kind)
        => Assert.Equal(kind, TrashRows.Kind(Kinds, tab)?.Key);

    [Fact]
    public void The_sentence_names_the_last_deletion()
    {
        Assert.Equal("Drei Einträge, zuletzt gelöscht heute von Falke.", TrashRows.Sentence(Items, Now));
        Assert.Equal("Hier liegt nichts.", TrashRows.Sentence([], Now));
    }

    [Fact]
    public void Rows_go_by_day_and_say_who_deleted_them()
    {
        var lines = TrashRows.Ordered(Items, Kinds, TrashRows.ByDay);
        var views = lines.Select(l => TrashRows.View(l, TrashRows.ByDay, mixed: true, Now)).ToList();

        Assert.Equal(new[] { "a", "b", "c" }, lines.Select(l => l.Item.Id));
        Assert.Equal(new[] { "Heute", "Gestern" }, views.Take(2).Select(v => v.Group));
        Assert.StartsWith("Falke, ", views[0].Status, StringComparison.Ordinal);
        // unknown stays out, never a dash
        Assert.DoesNotContain(",", views[2].Status, StringComparison.Ordinal);
        Assert.Equal("Personen, Einzelheit, mehr", views[0].Place);
    }

    [Fact]
    public void Filters_and_search_work_on_the_returned_rows_only()
    {
        Assert.Equal(new[] { "a" }, Items.Where(i => TrashRows.Matches(i, new TrashFilter(Mine: true), "f", Now)).Select(i => i.Id));
        // without an account nothing is one's own
        Assert.DoesNotContain(Items, i => TrashRows.Matches(i, new TrashFilter(Mine: true), null, Now));
        Assert.Equal(new[] { "a", "b" }, Items.Where(i => TrashRows.Matches(i, new TrashFilter(ThisWeek: true), null, Now)).Select(i => i.Id));
        Assert.Equal(new[] { "b" }, Items.Where(i => TrashRows.Found(i, "luchs")).Select(i => i.Id));
        Assert.Equal(new[] { "c" }, Items.Where(i => TrashRows.Found(i, " x-c ")).Select(i => i.Id));
    }
}

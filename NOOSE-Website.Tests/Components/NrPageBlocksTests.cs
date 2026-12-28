using System.Runtime.CompilerServices;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Tests.Components;

/// <summary>Table, board, month and conversation: what they ask of the page and what they say.</summary>
public sealed class NrPageBlocksTests
{
    private sealed record Person(string Id, string Name, string Number);

    private static readonly Person[] People = [new("1", "Agent Keller", "4711"), new("2", "Agent Sommer", "4620")];

    private static readonly TableColumn<Person>[] Columns =
    [
        new("Name", p => b => b.AddContent(0, p.Name), "name"),
        new("Dienstnummer", p => b => b.AddContent(0, p.Number), "nummer", Right: true),
        new("Abteilung", _ => b => b.AddContent(0, "CID")),
    ];

    private static string Sheet([CallerFilePath] string here = "")
        => File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "wwwroot", "nr", "weitere.css"));

    private static BunitContext Context()
    {
        var context = new BunitContext();
        context.Services.AddLogging();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context;
    }

    private static IRenderedComponent<DataTable<Person>> Table(BunitContext context, List<ListRequest> asked)
    {
        Func<ListRequest, CancellationToken, Task<ListPage<Person>>> load = (request, _) =>
        {
            asked.Add(request);
            return Task.FromResult(new ListPage<Person>(People, People.Length));
        };
        Func<Person, string> href = p => $"/personal/{p.Id}";
        return context.Render<DataTable<Person>>(p => p
            .Add(t => t.Load, load)
            .Add(t => t.Columns, Columns)
            .Add(t => t.Href, href)
            .Add(t => t.Label, "Agenten")
            .Add(t => t.EmptyTitle, "Niemand da")
            .Add(t => t.EmptyText, "Noch kein Agent."));
    }

    [Fact]
    public async Task Every_column_name_reaches_the_phone_layout()
    {
        await using var context = Context();

        var table = Table(context, []);

        table.WaitForAssertion(() => Assert.Equal(2, table.FindAll("tbody a").Count));
        foreach (var row in table.FindAll("tbody tr"))
        {
            Assert.Equal(Columns.Select(c => c.Name), row.QuerySelectorAll("td").Select(td => td.GetAttribute("data-name")));
            Assert.Single(row.QuerySelectorAll("a"));
        }
        Assert.Contains("content: attr(data-name)", Sheet(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sorting_is_announced()
    {
        await using var context = Context();
        var asked = new List<ListRequest>();
        var table = Table(context, asked);
        table.WaitForAssertion(() => Assert.Equal(2, table.FindAll("tbody a").Count));
        Assert.Equal(new[] { "none", "none", null }, table.FindAll("th").Select(th => th.GetAttribute("aria-sort")));

        table.FindAll("th button")[1].Click();

        table.WaitForAssertion(() => Assert.Equal("Sortiert nach Dienstnummer, aufsteigend. 2 Treffer",
            table.Find("[role=status]").TextContent));
        Assert.Equal("ascending", table.FindAll("th")[1].GetAttribute("aria-sort"));
        Assert.Equal(new ListSort("nummer", false), Assert.Single(asked[^1].Sorts));

        table.FindAll("th button")[1].Click();

        table.WaitForAssertion(() => Assert.Contains("absteigend", table.Find("[role=status]").TextContent, StringComparison.Ordinal));
        Assert.Equal("descending", table.FindAll("th")[1].GetAttribute("aria-sort"));
    }

    [Fact]
    public async Task A_late_answer_does_not_replace_newer_rows()
    {
        var first = new TaskCompletionSource<ListPage<Person>>();
        using var steps = new RowSteps<Person>(p => p.Id, ex => Assert.Fail(ex.Message));

        var late = steps.FillAsync((_, _) => first.Task, RowPaging.PageSize, [], "alt");
        var taken = await steps.FillAsync((_, _) => Task.FromResult(new ListPage<Person>([People[1]], 1)), RowPaging.PageSize, [], "neu");
        first.SetResult(new ListPage<Person>(People, 2));

        Assert.True(taken);
        Assert.False(await late);
        Assert.Equal(People[1], Assert.Single(steps.Rows!));
        Assert.False(steps.Filling);
    }

    [Fact]
    public async Task A_failed_load_says_so_and_keeps_no_late_rows()
    {
        var reported = 0;
        using var steps = new RowSteps<Person>(p => p.Id, _ => reported++);

        var taken = await steps.FillAsync((_, _) => throw new InvalidOperationException(), RowPaging.PageSize, [], null);

        Assert.False(taken);
        Assert.True(steps.Failed);
        Assert.Null(steps.Rows);
        Assert.Equal(1, reported);
    }

    private static BoardColumn<string>[] Cards(string[] open, string[] working)
        => [new("offen", "Offen", open), new("arbeit", "In Arbeit", working)];

    [Fact]
    public async Task Board_moves_without_a_mouse()
    {
        await using var context = Context();
        var moves = new List<BoardMove<string>>();
        Func<string, BoardCardView> view = card => new(card, $"Karte {card}", ["Normal"]);
        var board = context.Render<Board<string>>(p => p
            .Add(b => b.Columns, Cards(["a"], []))
            .Add(b => b.View, view)
            .Add(b => b.OnMove, (BoardMove<string> move) => moves.Add(move)));

        var button = board.Find("details.menu button");
        Assert.Equal("Nach In Arbeit", button.TextContent.Trim());
        button.Click();

        Assert.Equal(new BoardMove<string>("a", "offen", "arbeit"), Assert.Single(moves));
        // nothing moves until the page says so
        Assert.Single(board.FindAll("ul")[0].QuerySelectorAll("li"));
        Assert.Empty(board.Find("[role=status]").TextContent);

        board.Render(p => p.Add(b => b.Columns, Cards([], ["a"])));

        Assert.Single(board.FindAll("ul")[1].QuerySelectorAll("li"));
        Assert.Equal("Karte a verschoben nach In Arbeit", board.Find("[role=status]").TextContent);
    }

    [Fact]
    public async Task A_card_says_what_presses()
    {
        await using var context = Context();
        Func<string, BoardCardView> view = card => new(card, card, ["Normal"], Alarm: card == "a" ? "Überfällig" : null);

        var board = context.Render<Board<string>>(p => p.Add(b => b.Columns, Cards(["a", "b"], [])).Add(b => b.View, view));

        Assert.Equal("Überfällig", Assert.Single(board.FindAll(".brett .alarm")).TextContent);
    }

    [Fact]
    public async Task Board_asks_the_same_when_a_card_is_dropped()
    {
        await using var context = Context();
        var moves = new List<BoardMove<string>>();
        Func<string, BoardCardView> view = card => new(card, card, []);
        var board = context.Render<Board<string>>(p => p
            .Add(b => b.Columns, Cards(["a"], []))
            .Add(b => b.View, view)
            .Add(b => b.OnMove, (BoardMove<string> move) => moves.Add(move)));

        board.Find("li").DragStart();
        board.FindAll("ul")[1].Drop();

        Assert.Equal(new BoardMove<string>("a", "offen", "arbeit"), Assert.Single(moves));
    }

    [Fact]
    public async Task A_card_goes_only_where_the_page_allows_it()
    {
        await using var context = Context();
        var moves = new List<BoardMove<string>>();
        Func<string, BoardCardView> view = card => new(card, card, []);
        Func<string, string, bool> takes = (card, _) => card == "a";
        Func<BoardColumn<string>, BoardCount> count = column => new($"{column.Cards.Count} von 1", column.Cards.Count > 1);

        var board = context.Render<Board<string>>(p => p
            .Add(b => b.Columns, Cards(["a", "b"], []))
            .Add(b => b.View, view)
            .Add(b => b.Takes, takes)
            .Add(b => b.Count, count)
            .Add(b => b.Wide, true)
            .Add(b => b.Open, "arbeit")
            .Add(b => b.OnMove, (BoardMove<string> move) => moves.Add(move)));

        // only the first card has somewhere to go
        Assert.Single(board.FindAll("details.menu"));
        Assert.Equal("2 von 1", board.Find("h2 b.alarm").TextContent);
        Assert.Equal("In Arbeit", board.Find("section[data-auf]").GetAttribute("aria-label"));
        Assert.NotNull(board.Find(".brett.breit"));

        board.FindAll("li")[1].DragStart();
        board.FindAll("ul")[1].Drop();
        Assert.Empty(moves);
    }

    [Fact]
    public async Task Month_grid_starts_on_monday_and_fills_weeks()
    {
        await using var context = Context();
        var first = new DateOnly(2026, 12, 1);
        var items = Enumerable.Range(1, 4)
            .Select(i => new CalendarItemView($"t{i}", first, $"Termin {i}", new TimeOnly(9 + i, 0)))
            .ToList();

        var grid = context.Render<MonthGrid>(p => p.Add(g => g.Month, first).Add(g => g.Items, items));

        Assert.Equal("Mo", grid.Find("h2 [aria-hidden]").TextContent);
        var days = grid.FindAll("div.tag");
        Assert.Equal(35, days.Count);
        Assert.Equal("30", days[0].QuerySelector("b")!.TextContent);
        Assert.Contains("fremd", days[0].ClassName, StringComparison.Ordinal);
        Assert.Equal("1", days[1].QuerySelector("b")!.TextContent);
        Assert.Equal("3", days[34].QuerySelector("b")!.TextContent);
        Assert.Equal(3, days[1].QuerySelectorAll("button").Length);
        Assert.Equal("noch 2", days[1].QuerySelectorAll("button")[2].TextContent);

        grid.Find("button[aria-expanded]").Click();

        Assert.Equal(5, grid.FindAll("div.tag")[1].QuerySelectorAll("button").Length);
    }

    [Theory]
    [InlineData(2027, 2, 28)]
    [InlineData(2027, 5, 42)]
    public void A_month_fills_whole_weeks(int year, int month, int cells)
    {
        var days = MonthDays.Of(new DateOnly(year, month, 10));

        Assert.Equal(cells, days.Count);
        Assert.Equal(DayOfWeek.Monday, days[0].DayOfWeek);
        Assert.Equal(DayOfWeek.Sunday, days[^1].DayOfWeek);
    }

    [Fact]
    public void Only_lines_below_the_known_ones_are_news()
    {
        var news = new ConversationNews();
        ChatLine a = new("a", true, "Frage"), b = new("b", false, "Antwort", Pending: true), older = new("0", true, "Früher");

        Assert.Empty(news.Take([a]));
        Assert.Empty(news.Take([older, a]));
        Assert.Empty(news.Take([older, a, b]));
        Assert.Equal("b", Assert.Single(news.Take([older, a, b with { Pending = false }])).Id);
        Assert.Empty(news.Take([older, a, b with { Pending = false }]));
    }

    [Fact]
    public void Money_keeps_its_sign_on_one_line()
    {
        Assert.Equal("1\u00a0$", MoneyText.Of(1));
        Assert.Equal("\u221212.400\u00a0$", MoneyText.Of(-12400));
    }
}

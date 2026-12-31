using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Shift;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Filters, orders, words and picture of the backlog of reminders.</summary>
public sealed class BacklogRowsTests
{
    // 14:00 in Berlin
    private static readonly DateTime Now = MeetingTime.ToUtc(new DateTime(2026, 12, 28, 14, 0, 0));

    private static FollowupBacklogItem Item(string id, int late, string? agent = "Falke", bool able = true, DateTime? told = null, bool visible = true,
        bool hasTime = false, double hours = 0)
        => new(id, visible, visible ? $"Akte {id} (FIB-P-2026-0001)" : null, visible ? $"/personen/{id}" : null, visible ? "Person" : null, null,
            Now.AddDays(-late).AddHours(hours), late, agent is null ? null : "a", agent, able, told, hasTime);

    private static readonly FollowupBacklogItem[] All =
    [
        Item("a", 40, told: Now.AddDays(-33)), Item("b", 12, agent: null, able: false), Item("c", 3, agent: "Adler"),
        Item("d", 0), Item("e", -5, agent: "Eule", able: false), Item("f", 1, visible: false),
    ];

    private static List<BacklogLine> Lines => All.Select(i => new BacklogLine(i, i.Id == "c" ? "Zoll fragen" : null)).ToList();

    private static string Ids(IEnumerable<BacklogLine> lines) => string.Concat(lines.Select(l => l.Item.Id));

    [Theory]
    [InlineData(null, "abcf")]
    [InlineData("alle", "abcdef")]
    [InlineData("gemeldet", "a")]
    [InlineData("niemand", "be")]
    [InlineData("unbekannt", "abcf")]
    public void Each_choice_shows_its_part(string? key, string expected)
    {
        var filter = BacklogRows.Read(key);

        Assert.Equal(expected, Ids(Lines.Where(l => BacklogRows.Matches(l, filter, null))));
        Assert.Equal(filter, BacklogRows.Read(BacklogRows.KeyOf(filter)));
    }

    [Theory]
    [InlineData("zoll", "c")]
    [InlineData("falke", "af")]
    [InlineData("akte b", "b")]
    public void The_search_reads_record_agent_and_note(string search, string expected)
        => Assert.Equal(expected, Ids(Lines.Where(l => BacklogRows.Matches(l, new(), search))));

    [Fact]
    public void The_orders_put_unnamed_ones_last()
    {
        Assert.Equal("abcfde", Ids(BacklogRows.Ordered(Lines, "alter")));
        Assert.Equal("ceafdb", Ids(BacklogRows.Ordered(Lines, "agent")));
        Assert.Equal("abcdef", Ids(BacklogRows.Ordered(Lines, "akte")));
    }

    [Fact]
    public void The_sentence_says_how_much_and_how_long()
    {
        string Say(params FollowupBacklogItem[] items) => BacklogRows.Sentence(new FollowupBacklog(items, false));

        Assert.Equal("4 Reminder sind überfällig, der älteste seit 40 Tagen. Um einen kümmert sich niemand.", Say(All));
        Assert.Equal("1 Reminder ist seit gestern überfällig.", Say(Item("x", 1)));
        Assert.Equal("Nichts ist überfällig, ein Reminder ist noch offen.", Say(Item("x", -1)));
        Assert.Equal("Gerade ist nichts offen.", Say());
    }

    [Fact]
    public void The_picture_counts_every_open_one_and_lights_the_span_of_the_row()
    {
        var scene = BacklogRows.Picture(All, All[1]);

        Assert.Equal("Geplant 1, Heute 1, 1 Woche 2, 1 Monat 1, Länger 1",
            string.Join(", ", ((object[][])scene.Data!["baender"]!).Select(b => $"{b[0]} {b[1]}")));
        Assert.Equal(3, scene.Data["current"]);
        Assert.Equal(-1, BacklogRows.Picture(All).Data!["current"]);
    }

    [Fact]
    public void A_row_names_agent_age_and_time_and_a_hidden_record_nothing()
    {
        var row = BacklogRows.View(new(Item("g", 2, hasTime: true, hours: 4.5), null), "alter", All, Now);
        var hidden = BacklogRows.View(Lines[5], "alter", All, Now);

        Assert.Equal(("Akte g", "Person, Falke", "Seit 2 Tagen überfällig", true), (row.Name, row.Side, row.Status, row.StatusUrgent));
        Assert.Equal("26.12.2026, 18:30 Uhr", row.Preview.Facts.Single(f => f.Label == "Fällig").Value);
        Assert.Equal(("Akte nicht einsehbar", "Falke", string.Empty), (hidden.Name, hidden.Side, hidden.Href));
        Assert.Equal("Eule, nicht mehr zuteilbar", BacklogRows.View(Lines[4], "alter", All, Now).Preview.Facts.Single(f => f.Label == "Zuständig").Value);
    }

    [Fact]
    public void Today_and_later_are_said_with_their_time()
    {
        Assert.Equal("Heute um 16 Uhr", BacklogRows.Age(Item("x", 0, hasTime: true, hours: 2), Now));
        Assert.Equal("Heute seit 13 Uhr fällig", BacklogRows.Age(Item("x", 0, hasTime: true, hours: -1), Now));
        Assert.Equal("Heute fällig", BacklogRows.Age(Item("x", 0), Now));
        Assert.Equal("Morgen um 14 Uhr", BacklogRows.Age(Item("x", -1, hasTime: true), Now));
        Assert.Equal("In 5 Tagen fällig", BacklogRows.Age(Item("x", -5), Now));
    }
}

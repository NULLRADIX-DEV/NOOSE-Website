using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Models.Changelog;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Feedback;
using NOOSE_Website.Models.Own;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>The words and orders of the personal pages.</summary>
public sealed class OwnPagesModelTests
{
    private static readonly ProfileViewer Agent = new(false, true, true, true, true);
    private static readonly ProfileViewer Partner = new(true, false, false, false, false);

    // ---------- profile ----------

    [Fact]
    public void The_profile_keeps_its_addresses()
    {
        Assert.Equal(MergedPageSections.Profile, ProfileSections.Slugs);
        Assert.Equal(MergedPageSections.Profile.Length, ProfileSections.For(Agent).Count);
        Assert.Equal("/profil", ProfileSections.For(Agent)[0].Href);
        Assert.All(ProfileSections.For(Agent).Skip(1), l => Assert.Equal($"/profil?tab={l.Slug}", l.Href));
    }

    [Fact]
    public void A_partner_gets_no_part_of_the_house_and_is_addressed_formally()
    {
        var links = ProfileSections.For(Partner);

        Assert.Equal([ProfileSections.Master, ProfileSections.Notices, ProfileSections.Snippets, ProfileSections.Phone], links.Select(l => l.Slug));
        Assert.DoesNotContain(links, l => System.Text.RegularExpressions.Regex.IsMatch(l.Question, @"\b(du|dich|dein\w*)\b"));
    }

    [Theory]
    [InlineData(null, "https://fib.test/profil", "stammdaten")]
    [InlineData(null, "https://fib.test/profil#benachrichtigungen", "benachrichtigungen")]
    [InlineData("kalender", "https://fib.test/profil?tab=kalender", "kalender")]
    [InlineData("gibt-es-nicht", "https://fib.test/profil?tab=gibt-es-nicht", "stammdaten")]
    public void The_address_opens_its_part(string? tab, string address, string slug)
        => Assert.Equal(slug, ProfileSections.Find(ProfileSections.For(Agent), tab, address).Slug);

    [Fact]
    public void A_part_one_does_not_have_opens_the_first_one()
        => Assert.Equal(ProfileSections.Master, ProfileSections.Find(ProfileSections.For(Partner), ProfileSections.Work, null).Slug);

    [Fact]
    public void Every_choice_of_the_bell_and_of_discord_has_exactly_one_line()
    {
        var lines = NoticeChoices.Topics.SelectMany(t => t.Choices).ToList();

        Assert.Equal(lines.Count, lines.Select(l => l.Type).Distinct().Count());
        Assert.Equal(NotificationMutes.Groups.SelectMany(g => g.Types).Order(), lines.Where(l => l.Bell).Select(l => l.Type).Order());
        Assert.Equal(DiscordPings.Groups.SelectMany(g => g.Types).Order(), lines.Where(l => l.Ping).Select(l => l.Type).Order());
        // whatever has no line is named as always on
        Assert.All(NotificationMutes.Locked, t => Assert.True(lines.Any(l => l.Type == t) || NoticeChoices.Always.Contains(t)));
        Assert.All(NoticeChoices.Topics, t => Assert.DoesNotContain(' ', t.Short));
    }

    // ---------- inbox ----------

    [Fact]
    public void An_unread_notice_that_is_on_the_page_too_stands_there_once()
    {
        var (a, b) = (new Notification { Id = "a" }, new Notification { Id = "b" });

        Assert.Equal(["a", "b"], NoticePile.Merge([a], [b, new Notification { Id = "a" }]).Select(n => n.Id));
    }

    [Theory]
    [InlineData(0, 0, false, "Noch hat dich nichts erreicht.")]
    [InlineData(9, 0, false, "Du hast alles gelesen.")]
    [InlineData(9, 1, false, "Eine Meldung ist neu.")]
    [InlineData(9, 3, false, "Drei Meldungen sind neu.")]
    [InlineData(0, 3, true, "Dazu gibt es keine Meldung.")]
    [InlineData(1, 3, true, "Eine Meldung passt dazu.")]
    public void The_inbox_says_first_what_is_new(int total, int unread, bool filtered, string words)
        => Assert.Equal(words, NoticePile.Sentence(total, unread, filtered));

    // ---------- updates ----------

    private static ChangelogUpdateView Update(string key, int day, params ChangelogKind[] kinds) => new(key, new DateTime(2026, 11, day), "3.4.2, 3.4.1", 0,
        kinds.Select((k, i) => new ChangelogEntryView($"{key}-{i}", k, "Etwas", i == 0 ? "Akten" : null, new DateTime(2026, 11, day))).ToList());

    [Fact]
    public void A_filter_collects_its_lines_out_of_every_update()
    {
        ChangelogUpdateView[] updates = [Update("b", 9, ChangelogKind.Neu, ChangelogKind.Behoben), Update("a", 2, ChangelogKind.Neu)];

        Assert.Equal(["b"], UpdatePages.Filtered(updates, new(ChangelogKind.Behoben), null).Select(u => u.Key));
        Assert.Equal(["b", "a"], UpdatePages.Filtered(updates, new(Area: "akten"), null).Select(u => u.Key));
        Assert.Equal(1, UpdatePages.Filtered(updates, new(ChangelogKind.Neu), new DateTime(2026, 11, 5)).Sum(u => u.Unread));
        Assert.Equal([ChangelogKind.Neu, ChangelogKind.Behoben], UpdatePages.Kinds(updates[0]).Select(k => k.Kind));
        Assert.Equal("Akten", Assert.Single(UpdatePages.Areas(updates)));
        Assert.Equal("3.4.2", UpdatePages.Newest(updates[0]));
    }

    [Fact]
    public void An_old_update_keeps_its_mark_in_the_side_list()
    {
        var updates = Enumerable.Range(0, 20).Select(i => Update($"u{i}", 28 - i, ChangelogKind.Neu)).ToList();

        Assert.Equal(UpdatePages.Named, UpdatePages.Links(updates, 0).Count);
        var links = UpdatePages.Links(updates, 15);
        Assert.Equal(UpdatePages.Named + 1, links.Count);
        Assert.Equal("/neuerungen?stand=u15", Assert.Single(links, l => l.Current).Href);
        Assert.Equal("/neuerungen", links[0].Href);
        Assert.Equal(15, UpdatePages.Find(updates, "u15"));
        Assert.Equal(0, UpdatePages.Find(updates, "gibt-es-nicht"));
    }

    // ---------- feedback ----------

    private static FeedbackRow Report(string id, FeedbackStatus status, string text = "Die Liste springt")
        => new(id, FeedbackKind.Bug, status, "/personen", null, text, "a1", "Luchs", new DateTime(2026, 11, 9), null, null, null);

    [Fact]
    public void Feedback_keeps_its_addresses()
    {
        Assert.Equal(MergedPageSections.Feedback, ReportRows.Pages(ReportRows.Mine).Select(p => p.Slug));
        Assert.Equal("/feedback?tab=meine", ReportRows.Of(ReportRows.Mine));
        Assert.Equal(ReportRows.Write, ReportRows.Known("gibt-es-nicht"));
    }

    [Fact]
    public void Every_status_has_one_view_beside_all()
        => Assert.All(FeedbackStatusDisplay.All, s => Assert.Equal(2, ReportRows.Views.Count(v => v.Holds?.Invoke(Report("r", s)) ?? true)));

    [Fact]
    public void Ones_own_list_does_not_repeat_the_name()
    {
        Assert.DoesNotContain("Luchs", ReportRows.View(Report("r", FeedbackStatus.New), ReportRows.Mine, own: true).ToString(), StringComparison.Ordinal);
        Assert.Contains("Luchs", ReportRows.View(Report("r", FeedbackStatus.New), ReportRows.All, own: false).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_search_never_reads_the_token_of_a_mention()
    {
        FeedbackRow[] rows = [Report("r", FeedbackStatus.New, "Siehe @{Person:0f8fad5b-d9cb-469f-a165-70867728950e} hier")];

        Assert.Empty(ReportRows.Found(rows, "0f8fad5b"));
        Assert.Single(ReportRows.Found(rows, "siehe"));
    }

    // ---------- area pages ----------

    [Fact]
    public void Every_area_page_asks_a_question()
        => Assert.All(NavAreaCatalog.Areas, a => Assert.EndsWith("?", HubWords.Question(a), StringComparison.Ordinal));
}

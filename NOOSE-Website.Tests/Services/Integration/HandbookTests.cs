using System.Runtime.CompilerServices;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Handbook;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Handbook;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services.Handbook;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>The handbook: the seeder's promise never to overwrite an edit, and who may write it.</summary>
public sealed class HandbookTests
{
    private static ClaimsPrincipal Leader()
        => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).WithCodename("Falcon").Build();

    /// <summary>The point of the guard: HRB is rank-independent, so a Junior Agent carrying it may write.</summary>
    private static ClaimsPrincipal JuniorHrb()
        => ClaimsPrincipalBuilder.Agent("hrb").WithRank(Rank.Trainee).WithCodename("Sparrow").AsHrb().Build();

    private static ClaimsPrincipal Agent()
        => ClaimsPrincipalBuilder.Agent("agent").WithRank(Rank.SpecialAgent).WithCodename("Wren").Build();

    private static ClaimsPrincipal OnlyReader()
        => ClaimsPrincipalBuilder.Agent("aufsicht").WithRank(Rank.Director).AsTeamLead().Build();

    private sealed class FixedUser : ICurrentUserService
    {
        public Task<CurrentUserInfo> GetAsync() => Task.FromResult(Get());

        public CurrentUserInfo Get() => new("lead", "Falcon", true, false, false);
    }

    private static DbContextOptions<AppDbContext> Intercepted(SqliteTestContext ctx)
        => new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(ctx.Connection)
            .AddInterceptors(new AuditSaveChangesInterceptor(new FixedUser()))
            .Options;

    /// <summary>The service with the audit interceptor attached, as in production.</summary>
    /// <remarks>
    /// The interceptor is what rewrites a <c>Remove</c> into a soft delete; without it the recycle-bin tests would
    /// exercise a hard delete and the seeder's "do not revive" rule would pass without being tested at all.
    /// </remarks>
    // a fresh cache per service: a shared one would carry one test's book into the next
    private static HandbookService NewService(SqliteTestContext ctx, IMemoryCache? cache = null)
        => new(new TestDbContextFactory(Intercepted(ctx)), cache ?? new MemoryCache(new MemoryCacheOptions()));

    private static async Task SeedAsync(
        SqliteTestContext ctx,
        IReadOnlyList<HandbookContent.SeededChapter> chapters,
        IReadOnlyList<HandbookContent.SeededTerm> terms,
        int revision)
    {
        await using var db = new AppDbContext(Intercepted(ctx));
        await HandbookSeeder.SeedAsync(db, chapters, terms, revision);
    }

    private static HandbookContent.SeededChapter[] OneChapter(
        string articleTitle = "Anmelden",
        string? stepTitle = "Mit Discord anmelden")
        =>
        [
            new("kap-a", "erste-schritte", "Erste Schritte", "Wie du anfängst.", "Start",
            [
                new("art-a", "anmelden", articleTitle, "Wie du hereinkommst.",
                    "<p>Die Anmeldung läuft über Discord.</p>",
                    RoleplayHtml: "<p>Das Konto gehört deinem Discord-Konto.</p>",
                    DiagramKey: "oberflaeche",
                    NavKey: "dashboard",
                    Steps: stepTitle is null ? null : [new("Login", stepTitle, "Auf den Knopf klicken.")]),
            ]),
        ];

    private static readonly HandbookContent.SeededTerm[] OneTerm =
        [new("beg-a", "Codename", "Der Name, unter dem dich alle sehen.", Synonyms: "Deckname", ArticleKey: "art-a")];

    /// <summary>The same chapter with one article pushed in FRONT of the existing one.</summary>
    private static HandbookContent.SeededChapter[] ArticleInserted()
        =>
        [
            new("kap-a", "erste-schritte", "Erste Schritte", "Wie du anfängst.", "Start",
            [
                new("art-neu", "profil", "Dein Profil", "Zuerst das Profil.",
                    "<p>Trag deinen Codename ein.</p>"),
                new("art-a", "anmelden", "Anmelden", "Wie du hereinkommst.",
                    "<p>Die Anmeldung läuft über Discord.</p>"),
            ]),
        ];

    // --- the seeder -------------------------------------------------------

    [Fact]
    public async Task Seeding_twice_creates_each_row_once()
    {
        using var ctx = new SqliteTestContext();

        await SeedAsync(ctx, OneChapter(), OneTerm, 1);
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        await using var check = ctx.NewContext();
        Assert.Equal(1, await check.HandbuchKapitel.CountAsync());
        Assert.Equal(1, await check.HandbuchArtikel.CountAsync());
        Assert.Equal(1, await check.HandbuchBegriffe.CountAsync());
        Assert.Equal(1, await check.HandbuchSchritte.CountAsync());
    }

    [Fact]
    public async Task An_untouched_article_follows_a_new_revision()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter("Alter Titel"), OneTerm, 1);

        await SeedAsync(ctx, OneChapter("Neuer Titel"), OneTerm, 2);

        await using var check = ctx.NewContext();
        var row = await check.HandbuchArtikel.SingleAsync(a => a.SeedKey == "art-a");
        Assert.Equal("Neuer Titel", row.Title);
        Assert.Equal(2, row.SeedRevision);
    }

    [Fact]
    public async Task An_edited_article_is_never_overwritten()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter("Alter Titel"), OneTerm, 1);

        var service = NewService(ctx);
        var chapter = (await service.GetAllChaptersAsync()).Single();
        var article = (await service.GetAllArticlesAsync(chapter.Id)).Single();

        await service.RefreshArticleAsync(article.Id,
            new HandbookArticleInput(chapter.Id, article.Slug, "Von Hand umformuliert", article.Summary,
                article.ContentHtml, article.RoleplayHtml, article.DiagramKey, article.NavKey, 0, true),
            Leader());

        // a later deploy ships a newer revision of the very same article
        await SeedAsync(ctx, OneChapter("Neuer Titel"), OneTerm, 2);

        await using var check = ctx.NewContext();
        var row = await check.HandbuchArtikel.SingleAsync(a => a.SeedKey == "art-a");
        Assert.Equal("Von Hand umformuliert", row.Title);
        Assert.True(row.IsCustomised);
    }

    [Fact]
    public async Task A_deleted_article_is_not_revived()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var service = NewService(ctx);
        var chapter = (await service.GetAllChaptersAsync()).Single();
        var article = (await service.GetAllArticlesAsync(chapter.Id)).Single();
        await service.DeleteArticleAsync(article.Id, Leader());

        await SeedAsync(ctx, OneChapter(), OneTerm, 2);

        await using var check = ctx.NewContext();
        var rows = await check.HandbuchArtikel.IgnoreQueryFilters()
            .Where(a => a.SeedKey == "art-a").ToListAsync();
        Assert.Single(rows);
        Assert.True(rows[0].IsDeleted);
    }

    [Fact]
    public async Task Steps_are_replaced_with_their_article_rather_than_accumulating()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(stepTitle: "Erster Schritt"), OneTerm, 1);

        await SeedAsync(ctx, OneChapter(stepTitle: "Anderer Schritt"), OneTerm, 2);

        await using var check = ctx.NewContext();
        var steps = await check.HandbuchSchritte.ToListAsync();
        Assert.Single(steps);
        Assert.Equal("Anderer Schritt", steps[0].Title);
    }

    // --- the service ------------------------------------------------------

    [Fact]
    public async Task An_article_in_a_hidden_chapter_is_hidden_too()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var service = NewService(ctx);
        Assert.NotNull(await service.GetArticleAsync("anmelden"));

        await using (var db = ctx.NewContext())
        {
            (await db.HandbuchKapitel.SingleAsync()).IsVisible = false;
            await db.SaveChangesAsync();
        }

        // the chapter is how a reader reaches an article; hiding it must hide the article behind it
        Assert.Null(await service.GetArticleAsync("anmelden"));
        Assert.Null(await service.GetArticleForNavKeyAsync("dashboard"));
    }

    [Fact]
    public async Task The_help_button_resolves_a_menu_key_to_its_article()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var service = NewService(ctx);

        Assert.Equal("anmelden", (await service.GetArticleForNavKeyAsync("dashboard"))?.Slug);
        Assert.Null(await service.GetArticleForNavKeyAsync("gibt-es-nicht"));
        Assert.Null(await service.GetArticleForNavKeyAsync(""));
    }

    [Fact]
    public async Task A_glossary_term_carries_its_article_and_its_synonyms()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var term = (await NewService(ctx).GetGlossaryAsync()).Single();

        Assert.Equal("Codename", term.Term);
        Assert.Equal("Deckname", term.Synonyms);
        Assert.Equal("anmelden", term.ArticleSlug);
    }

    /// <summary>A term is withdrawn with a flag, not deleted: there is no trash for it and its name stays taken.
    /// The editor list is therefore the only way back, and it also has to carry the stored article link — the
    /// reader-facing slug is empty for a hidden target, and rebuilding the id from it dropped the assignment.</summary>
    [Fact]
    public async Task A_withdrawn_term_stays_reachable_for_the_editor_with_its_link_intact()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);
        var service = NewService(ctx);
        var before = (await service.GetGlossaryAsync()).Single();
        Assert.NotNull(before.ArticleId);

        await service.RefreshTermAsync(before.Id,
            new GlossaryTermInput(before.Term, before.Synonyms, before.ShortDefinition,
                before.ExplanationHtml, before.ArticleId, false),
            Leader());

        Assert.Empty(await service.GetGlossaryAsync());
        var hidden = Assert.Single(await service.GetAllTermsAsync());
        Assert.False(hidden.IsVisible);
        Assert.Equal(before.ArticleId, hidden.ArticleId);
    }

    [Fact]
    public async Task A_deleted_article_keeps_its_address_blocked()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var service = NewService(ctx);
        var chapter = (await service.GetAllChaptersAsync()).Single();
        var article = (await service.GetAllArticlesAsync(chapter.Id)).Single();
        await service.DeleteArticleAsync(article.Id, Leader());

        // the slug is a unique index, and a soft-deleted row still owns it - say so instead of failing on the index
        var clash = new HandbookArticleInput(chapter.Id, "anmelden", "Zweiter Versuch", null, null, null, null, null, 0, true);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateArticleAsync(clash, Leader()));
        Assert.Contains("Papierkorb", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_chapter_with_articles_cannot_be_deleted()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var service = NewService(ctx);
        var chapter = (await service.GetAllChaptersAsync()).Single();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.DeleteChapterAsync(chapter.Id, Leader()));
    }

    // --- permissions ------------------------------------------------------

    [Fact]
    public async Task An_agent_may_read_but_not_write()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var service = NewService(ctx);
        Assert.Single(await service.GetChaptersAsync());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => service.CreateChapterAsync(
                new HandbookChapterInput("neu", "Neu", null, null, 0, true), Agent()));
    }

    [Fact]
    public async Task An_hrb_without_a_leadership_rank_may_write()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var service = NewService(ctx);
        var created = await service.CreateChapterAsync(
            new HandbookChapterInput("einarbeitung", "Einarbeitung", null, null, 5, true), JuniorHrb());

        Assert.Equal("einarbeitung", created.Slug);
    }

    [Fact]
    public async Task The_read_only_supervision_is_refused_before_anything_is_written()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var service = NewService(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => service.CreateChapterAsync(
                new HandbookChapterInput("neu", "Neu", null, null, 0, true), OnlyReader()));

        await using var check = ctx.NewContext();
        Assert.Equal(1, await check.HandbuchKapitel.CountAsync());
    }

    [Fact]
    public async Task Saving_a_shipped_article_marks_it_as_the_author_s()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var service = NewService(ctx);
        var chapter = (await service.GetAllChaptersAsync()).Single();
        var article = (await service.GetAllArticlesAsync(chapter.Id)).Single();

        await service.RefreshArticleAsync(article.Id,
            new HandbookArticleInput(chapter.Id, article.Slug, article.Title, article.Summary,
                article.ContentHtml, null, null, null, 0, true), Leader());

        await using var check = ctx.NewContext();
        Assert.True((await check.HandbuchArtikel.SingleAsync()).IsCustomised);
    }

    [Fact]
    public async Task A_slug_is_cleaned_rather_than_rejected()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var created = await NewService(ctx).CreateChapterAsync(
            new HandbookChapterInput("  Akten   Führen!! ", "Akten führen", null, null, 1, true), Leader());

        // a slug is a URL segment: validated on write, with umlauts transliterated so links stay readable
        Assert.Equal("akten-fuehren", created.Slug);
    }

    /// <summary>The slug is the article's key in the search side index, whose EntityId columns hold 64
    /// characters. A longer one fails that insert and takes the article's own SaveChanges with it.</summary>
    [Fact]
    public async Task A_very_long_address_is_cut_to_the_search_index_width()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);
        var service = NewService(ctx);
        var chapter = (await service.GetAllChaptersAsync()).First();
        var wunsch = string.Join("-", Enumerable.Repeat("fahndung", 20));

        var created = await service.CreateArticleAsync(
            new HandbookArticleInput(chapter.Id, wunsch, "Sehr lange Adresse", null, null, null, null, null, 0, true),
            Leader());

        Assert.True(created.Slug.Length <= HandbookService.MaxSlugLength);
        Assert.False(created.Slug.EndsWith('-'));
    }

    // --- the shipped content ---------------------------------------------

    [Fact]
    public void Every_shipped_key_and_slug_is_unique()
    {
        var chapterKeys = HandbookContent.Chapters.Select(c => c.Key).ToList();
        var chapterSlugs = HandbookContent.Chapters.Select(c => c.Slug).ToList();
        var articles = HandbookContent.Chapters.SelectMany(c => c.Articles).ToList();
        var termKeys = HandbookContent.Terms.Select(t => t.Key).ToList();

        Assert.Equal(chapterKeys.Count, chapterKeys.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(chapterSlugs.Count, chapterSlugs.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(articles.Count, articles.Select(a => a.Key).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(articles.Count, articles.Select(a => a.Slug).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(termKeys.Count, termKeys.Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>Shipped slugs are written raw; the editor cleans what it is given, so the two must already agree.</summary>
    [Fact]
    public void Every_shipped_slug_is_already_url_clean()
    {
        var slugs = HandbookContent.Chapters.Select(c => c.Slug)
            .Concat(HandbookContent.Chapters.SelectMany(c => c.Articles).Select(a => a.Slug))
            .ToList();

        var dirty = slugs
            .Where(s => s != s.ToLowerInvariant()
                || s.Any(ch => !((ch >= 'a' && ch <= 'z') || char.IsDigit(ch) || ch == '-'))
                || s.StartsWith('-') || s.EndsWith('-') || s.Contains("--", StringComparison.Ordinal))
            .ToList();

        Assert.Empty(dirty);
    }

    /// <summary>The seeder writes a shipped slug straight through, without the cleaner that shortens an
    /// editor's. A shipped one over the search-index width would therefore fail the index insert on first
    /// start — and the seeder runs inside the startup block, so that is a dead app, not a red page.</summary>
    [Fact]
    public void Every_shipped_slug_fits_the_search_index()
    {
        var toolang = HandbookContent.Chapters.Select(c => c.Slug)
            .Concat(HandbookContent.Chapters.SelectMany(c => c.Articles).Select(a => a.Slug))
            .Where(s => s.Length > HandbookService.MaxSlugLength)
            .ToList();

        Assert.True(toolang.Count == 0,
            $"Slug länger als {HandbookService.MaxSlugLength} Zeichen: {string.Join(", ", toolang)}");
    }

    /// <summary>A nav key belongs to exactly one article: the help button resolves a menu entry to an article,
    /// and two claimants mean the one with the higher sort order is simply never found.</summary>
    [Fact]
    public void Every_shipped_nav_key_is_claimed_only_once()
    {
        var doppelt = HandbookContent.Chapters
            .SelectMany(c => c.Articles)
            .Select(a => a.NavKey)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .GroupBy(k => k!, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        Assert.True(doppelt.Count == 0, "Nav-Schlüssel mehrfach vergeben: " + string.Join(", ", doppelt));
    }

    /// <summary>A diagram key that resolves to nothing renders nothing - silently, which is why this is a test.</summary>
    [Fact]
    public void Every_shipped_diagram_key_names_a_drawing()
    {
        var known = NOOSE_Website.Components.Pages.Handbook.Shared.HandbookDiagram.Known
            .Select(d => d.Key)
            .ToHashSet(StringComparer.Ordinal);

        var unknown = HandbookContent.Chapters
            .SelectMany(c => c.Articles)
            .Where(a => a.DiagramKey is not null && !known.Contains(a.DiagramKey))
            .Select(a => a.Key)
            .ToList();

        Assert.Empty(unknown);
    }

    /// <summary>A misspelled menu key leaves the help button dark on exactly the page it was meant for.</summary>
    [Fact]
    public void Every_shipped_nav_key_names_a_menu_entry()
    {
        var known = NavCatalog.Internal.Select(e => e.Key).ToHashSet(StringComparer.Ordinal);

        var unknown = HandbookContent.Chapters
            .SelectMany(c => c.Articles)
            .Where(a => a.NavKey is not null && !known.Contains(a.NavKey))
            .Select(a => a.Key)
            .ToList();

        Assert.Empty(unknown);
    }

    /// <summary>A term that points at an article which does not exist would link nowhere.</summary>
    [Fact]
    public void Every_shipped_term_points_at_an_article_that_exists()
    {
        var articleKeys = HandbookContent.Chapters
            .SelectMany(c => c.Articles)
            .Select(a => a.Key)
            .ToHashSet(StringComparer.Ordinal);

        var dangling = HandbookContent.Terms
            .Where(t => t.ArticleKey is not null && !articleKeys.Contains(t.ArticleKey))
            .Select(t => t.Key)
            .ToList();

        Assert.Empty(dangling);
    }

    /// <summary>The real shipped book against the real schema - the closest a test gets to a first start.</summary>
    [Fact]
    public async Task The_shipped_handbook_seeds_and_renders()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, HandbookContent.Chapters, HandbookContent.Terms, HandbookContent.Revision);

        var service = NewService(ctx);
        var chapters = await service.GetChaptersAsync();
        var terms = await service.GetGlossaryAsync();

        Assert.Equal(HandbookContent.Chapters.Count, chapters.Count);
        Assert.Equal(
            HandbookContent.Chapters.Sum(c => c.Articles.Length),
            chapters.Sum(c => c.Articles.Count));
        Assert.Equal(HandbookContent.Terms.Count, terms.Count);

        // every chapter carries text: an empty one renders as a heading with nothing under it
        Assert.All(chapters, c => Assert.NotEmpty(c.Articles));
        var first = await service.GetArticleAsync(chapters[0].Articles[0].Slug);
        Assert.NotNull(first);
        Assert.False(string.IsNullOrWhiteSpace(first!.ContentHtml));
    }

    /// <summary>The shipped markup has to survive the sanitizer; a stripped tag must show up here, not on a screen.</summary>
    [Fact]
    public async Task The_shipped_markup_survives_the_filter()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, HandbookContent.Chapters, HandbookContent.Terms, HandbookContent.Revision);

        await using var check = ctx.NewContext();
        var written = await check.HandbuchArtikel
            .Where(a => a.ContentHtml != null)
            .Select(a => new { a.SeedKey, a.ContentHtml })
            .ToListAsync();

        Assert.NotEmpty(written);
        Assert.All(written, w => Assert.Contains("<p>", w.ContentHtml!, StringComparison.Ordinal));
    }

    /// <summary>A table in seeded text must survive the sanitizer; a stripped one empties an article silently.</summary>
    /// <remarks>
    /// The test brings its own table, so it holds even when the shipped book has none. An editor can always write one,
    /// and nothing else would notice if the sanitizer's allowlist lost an entry.
    /// </remarks>
    [Fact]
    public async Task The_shipped_tables_survive_the_filter()
    {
        HandbookContent.SeededChapter[] withTable =
        [
            new("kap-a", "erste-schritte", "Erste Schritte", "Wie du anfängst.", "Start",
            [
                new("art-a", "anmelden", "Anmelden", "Wie du hereinkommst.",
                    """
                    <p>Die Kanäle im Überblick:</p>
                    <table>
                    <thead><tr><th>Kanal</th><th>Zweck</th></tr></thead>
                    <tbody><tr><td>1</td><td>Allgemein</td></tr></tbody>
                    </table>
                    """),
            ]),
        ];

        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, withTable, [], 1);

        await using var check = ctx.NewContext();
        var html = (await check.HandbuchArtikel.SingleAsync(a => a.SeedKey == "art-a")).ContentHtml!;

        Assert.Contains("<table>", html, StringComparison.Ordinal);
        Assert.Contains("<th>", html, StringComparison.Ordinal);
        Assert.Contains("<td>", html, StringComparison.Ordinal);
    }

    /// <summary>The term itself is uniquely indexed, so a duplicate would break the very first start.</summary>
    [Fact]
    public void Every_shipped_term_is_written_only_once()
    {
        var duplicates = HandbookContent.Terms
            .GroupBy(t => t.Term, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        Assert.Empty(duplicates);
    }

    // --- the help button's read path -------------------------------------

    /// <summary>
    /// The nav-key lookup is cached because it runs on every page header. In production the cache is a
    /// singleton and the service is scoped, so an edit made through one instance has to be visible through
    /// the next - otherwise an author saves a title and keeps seeing the old one for the cache lifetime.
    /// </summary>
    [Fact]
    public async Task An_edited_article_is_visible_to_the_help_button_at_once()
    {
        using var ctx = new SqliteTestContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var reader = NewService(ctx, cache);
        Assert.Equal("Anmelden", (await reader.GetArticleForNavKeyAsync("dashboard"))!.Title);

        var editor = NewService(ctx, cache);
        var chapter = (await editor.GetAllChaptersAsync()).Single();
        var article = (await editor.GetAllArticlesAsync(chapter.Id)).Single();
        await editor.RefreshArticleAsync(article.Id,
            new HandbookArticleInput(chapter.Id, article.Slug, "Neu benannt", article.Summary,
                article.ContentHtml, null, null, "dashboard", 0, true), Leader());

        Assert.Equal("Neu benannt", (await reader.GetArticleForNavKeyAsync("dashboard"))!.Title);
    }

    /// <summary>Hiding the article is how a help button is switched off; the cache must not keep it alive.</summary>
    [Fact]
    public async Task Hiding_an_article_takes_the_help_button_with_it()
    {
        using var ctx = new SqliteTestContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        var reader = NewService(ctx, cache);
        Assert.NotNull(await reader.GetArticleForNavKeyAsync("dashboard"));

        var editor = NewService(ctx, cache);
        var chapter = (await editor.GetAllChaptersAsync()).Single();
        var article = (await editor.GetAllArticlesAsync(chapter.Id)).Single();
        await editor.RefreshArticleAsync(article.Id,
            new HandbookArticleInput(chapter.Id, article.Slug, article.Title, article.Summary,
                article.ContentHtml, null, null, "dashboard", 0, IsVisible: false), Leader());

        Assert.Null(await reader.GetArticleForNavKeyAsync("dashboard"));
    }

    /// <summary>A menu entry without an article is a page whose help button stays dark. New page, new article.</summary>
    /// <remarks>
    /// The exceptions are entries that are a second door onto a page that already has one - an article carries a
    /// single menu key, so the two cannot both claim it.
    /// </remarks>
    [Fact]
    public void Every_menu_entry_has_an_article()
    {
        string[] secondDoors =
        [
            // the same page as "tickets", filtered to the tickets you are attached to
            "tickets.beteiligt",
            // the drawer's one door to the faction, group and party lists, each explained on its own
            "organisationen",
            // bundled pages
            "termine",
            "eingang",
            // sections of the Administration workspace, explained by the article of their group
            .. NOOSE_Website.Navigation.AdministrationSections.SecondaryKeys,
            // the group overviews, explained with the menu in "Aufbau der Oberfläche"
            .. NavCatalog.Internal.Where(NOOSE_Website.Navigation.NavAreaCatalog.IsHub).Select(e => e.Key),
        ];

        var covered = HandbookContent.Chapters
            .SelectMany(c => c.Articles)
            .Where(a => a.NavKey is not null)
            .Select(a => a.NavKey!)
            .ToHashSet(StringComparer.Ordinal);

        var missing = NavCatalog.Internal
            .Select(e => e.Key)
            .Where(k => !covered.Contains(k) && !secondDoors.Contains(k, StringComparer.Ordinal))
            .ToList();

        Assert.Empty(missing);
    }

    // --- structure follows the shipped book -------------------------------

    /// <summary>The defect this pins: two rows on the same sort order, with the order between them undefined.</summary>
    /// <remarks>
    /// Deliberately seeded at the SAME revision both times: a new article needs no bump, which is exactly the
    /// documented case in which the collision arose.
    /// </remarks>
    [Fact]
    public async Task An_article_inserted_in_the_middle_does_not_share_a_sort_order()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        await SeedAsync(ctx, ArticleInserted(), OneTerm, 1);

        await using var db = ctx.NewContext();
        var rows = await db.HandbuchArtikel.OrderBy(a => a.SortOrder).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal(rows.Count, rows.Select(a => a.SortOrder).Distinct().Count());
        Assert.Equal("art-neu", rows[0].SeedKey);
        Assert.Equal("art-a", rows[1].SeedKey);
    }

    /// <summary>Position is structure, but a hand-sorted chapter is still an edit and stays put.</summary>
    [Fact]
    public async Task A_customised_article_keeps_the_place_an_editor_gave_it()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);
        await using (var db = ctx.NewContext())
        {
            var row = await db.HandbuchArtikel.SingleAsync();
            row.SortOrder = 999;
            row.IsCustomised = true;
            await db.SaveChangesAsync();
        }

        await SeedAsync(ctx, ArticleInserted(), OneTerm, 1);

        await using var check = ctx.NewContext();
        var kept = await check.HandbuchArtikel.SingleAsync(a => a.SeedKey == "art-a");
        Assert.Equal(999, kept.SortOrder);
    }

    /// <summary>A "more on this" link the detail page then refuses is worse than no link.</summary>
    [Fact]
    public async Task A_term_offers_no_article_link_when_its_chapter_is_hidden()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);
        await using (var db = ctx.NewContext())
        {
            var chapter = await db.HandbuchKapitel.SingleAsync();
            chapter.IsVisible = false;
            await db.SaveChangesAsync();
        }

        var terms = await NewService(ctx).GetGlossaryAsync();

        var term = Assert.Single(terms);
        Assert.Null(term.ArticleSlug);
    }

    // --- keys that leave the book ----------------------------------------

    /// <summary>The same chapter, its article shipped under another key.</summary>
    private static HandbookContent.SeededChapter[] ArticleReplaced()
        =>
        [
            new("kap-a", "erste-schritte", "Erste Schritte", "Wie du anfängst.", "Start",
                [new("art-neu", "profil", "Dein Profil", "Zuerst das Profil.", "<p>Trag deinen Codename ein.</p>")]),
        ];

    /// <summary>Another chapter in place of the only one.</summary>
    private static HandbookContent.SeededChapter[] ChapterReplaced()
        =>
        [
            new("kap-neu", "akten", "Akten", "Akten führen.", "Folder",
                [new("art-neu", "profil", "Dein Profil", "Zuerst das Profil.", "<p>Trag deinen Codename ein.</p>")]),
        ];

    private static async Task EditAsync(SqliteTestContext ctx, string title)
    {
        var service = NewService(ctx);
        var chapter = (await service.GetAllChaptersAsync()).Single();
        var article = (await service.GetAllArticlesAsync(chapter.Id)).Single();
        await service.RefreshArticleAsync(article.Id,
            new HandbookArticleInput(chapter.Id, article.Slug, title, article.Summary, article.ContentHtml, null, null, null, 0, true),
            Leader());
    }

    [Fact]
    public async Task An_untouched_article_that_no_longer_ships_is_hidden_and_returns_with_its_key()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        await SeedAsync(ctx, ArticleReplaced(), [], 2);

        await using (var check = ctx.NewContext())
        {
            Assert.False((await check.HandbuchArtikel.SingleAsync(a => a.SeedKey == "art-a")).IsVisible);
            Assert.True((await check.HandbuchArtikel.SingleAsync(a => a.SeedKey == "art-neu")).IsVisible);
            Assert.False((await check.HandbuchBegriffe.SingleAsync()).IsVisible);
        }

        await SeedAsync(ctx, OneChapter(), OneTerm, 3);

        await using var again = ctx.NewContext();
        Assert.True((await again.HandbuchArtikel.SingleAsync(a => a.SeedKey == "art-a")).IsVisible);
        Assert.True((await again.HandbuchBegriffe.SingleAsync()).IsVisible);
    }

    [Fact]
    public async Task An_edited_article_stays_when_its_key_no_longer_ships()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);
        await EditAsync(ctx, "Von Hand");

        await SeedAsync(ctx, ArticleReplaced(), OneTerm, 2);

        Assert.Equal("Von Hand", (await NewService(ctx).GetArticleAsync("anmelden"))?.Title);
    }

    [Fact]
    public async Task A_chapter_that_no_longer_ships_goes_once_nothing_visible_is_left_in_it()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);

        await SeedAsync(ctx, ChapterReplaced(), [], 2);

        Assert.Equal(["Akten"], (await NewService(ctx).GetChaptersAsync()).Select(c => c.Title));
    }

    [Fact]
    public async Task A_chapter_that_no_longer_ships_stays_for_an_edited_article()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);
        await EditAsync(ctx, "Von Hand");

        await SeedAsync(ctx, ChapterReplaced(), [], 2);

        Assert.Equal(["Akten", "Erste Schritte"], (await NewService(ctx).GetChaptersAsync()).Select(c => c.Title));
    }

    [Fact]
    public async Task An_article_switched_off_by_an_editor_stays_off()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, OneChapter(), OneTerm, 1);
        var service = NewService(ctx);
        var chapter = (await service.GetAllChaptersAsync()).Single();
        var article = (await service.GetAllArticlesAsync(chapter.Id)).Single();
        await service.RefreshArticleAsync(article.Id,
            new HandbookArticleInput(chapter.Id, article.Slug, article.Title, article.Summary, article.ContentHtml, null, null, null, 0, IsVisible: false),
            Leader());

        await SeedAsync(ctx, OneChapter(), OneTerm, 2);

        Assert.Null(await NewService(ctx).GetArticleAsync("anmelden"));
    }

    [Fact]
    public async Task An_old_address_leads_to_the_article_that_took_over()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, HandbookContent.Chapters, HandbookContent.Terms, HandbookContent.Revision);
        var service = NewService(ctx);

        foreach (var old in HandbookContent.Retired)
        {
            var expected = HandbookContent.Chapters.SelectMany(c => c.Articles).Single(a => a.Key == old.SuccessorKey);
            Assert.Equal(expected.Slug, (await service.GetArticleAsync(old.Slug))?.Slug);
        }
        foreach (var old in HandbookContent.RetiredChapters)
        {
            Assert.Equal(HandbookContent.Chapters.Single(c => c.Key == old.SuccessorKey).Slug, HandbookContent.ChapterAfter(old.Slug));
        }
        Assert.Null(HandbookContent.ChapterAfter("erste-schritte"));
        Assert.Null(HandbookContent.ChapterAfter(null));
    }

    /// <summary>Every key that ever shipped. Add new ones here; one that goes belongs into <c>Retired</c>, never out of this list.</summary>
    private static readonly string[] EverShipped =
    [
        "art-abmeldungen", "art-administration", "art-administration-disziplinar",
        "art-administration-oeffentlichkeit", "art-administration-personalgewinnung",
        "art-administration-personalwesen", "art-agenten-verwalten", "art-akte-teilen", "art-akten-export",
        "art-aktenfuehrer", "art-aktenzeichen", "art-aktivitaeten", "art-aktualitaet", "art-anmelden",
        "art-anordnungen", "art-archiv", "art-asservate", "art-aufgaben", "art-ausbildung", "art-ausscheiden",
        "art-befoerderung", "art-begruendungspflicht", "art-belohnung", "art-benachrichtigungen",
        "art-besprechungen", "art-bestenliste", "art-beweisprotokolle", "art-bewerbungen", "art-brett",
        "art-buergerhinweise", "art-dashboard", "art-dienstaufsicht", "art-dienstausweis",
        "art-dienstverordnung", "art-direktnachrichten", "art-discord-bot", "art-discord-rollen", "art-doks",
        "art-dokumente", "art-drogenrouten", "art-druck", "art-dubletten", "art-dvo-abteilungen",
        "art-dvo-dienstgrade", "art-dvo-schusswaffengebrauch", "art-ebenen", "art-ehrungen", "art-eignungstest",
        "art-einarbeitung", "art-einsatzalarme", "art-einspruch", "art-einstellungen", "art-einstufung",
        "art-einzelvergabe", "art-entfuehrungen", "art-entwuerfe", "art-ergreifung", "art-ermittlungen",
        "art-ermittlungshinweise", "art-fahndung-anlegen", "art-fahndung-grundlagen", "art-feedback",
        "art-finanzierungen", "art-fotos", "art-fraktionen", "art-freigaben", "art-funkplan",
        "art-gegenaufklaerung", "art-gesetze", "art-google-import", "art-graph", "art-handbuch-pflegen",
        "art-handy-app", "art-hilfe-finden", "art-inaktivitaet", "art-informanten", "art-interne-tests",
        "art-kalender", "art-kalender-abo", "art-kasse", "art-kommentare", "art-kontingent", "art-kopfgeld",
        "art-kurzbefehle", "art-lageberichte", "art-listen-ansichten", "art-meine-schicht",
        "art-menue-anpassen", "art-module", "art-nachrichten", "art-nachweis", "art-neu-seit-besuch",
        "art-neuerungen", "art-noosei", "art-nutzungsstatistik", "art-oberflaeche", "art-observationen",
        "art-oeffentliche-lage", "art-operationen", "art-organigramm", "art-papierkorb",
        "art-parlament-anfragen", "art-parteien", "art-partner", "art-personal-board", "art-personalakte",
        "art-personenakte", "art-personengruppen", "art-pings", "art-plus-knopf", "art-praesentationen",
        "art-presse", "art-profil", "art-quellen", "art-rechte", "art-sachfahndung", "art-schnellerfassung",
        "art-score", "art-sperren", "art-statistik", "art-steckbrief", "art-stellen", "art-stichworte",
        "art-suche-ueberwachen", "art-suchen", "art-taskforces", "art-tests-vergeben", "art-text-editor",
        "art-textbausteine", "art-tickets", "art-verknuepfungen", "art-verpflegung", "art-verschlusssachen",
        "art-vorgaenge", "art-watchlist", "art-wiedervorlagen", "art-wiedervorlagen-rueckstand",
    ];

    private static readonly string[] EverShippedChapters =
    [
        "kap-administration", "kap-akten", "kap-dienstbetrieb", "kap-dienstvorschrift", "kap-ermitteln",
        "kap-erste-schritte", "kap-fahndung", "kap-leitung", "kap-personal", "kap-werkzeuge",
    ];

    /// <summary>A key that just disappears would strand its row, its address and every edit made to it.</summary>
    [Fact]
    public void No_key_leaves_the_book_unnoticed()
    {
        var articles = HandbookContent.Chapters.SelectMany(c => c.Articles).Select(a => a.Key)
            .Concat(HandbookContent.Retired.Select(r => r.Key)).Order(StringComparer.Ordinal);
        var chapters = HandbookContent.Chapters.Select(c => c.Key)
            .Concat(HandbookContent.RetiredChapters.Select(r => r.Key)).Order(StringComparer.Ordinal);

        Assert.Equal(EverShipped.Order(StringComparer.Ordinal), articles);
        Assert.Equal(EverShippedChapters.Order(StringComparer.Ordinal), chapters);
    }

    [Fact]
    public void An_old_address_is_not_taken_by_a_shipped_one()
    {
        var slugs = HandbookContent.Chapters.SelectMany(c => c.Articles).Select(a => a.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var chapterSlugs = HandbookContent.Chapters.Select(c => c.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.DoesNotContain(HandbookContent.Retired, r => slugs.Contains(r.Slug));
        Assert.DoesNotContain(HandbookContent.RetiredChapters, r => chapterSlugs.Contains(r.Slug));
    }

    // --- wording and drawings --------------------------------------------

    private static string Source(string relative, [CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", "NOOSE-Website", relative));

    private static IEnumerable<(string Where, string Text)> ShippedTexts()
    {
        foreach (var chapter in HandbookContent.Chapters)
        {
            yield return (chapter.Key, $"{chapter.Title} {chapter.Description}");
            foreach (var article in chapter.Articles)
            {
                var steps = string.Join(' ', (article.Steps ?? []).Select(s => $"{s.Title} {s.Text}"));
                yield return (article.Key, $"{article.Title} {article.Summary} {article.ContentHtml} {article.RoleplayHtml} {steps}");
            }
        }
        foreach (var term in HandbookContent.Terms)
        {
            yield return (term.Key, $"{term.Term} {term.ShortDefinition} {term.Synonyms} {term.ExplanationHtml}");
        }
    }

    /// <summary>Plain sentences; the words of the screen stand in quotes, never in italics.</summary>
    [Theory]
    [InlineData("\u2014")]
    [InlineData("\u2013")]
    [InlineData("\u00b7")]
    [InlineData("\u2192")]
    [InlineData("\u2190")]
    [InlineData("<em>")]
    [InlineData("in der Fußzeile")]
    [InlineData("rechtegefiltert")]
    public void The_shipped_text_avoids(string sign)
        => Assert.Empty(ShippedTexts().Where(t => t.Text.Contains(sign, StringComparison.Ordinal)).Select(t => t.Where));

    [Fact]
    public void Every_quote_in_the_shipped_text_is_closed()
        => Assert.Empty(ShippedTexts().Where(t => t.Text.Count(c => c == '\u201e') != t.Text.Count(c => c == '\u201c')).Select(t => t.Where));

    [Fact]
    public void Every_drawing_takes_its_colours_from_the_tokens()
    {
        var files = Directory.GetFiles(Source("Components/Pages/Handbook/Diagrams"), "*.razor");

        Assert.NotEmpty(files);
        Assert.All(files, f =>
        {
            var text = File.ReadAllText(f);
            Assert.DoesNotContain("--mud-", text, StringComparison.Ordinal);
            Assert.DoesNotMatch("(fill|stroke)=\"(#|rgb)", text);
        });
    }

    /// <summary>The drawn header has to follow the real one.</summary>
    [Fact]
    public void The_layout_drawing_names_every_area()
    {
        var text = System.Net.WebUtility.HtmlDecode(File.ReadAllText(Source("Components/Pages/Handbook/Diagrams/LayoutDiagram.razor")));

        Assert.All(
            new[] { NavArea.Akten, NavArea.Ermittlung, NavArea.Analyse, NavArea.Dienststelle, NavArea.Leitung },
            area => Assert.Contains($">{NavAreaCatalog.Name(area)}<", text, StringComparison.Ordinal));
        Assert.Contains($">{NavAreaCatalog.LookUp}<", text, StringComparison.Ordinal);
    }
}

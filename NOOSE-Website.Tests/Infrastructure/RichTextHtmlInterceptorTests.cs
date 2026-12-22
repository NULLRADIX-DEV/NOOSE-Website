using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>What the rich-text interceptor moves into files, and what it deliberately leaves alone.</summary>
/// <remarks>
/// The audit interceptor rides along: the TextImage rows are added by this interceptor, and only the production
/// order proves they still get their stamp.
/// </remarks>
public sealed class RichTextHtmlInterceptorTests
{
    // one transparent pixel, small enough for every base64 branch
    private const string MiniBild = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    private sealed class FixedUser(CurrentUserInfo info) : ICurrentUserService
    {
        public Task<CurrentUserInfo> GetAsync() => Task.FromResult(info);

        public CurrentUserInfo Get() => info;
    }

    private sealed class InMemoryStorage : ITextImageStorageService
    {
        private readonly Dictionary<string, byte[]> _dateien = new();

        public long MaxBytes { get; set; } = 8 * 1024 * 1024;

        public IReadOnlyDictionary<string, byte[]> Dateien => _dateien;

        public bool IsAllowedType(string contentType)
            => contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

        public Task<string> SaveAsync(Stream content, string contentType, CancellationToken cancellationToken = default)
        {
            using var puffer = new MemoryStream();
            content.CopyTo(puffer);
            var name = $"{Guid.NewGuid():N}.png";
            _dateien[name] = puffer.ToArray();
            return Task.FromResult(name);
        }

        public Stream OpenRead(string fileNameSaved) => new MemoryStream(_dateien[fileNameSaved]);

        public void Delete(string fileNameSaved) => _dateien.Remove(fileNameSaved);
    }

    private static (RichTextHtmlInterceptor Interceptor, InMemoryStorage Storage) Aufbau(
        Action<InMemoryStorage>? einstellen = null, SqliteTestContext? ctx = null)
    {
        var storage = new InMemoryStorage();
        einstellen?.Invoke(storage);
        var services = new ServiceCollection();
        services.AddSingleton<ITextImageStorageService>(storage);
        // the sweep after the commit opens a context of its own; without a factory it quietly does nothing
        if (ctx is not null)
        {
            services.AddSingleton<IDbContextFactory<AppDbContext>>(new TestDbContextFactory(ctx.Options));
        }
        var provider = services.BuildServiceProvider();
        return (new RichTextHtmlInterceptor(provider.GetRequiredService<IServiceScopeFactory>()), storage);
    }

    /// <summary>A picture taken out of a text takes its row and its file with it.</summary>
    [Fact]
    public async Task An_image_removed_from_the_text_is_cleaned_up()
    {
        using var ctx = new SqliteTestContext();
        var (interceptor, storage) = Aufbau(ctx: ctx);
        await using (var db = MitKette(ctx, interceptor))
        {
            db.Documents.Add(new Document { Id = "d20", Title = "Lagebild", ContentHtml = DokumentHtml() });
            await db.SaveChangesAsync();
        }

        await using var vorher = ctx.NewContext();
        var datei = (await vorher.TextImages.SingleAsync()).FileNameSaved;

        await using (var db = MitKette(ctx, interceptor))
        {
            var dokument = await db.Documents.SingleAsync();
            dokument.ContentHtml = "<p>Lagebild ohne Bild.</p>";
            await db.SaveChangesAsync();
        }

        await using var check = ctx.NewContext();
        Assert.Empty(await check.TextImages.IgnoreQueryFilters().ToListAsync());
        Assert.DoesNotContain(datei, storage.Dateien.Keys);
    }

    /// <summary>A comment files its picture under the record it hangs on, not under itself.</summary>
    /// <remarks>
    /// <c>CommentPanel</c> hands the carrier's own EntityType/EntityId to the store, so a picture pasted into a
    /// comment on a document is filed as "Document". A clean-up that removed everything the document's own column
    /// does not mention would delete exactly those - the text referencing them lives in another row entirely.
    /// </remarks>
    [Fact]
    public async Task A_picture_belonging_to_a_comment_on_the_same_record_survives()
    {
        using var ctx = new SqliteTestContext();
        var (interceptor, _) = Aufbau(ctx: ctx);
        await using (var db = MitKette(ctx, interceptor))
        {
            db.Documents.Add(new Document { Id = "d21", Title = "Lagebild", ContentHtml = DokumentHtml() });
            // the comment's own picture, filed under the document exactly as the paste path files it
            db.TextImages.Add(new TextImage
            {
                Id = "bild-aus-kommentar",
                EntityType = nameof(Document),
                EntityId = "d21",
                FileNameSaved = "kommentar.png",
                ContentType = "image/png",
                SizeBytes = 1,
            });
            await db.SaveChangesAsync();
        }

        await using (var db = MitKette(ctx, interceptor))
        {
            var dokument = await db.Documents.SingleAsync();
            dokument.ContentHtml = "<p>Der Text steht jetzt ohne Bild da.</p>";
            await db.SaveChangesAsync();
        }

        await using var check = ctx.NewContext();
        var uebrig = await check.TextImages.IgnoreQueryFilters().Select(b => b.Id).ToListAsync();
        Assert.Contains("bild-aus-kommentar", uebrig);
    }

    private static AppDbContext MitKette(SqliteTestContext ctx, RichTextHtmlInterceptor interceptor)
        => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(ctx.Connection)
            .AddInterceptors(
                interceptor,
                new AuditSaveChangesInterceptor(new FixedUser(new CurrentUserInfo("tester", "Tester", false, false, false))))
            .Options);

    private static string DokumentHtml() => $"<p>Lagebild</p><img src=\"data:image/png;base64,{MiniBild}\">";

    [Fact]
    public async Task A_data_uri_becomes_a_file_row_and_a_url()
    {
        using var ctx = new SqliteTestContext();
        var (interceptor, storage) = Aufbau();
        await using (var db = MitKette(ctx, interceptor))
        {
            db.Documents.Add(new Document { Id = "d1", Title = "Lagebild", ContentHtml = DokumentHtml() });
            await db.SaveChangesAsync();
        }

        await using var check = ctx.NewContext();
        var dokument = await check.Documents.SingleAsync();
        var bild = await check.TextImages.SingleAsync();
        Assert.DoesNotContain("data:image", dokument.ContentHtml);
        Assert.Contains($"<img src=\"/dateien/textbilder/{bild.Id}\">", dokument.ContentHtml);
        Assert.Equal(nameof(Document), bild.EntityType);
        Assert.Equal("d1", bild.EntityId);
        Assert.Equal("image/png", bild.ContentType);
        Assert.Equal(Convert.FromBase64String(MiniBild), storage.Dateien[bild.FileNameSaved]);
        // the audit interceptor runs after this one and must still see the added row
        Assert.Equal("tester", bild.CreatedById);
    }

    /// <summary>A text with headings and no picture is the ordinary case for a table of contents — and it used to
    /// slip past the candidate filter, so every link of its own table of contents pointed at nothing.</summary>
    [Fact]
    public async Task Headings_get_their_anchors_without_a_picture_in_the_document()
    {
        using var ctx = new SqliteTestContext();
        var (interceptor, _) = Aufbau();
        await using (var db = MitKette(ctx, interceptor))
        {
            db.Documents.Add(new Document
            {
                Id = "d9",
                Title = "Lagebild",
                ContentHtml = "<h2>Lagebild</h2><p>Text ohne jedes Bild.</p><h2>Bewertung</h2>",
            });
            await db.SaveChangesAsync();
        }

        await using var check = ctx.NewContext();
        var dokument = await check.Documents.SingleAsync();
        Assert.Contains("id=\"lagebild\"", dokument.ContentHtml);
        Assert.Contains("id=\"bewertung\"", dokument.ContentHtml);
    }

    [Fact]
    public async Task An_image_the_storage_refuses_stays_inline()
    {
        using var ctx = new SqliteTestContext();
        var (interceptor, storage) = Aufbau(s => s.MaxBytes = 4);
        await using (var db = MitKette(ctx, interceptor))
        {
            db.Documents.Add(new Document { Id = "d1", Title = "Lagebild", ContentHtml = DokumentHtml() });
            await db.SaveChangesAsync();
        }

        await using var check = ctx.NewContext();
        Assert.Contains("data:image", (await check.Documents.SingleAsync()).ContentHtml);
        Assert.Empty(storage.Dateien);
        Assert.Equal(0, await check.TextImages.CountAsync());
    }

    [Fact]
    public async Task A_public_carrier_keeps_its_base64()
    {
        // the delivery endpoint is internal-only, so a press row must never hand out a URL
        using var ctx = new SqliteTestContext();
        var (interceptor, storage) = Aufbau();
        await using (var db = MitKette(ctx, interceptor))
        {
            db.Pressemitteilungen.Add(new Pressemitteilung { Id = "p1", DraftHtml = DokumentHtml() });
            await db.SaveChangesAsync();
        }

        await using var check = ctx.NewContext();
        Assert.Contains("data:image", (await check.Pressemitteilungen.SingleAsync()).DraftHtml);
        Assert.Empty(storage.Dateien);
    }

    [Fact]
    public async Task A_non_image_data_uri_is_left_alone()
    {
        using var ctx = new SqliteTestContext();
        var (interceptor, storage) = Aufbau();
        await using (var db = MitKette(ctx, interceptor))
        {
            db.Documents.Add(new Document
            {
                Id = "d1",
                Title = "Anhang",
                ContentHtml = "<img src=\"data:application/pdf;base64,AAAA\">",
            });
            await db.SaveChangesAsync();
        }

        await using var check = ctx.NewContext();
        Assert.Contains("data:application/pdf", (await check.Documents.SingleAsync()).ContentHtml);
        Assert.Empty(storage.Dateien);
    }

    [Fact]
    public async Task An_untouched_column_is_not_rewritten()
    {
        // a row that was saved before this interceptor existed keeps its base64 until its text changes
        using var ctx = new SqliteTestContext();
        await using (var seed = ctx.NewContext())
        {
            seed.Documents.Add(new Document { Id = "d1", Title = "Alt", ContentHtml = DokumentHtml() });
            await seed.SaveChangesAsync();
        }
        var (interceptor, storage) = Aufbau();

        await using (var db = MitKette(ctx, interceptor))
        {
            var dokument = await db.Documents.SingleAsync();
            dokument.Title = "Neu";
            await db.SaveChangesAsync();
        }

        await using var check = ctx.NewContext();
        Assert.Contains("data:image", (await check.Documents.SingleAsync()).ContentHtml);
        Assert.Empty(storage.Dateien);
    }

    [Fact]
    public async Task A_caption_line_becomes_a_figure_on_save()
    {
        // the second save of the same picture has no base64 left, but the caption still has to be folded
        using var ctx = new SqliteTestContext();
        var (interceptor, _) = Aufbau();
        await using (var db = MitKette(ctx, interceptor))
        {
            db.Documents.Add(new Document
            {
                Id = "d1",
                Title = "Lagebild",
                ContentHtml = "<p class=\"ql-align-center\"><img src=\"/dateien/textbilder/a\"></p>"
                    + "<p class=\"noose-bildtext\">Hafen bei Nacht</p>",
            });
            await db.SaveChangesAsync();
        }

        await using var check = ctx.NewContext();
        var html = (await check.Documents.SingleAsync()).ContentHtml;
        Assert.Contains("<figure", html);
        Assert.Contains("<figcaption", html);
        Assert.Contains("Hafen bei Nacht", html);
        Assert.Contains("ql-align-center", html);
        Assert.DoesNotContain("noose-bildtext", html);
    }

    [Fact]
    public async Task A_synchronous_save_takes_the_same_path()
    {
        using var ctx = new SqliteTestContext();
        var (interceptor, storage) = Aufbau();
        await using (var db = MitKette(ctx, interceptor))
        {
            db.AgentNotes.Add(new AgentNote
            {
                Id = "n1",
                AgentId = "agent-1",
                EntryDate = new DateTime(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc),
                Text = DokumentHtml(),
            });
            db.SaveChanges();
        }

        await using var check = ctx.NewContext();
        Assert.DoesNotContain("data:image", (await check.AgentNotes.SingleAsync()).Text);
        Assert.Single(storage.Dateien);
    }
}

/// <summary>The registry is the allowlist of the read gate; these invariants keep it honest.</summary>
public sealed class RichTextImageFieldsTests
{
    [Fact]
    public void Every_registered_property_exists_in_the_model()
    {
        using var ctx = new SqliteTestContext();
        using var db = ctx.NewContext();

        foreach (var typ in RichTextImageFields.Types)
        {
            var entity = db.Model.FindEntityType(typ);
            Assert.NotNull(entity);
            foreach (var feld in RichTextImageFields.For(typ))
            {
                Assert.NotNull(entity!.FindProperty(feld));
            }
        }
    }

    /// <summary>Same tripwire for the anchor list: a column named there by a typo would simply never get ids,
    /// and the only symptom is a table of contents whose links go nowhere.</summary>
    [Fact]
    public void Every_anchored_property_exists_in_the_model()
    {
        using var ctx = new SqliteTestContext();
        using var db = ctx.NewContext();

        foreach (var typ in RichTextAnchorFields.Types)
        {
            var entity = db.Model.FindEntityType(typ);
            Assert.NotNull(entity);
            foreach (var feld in RichTextAnchorFields.For(typ))
            {
                Assert.NotNull(entity!.FindProperty(feld));
            }
        }
    }

    /// <summary>The anchor list must cover the image list: an image carrier that lost its anchors would go
    /// unnoticed, since both passes run from the same candidate loop.</summary>
    [Fact]
    public void Anchors_cover_every_image_carrier()
    {
        foreach (var typ in RichTextImageFields.Types)
        {
            Assert.All(RichTextImageFields.For(typ), feld => Assert.Contains(feld, RichTextAnchorFields.For(typ)));
        }
    }

    [Fact]
    public async Task Every_registered_carrier_is_answered_by_the_record_gate()
    {
        // a missing row is never visible
        using var ctx = new SqliteTestContext();
        await using var db = ctx.NewContext();
        var scope = new ViewerScope(true, true, "ich", null, IsLeadership: true, MayAgenda: true, IsInternalAgent: true);

        foreach (var typ in RichTextImageFields.Types)
        {
            Assert.False(await Visibility.IsRecordVisibleAsync(db, typ.Name, "gibt-es-nicht", scope));
        }
    }

    [Fact]
    public void Public_carriers_stay_unregistered()
    {
        string[] oeffentlich =
        [
            nameof(Pressemitteilung), nameof(OeffentlicheSeite), nameof(OeffentlicheWarnung),
            nameof(OeffentlicherLagebericht), nameof(OeffentlicheFaqEintrag),
            nameof(OeffentlichesFraktionsprofil), nameof(OeffentlicheFahndung),
        ];

        foreach (var name in oeffentlich)
        {
            Assert.False(RichTextImageFields.IsRegistered(name));
        }
    }
}

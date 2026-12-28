using System.Security.Claims;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>What the shelf says about a book: only from the paragraphs the viewer may see, and without their texts.</summary>
public sealed class LawShelfServiceTests
{
    private static ClaimsPrincipal Leader() => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

    private static LawService Service(SqliteTestContext ctx, QueryCounter? counter = null)
        => new(counter?.FactoryFor(ctx) ?? ctx.Factory, Substitute.For<IPublicLawService>(), RareDataTests.Fresh());

    private static void Seed(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        db.LawBooks.Add(new LawBook { Abbreviation = "StGB", Name = "Strafgesetzbuch", SortOrder = 1 });
        db.LawBooks.Add(new LawBook { Abbreviation = "Leer", Name = "Leeres Buch", SortOrder = 2 });
        db.Laws.Add(new Law { Id = "a", LawBook = "StGB", Paragraph = "§ 1", Title = "Mord", Section = "I. Leben", Text = "<p>TEXTEINS</p>", SortOrder = 1 });
        db.Laws.Add(new Law { Id = "b", LawBook = "stgb", Paragraph = "§ 2", Title = "Raub", Section = "II. Eigentum", Text = "<p>TEXTZWEI</p>", SortOrder = 2 });
        db.Laws.Add(new Law { Id = "c", LawBook = "StGB", Paragraph = "§ 3", Title = "Betrug", Section = "ii. eigentum", Text = "<p>x</p>", SortOrder = 3 });
        db.Laws.Add(new Law { Id = "d", LawBook = "StGB", Paragraph = "§ 4", Title = "Untreue", Section = " ", Text = "<p>x</p>", SortOrder = 4 });
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Law), EntityId = "b", Agency = PartnerAgency.DoJ });
        db.SaveChanges();
    }

    [Fact]
    public async Task A_book_carries_its_chapters_first_titles_and_latest_change()
    {
        using var ctx = new SqliteTestContext();
        Seed(ctx);

        var books = await Service(ctx).GetBooksAsync();

        var book = books.Single(b => b.Abbreviation == "StGB");
        Assert.Equal(4, book.ParagraphCount);
        Assert.Equal(["I. Leben", "II. Eigentum"], book.Sections);
        Assert.Equal(["Mord", "Raub", "Betrug"], book.Titles);
        Assert.NotNull(book.ChangedAt);
        var empty = books.Single(b => b.Abbreviation == "Leer");
        Assert.Null(empty.ChangedAt);
        Assert.Empty(empty.Sections);
    }

    [Fact]
    public async Task A_partner_learns_nothing_of_paragraphs_that_were_not_released()
    {
        using var ctx = new SqliteTestContext();
        Seed(ctx);
        var service = Service(ctx);

        var book = Assert.Single(await service.GetBooksAsync(partnerAgency: PartnerAgency.DoJ));
        var content = (await service.GetBookAsync("StGB", partnerAgency: PartnerAgency.DoJ))!;

        Assert.Equal(1, book.ParagraphCount);
        Assert.Equal(["II. Eigentum"], book.Sections);
        Assert.Equal(["Raub"], book.Titles);
        Assert.Equal(["b"], content.Paragraphs.Select(p => p.Id));
        Assert.Equal(book.Sections, content.Book.Sections);
        Assert.Empty(await service.GetBooksAsync(partnerAgency: PartnerAgency.Parlament));
        Assert.Null(await service.GetAsync("a", partnerAgency: PartnerAgency.DoJ));
    }

    [Fact]
    public async Task The_shelf_takes_two_queries_and_never_the_texts()
    {
        using var ctx = new SqliteTestContext();
        Seed(ctx);
        var counter = new QueryCounter();
        var service = Service(ctx, counter);

        await service.GetBooksAsync();

        Assert.Equal(2, counter.Commands);
        Assert.All(counter.CommandTexts, sql => Assert.DoesNotContain("\"Text\"", sql, StringComparison.Ordinal));
        // kept until somebody writes
        counter.Reset();
        await service.GetBooksAsync();
        Assert.Equal(0, counter.Commands);
    }

    [Fact]
    public async Task Leadership_edits_show_on_the_shelf_at_once()
    {
        using var ctx = new SqliteTestContext();
        Seed(ctx);
        var service = Service(ctx);
        await service.GetBooksAsync();

        await service.CreateAsync(new LawInput { LawBook = "Leer", Paragraph = "§ 1", Title = "Anfang", Section = "Neu", Text = "<p>x</p>" }, Leader());

        Assert.Equal(["Neu"], (await service.GetBooksAsync()).Single(b => b.Abbreviation == "Leer").Sections);
    }
}

using System.Security.Claims;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Financing;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Financing;
using NOOSE_Website.Models.Food;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Law books, financing and food catalogs served from the rarely-changed cache.</summary>
public sealed class CatalogCacheTests
{
    private static ClaimsPrincipal Leader()
        => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

    private static LawService NewLaws(SqliteTestContext ctx, RareData rare)
        => new(ctx.Factory, Substitute.For<IPublicLawService>(), rare);

    private static LawInput Paragraph(string book, string paragraph) => new()
    {
        LawBook = book,
        Paragraph = paragraph,
        Title = "Titel " + paragraph,
        Text = "<p>Wer …</p>",
    };

    // law books

    [Fact]
    public async Task Law_books_are_cached_until_a_write()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewLaws(ctx, RareDataTests.Fresh());
        await svc.CreateBookAsync(new LawBookInput { Abbreviation = "StGB", Name = "Strafgesetzbuch" }, Leader());
        Assert.Single(await svc.GetBooksAsync());

        using (var db = ctx.NewContext())
        {
            db.LawBooks.Add(new LawBook { Abbreviation = "StPO", Name = "Strafprozess", SortOrder = 2 });
            db.SaveChanges();
        }
        Assert.Single(await svc.GetBooksAsync());

        await svc.CreateBookAsync(new LawBookInput { Abbreviation = "WaffG", Name = "Waffengesetz" }, Leader());
        Assert.Equal(3, (await svc.GetBooksAsync()).Count);
    }

    [Fact]
    public async Task Law_book_content_is_cached_per_book()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewLaws(ctx, RareDataTests.Fresh());
        await svc.CreateAsync(Paragraph("abc", "§ 1"), Leader());
        Assert.Single((await svc.GetBookAsync("abc"))!.Paragraphs);

        using (var db = ctx.NewContext())
        {
            db.Laws.Add(new Law { LawBook = "abc", Paragraph = "§ 9", Title = "Direkt", Text = "<p>x</p>", SortOrder = 9 });
            db.SaveChanges();
        }
        Assert.Single((await svc.GetBookAsync("abc"))!.Paragraphs);

        await svc.CreateAsync(Paragraph("abc", "§ 2"), Leader());
        Assert.Equal(3, (await svc.GetBookAsync("ABC"))!.Paragraphs.Count);
    }

    [Fact]
    public async Task Law_book_spellings_share_one_cache_entry()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewLaws(ctx, RareDataTests.Fresh());
        await svc.CreateAsync(Paragraph("StGB", "§ 1"), Leader());
        Assert.Single((await svc.GetBookAsync("STGB"))!.Paragraphs);

        using (var db = ctx.NewContext())
        {
            db.Laws.Add(new Law { LawBook = "StGB", Paragraph = "§ 9", Title = "Direkt", Text = "<p>x</p>", SortOrder = 9 });
            db.SaveChanges();
        }

        Assert.Single((await svc.GetBookAsync("stgb"))!.Paragraphs);
        Assert.Single((await svc.GetBookAsync(" StGB "))!.Paragraphs);
    }

    [Fact]
    public async Task Partner_books_are_not_cached()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewLaws(ctx, RareDataTests.Fresh());
        var first = await svc.CreateAsync(Paragraph("StGB", "§ 1"), Leader());
        using (var db = ctx.NewContext())
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Law), EntityId = first.Id, Agency = PartnerAgency.DoJ });
            db.SaveChanges();
        }
        Assert.Single((await svc.GetBookAsync("StGB", partnerAgency: PartnerAgency.DoJ))!.Paragraphs);
        Assert.Equal(1, Assert.Single(await svc.GetBooksAsync(partnerAgency: PartnerAgency.DoJ)).ParagraphCount);

        Law second;
        using (var db = ctx.NewContext())
        {
            second = new Law { LawBook = "StGB", Paragraph = "§ 2", Title = "Zweiter", Text = "<p>x</p>", SortOrder = 2 };
            db.Laws.Add(second);
            db.SaveChanges();
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Law), EntityId = second.Id, Agency = PartnerAgency.DoJ });
            db.SaveChanges();
        }

        Assert.Equal(2, (await svc.GetBookAsync("StGB", partnerAgency: PartnerAgency.DoJ))!.Paragraphs.Count);
        Assert.Equal(2, Assert.Single(await svc.GetBooksAsync(partnerAgency: PartnerAgency.DoJ)).ParagraphCount);
    }

    [Fact]
    public async Task Law_books_returns_copies()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewLaws(ctx, RareDataTests.Fresh());
        await svc.CreateAsync(Paragraph("StGB", "§ 1"), Leader());

        (await svc.GetBooksAsync()).Clear();
        var content = (await svc.GetBookAsync("StGB"))!;
        content.Paragraphs[0].Title = "geändert";

        Assert.Single(await svc.GetBooksAsync());
        Assert.Equal("Titel § 1", (await svc.GetBookAsync("StGB"))!.Paragraphs[0].Title);
    }

    // financing

    private static FinancingItemInput Financing(string name, string? category = null, bool active = true) => new()
    {
        Name = name,
        Category = category,
        UnitPrice = 1_000m,
        SubsidyPercent = 100,
        MaxQuantity = 1,
        MinimumRank = Rank.Trainee,
        IsActive = active,
    };

    [Fact]
    public async Task Financing_catalog_is_cached_until_a_write()
    {
        using var ctx = new SqliteTestContext();
        var svc = new FinancingCatalogService(ctx.Factory, Substitute.For<IProfileSuggestionService>(), RareDataTests.Fresh());
        await svc.CreateAsync(Financing("Weste"), Leader());
        Assert.Single(await svc.GetAllAsync());

        using (var db = ctx.NewContext())
        {
            db.FinancingItems.Add(new FinancingItem { Name = "Direkt", UnitPrice = 5 });
            db.SaveChanges();
        }
        Assert.Single(await svc.GetAllAsync());
        Assert.Single(await svc.GetActiveAsync());

        await svc.CreateAsync(Financing("Funk"), Leader());
        Assert.Equal(3, (await svc.GetAllAsync()).Count);
    }

    [Fact]
    public async Task Financing_category_rename_retires_the_catalog()
    {
        using var ctx = new SqliteTestContext();
        var rare = RareDataTests.Fresh();
        var suggestions = new ProfileSuggestionService(ctx.Factory, rare);
        var svc = new FinancingCatalogService(ctx.Factory, suggestions, rare);
        await svc.CreateAsync(Financing("Weste", "Alt"), Leader());
        Assert.Equal("Alt", Assert.Single(await svc.GetAllAsync()).Category);
        string entryId;
        using (var db = ctx.NewContext())
        {
            entryId = db.ProfileSuggestions.Single(v => v.Type == SuggestionType.FinancingCategory && v.Value == "Alt").Id;
        }

        await suggestions.RenameAsync(entryId, "Neu", Leader());
        Assert.Equal("Neu", Assert.Single(await svc.GetAllAsync()).Category);

        await suggestions.DeleteAsync(entryId, Leader());
        Assert.Null(Assert.Single(await svc.GetAllAsync()).Category);
    }

    [Fact]
    public async Task Financing_catalog_returns_copies()
    {
        using var ctx = new SqliteTestContext();
        var svc = new FinancingCatalogService(ctx.Factory, Substitute.For<IProfileSuggestionService>(), RareDataTests.Fresh());
        await svc.CreateAsync(Financing("Weste"), Leader());

        (await svc.GetAllAsync())[0].Name = "geändert";
        (await svc.GetActiveAsync())[0].IsActive = false;

        var again = Assert.Single(await svc.GetActiveAsync());
        Assert.Equal("Weste", again.Name);
    }

    // food

    private sealed record FoodHarness(FoodCatalogService Svc, EvidenceService Evidence);

    private static FoodHarness BuildFood(SqliteTestContext ctx)
    {
        var caseNo = Substitute.For<ICaseNumberService>();
        var seq = 0;
        caseNo.NextAsync(Arg.Any<NOOSE_Website.Data.AppDbContext>(), "ASS", Arg.Any<CancellationToken>())
            .Returns(_ => $"FIB-ASS-2026-{++seq:0000}");
        var rare = RareDataTests.Fresh();
        var evidence = new EvidenceService(ctx.Factory, caseNo, Substitute.For<IEvidenceImageStorageService>(),
            new ProfileSuggestionService(ctx.Factory, rare), Substitute.For<IPersonService>());
        return new FoodHarness(new FoodCatalogService(ctx.Factory, evidence, rare), evidence);
    }

    private static async Task<string> DepositAsync(EvidenceService evidence, string name, int quantity)
    {
        await evidence.CreateEntryAsync(new EvidenceEntryInput
        {
            Type = EvidenceEntryType.Deposit,
            OwnerType = EvidenceService.NooseOwner,
            HandlerAgentId = "lead",
            Lines = { new EvidenceLineInput { ItemName = name, Quantity = quantity } },
        }, Leader());
        return (await evidence.GetItemByNameAsync(name))!.Id;
    }

    private static FoodItemInput FoodInput(string evidenceItemId) => new()
    {
        EvidenceItemId = evidenceItemId,
        Kind = FoodKind.Food,
        IsActive = true,
        MaxQuantity = 3,
    };

    [Fact]
    public async Task Food_catalog_rows_are_cached_but_evidence_is_live()
    {
        using var ctx = new SqliteTestContext();
        var h = BuildFood(ctx);
        var burgerId = await DepositAsync(h.Evidence, "Burger", 5);
        await h.Svc.CreateAsync(FoodInput(burgerId), Leader());
        Assert.Equal(5, Assert.Single(await h.Svc.GetAllAsync()).OnHand);

        var sodaId = await DepositAsync(h.Evidence, "Limo", 2);
        using (var db = ctx.NewContext())
        {
            db.FoodItems.Add(new NOOSE_Website.Data.Entities.Food.FoodItem { EvidenceItemId = sodaId });
            db.EvidenceItems.Single(i => i.Id == burgerId).Name = "Cheeseburger";
            db.SaveChanges();
        }
        await DepositAsync(h.Evidence, "Cheeseburger", 4);

        var row = Assert.Single(await h.Svc.GetAllAsync());
        Assert.Equal("Cheeseburger", row.Name);
        Assert.Equal(5 + 4, row.OnHand);

        await h.Svc.CreateAsync(FoodInput(await DepositAsync(h.Evidence, "Pizza", 1)), Leader());
        Assert.Equal(3, (await h.Svc.GetAllAsync()).Count);
    }

    [Fact]
    public async Task Food_catalog_returns_copies()
    {
        using var ctx = new SqliteTestContext();
        var h = BuildFood(ctx);
        var id = await DepositAsync(h.Evidence, "Burger", 5);
        await h.Svc.CreateAsync(FoodInput(id), Leader());

        var first = Assert.Single(await h.Svc.GetAllAsync());
        first.Item.MaxQuantity = 99;
        first.Item.IsActive = false;

        Assert.Equal(3, Assert.Single(await h.Svc.GetActiveAsync()).Item.MaxQuantity);
    }
}

using System.Security.Claims;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Who may mark a photo, who gets the marks to see and what the history keeps.</summary>
public sealed class PhotoMarkServiceTests : IDisposable
{
    private const string Key = "PersonPhoto/f1";

    private readonly SqliteTestContext _ctx = new();
    private readonly PhotoMarkService _svc;

    public PhotoMarkServiceTests()
    {
        _svc = new PhotoMarkService(new TestDbContextFactory(AuditChain.Options(_ctx, new AuditChain.FixedUser(new CurrentUserInfo("junior", "Falke", false, false, false)))));
    }

    public void Dispose() => _ctx.Dispose();

    private static ClaimsPrincipal Junior() => ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build();

    private static ClaimsPrincipal As(string who) => who switch
    {
        "agent" => Junior(),
        "leadership" => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build(),
        "supervision" => ClaimsPrincipalBuilder.Agent("reader").AsTeamLead().WithRank(Rank.Trainee).Build(),
        "demo" => ClaimsPrincipalBuilder.Agent("demo").WithRank(Rank.Director).AsDemo().Build(),
        "partner" => ClaimsPrincipalBuilder.Agent("partner").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build(),
        _ => ClaimsPrincipalBuilder.Anonymous(),
    };

    private static PhotoMarkInput Circle(string? text = "Narbe") => new(null, "kreis", [0.2, 0.2, 0.6, 0.6], text);

    private async Task SeedAsync(DocumentClassification level = DocumentClassification.None, string? marks = null)
    {
        await using var db = _ctx.NewContext();
        db.People.Add(Seed.Person("p1", configure: p => p.SecrecyLevel = level));
        db.PersonPhotos.Add(new PersonPhoto
        {
            Id = "f1", PersonId = "p1", FileNameSaved = "intern.png", OriginalName = "Hof.png", ContentType = "image/png", SizeBytes = 7, PhotoMarks = marks,
        });
        await db.SaveChangesAsync();
    }

    private async Task<PersonPhoto> StoredAsync()
    {
        await using var db = _ctx.NewContext();
        return await db.PersonPhotos.SingleAsync();
    }

    [Theory]
    [InlineData("agent", true)]
    [InlineData("leadership", true)]
    [InlineData("supervision", false)]
    [InlineData("demo", false)]
    [InlineData("partner", false)]
    [InlineData("visitor", false)]
    public async Task Only_who_may_change_the_photo_sets_marks(string who, bool allowed)
    {
        await SeedAsync();

        if (allowed)
        {
            await _svc.SaveAsync(Key, null, 1.5, [Circle()], As(who));
        }
        else
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.SaveAsync(Key, null, 1.5, [Circle()], As(who)));
        }

        Assert.Equal(allowed, (await StoredAsync()).PhotoMarks is not null);
    }

    [Fact]
    public async Task A_hidden_record_keeps_its_photos_from_whom_it_is_hidden()
    {
        await SeedAsync(DocumentClassification.Leadership);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _svc.SaveAsync(Key, null, 1.5, [Circle()], As("agent")));
        await _svc.SaveAsync(Key, null, 1.5, [Circle()], As("leadership"));
    }

    [Theory]
    [InlineData("PersonPhoto/anders")]
    [InlineData("FactionPhoto/f1")]
    [InlineData("f1")]
    [InlineData("")]
    public async Task An_unknown_photo_is_refused(string key)
    {
        await SeedAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.SaveAsync(key, null, 1.5, [Circle()], Junior()));
    }

    [Fact]
    public async Task The_original_stays_and_only_the_marks_change()
    {
        await SeedAsync();

        await _svc.SaveAsync(Key, null, 1.5, [Circle()], Junior());

        var photo = await StoredAsync();
        Assert.Equal(("intern.png", "Hof.png", "image/png", 7L), (photo.FileNameSaved, photo.OriginalName, photo.ContentType, photo.SizeBytes));
        var mark = Assert.Single(PhotoMarkSet.Parse(photo.PhotoMarks).Marks);
        Assert.Equal(("junior", "Narbe"), (mark.AuthorId, mark.Text));
        // no way to the files
        Assert.DoesNotContain(typeof(PhotoMarkService).GetConstructors().Single().GetParameters(), p => p.ParameterType.Name.Contains("Storage", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Who_was_slower_does_not_overwrite_the_marks_of_somebody_else()
    {
        await SeedAsync();
        var first = await _svc.SaveAsync(Key, null, 1.5, [Circle("Erste")], Junior());

        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.SaveAsync(Key, null, 1.5, [Circle("Zweite")], As("leadership")));
        await _svc.SaveAsync(Key, PhotoMarkSet.Stamp(first), 1.5, [], As("leadership"));

        Assert.Null((await StoredAsync()).PhotoMarks);
    }

    [Fact]
    public async Task The_history_of_the_person_names_every_change_in_words()
    {
        await SeedAsync();
        var stored = await _svc.SaveAsync(Key, null, 1.5, [Circle()], Junior());
        await _svc.SaveAsync(Key, PhotoMarkSet.Stamp(stored), 1.5, [], Junior());

        var timeline = await new TimelineService(_ctx.Factory).GetTimelineAsync(nameof(Person), "p1", Junior());

        var changes = timeline.Where(e => e.Title == "Foto geändert").SelectMany(e => e.Changes!).Where(c => c.Field == "Markierungen").ToList();
        Assert.Equal(2, changes.Count);
        Assert.Contains(changes, c => (c.Alt, c.New) == ("—", "Kreis (Narbe)"));
        Assert.Contains(changes, c => (c.Alt, c.New) == ("Kreis (Narbe)", "—"));
    }

    private PersonService People()
    {
        var threat = Substitute.For<IThreatScoreService>();
        return new PersonService(_ctx.Factory, Substitute.For<IFileStorageService>(), Substitute.For<IProfileSuggestionService>(),
            Substitute.For<ICaseNumberService>(), threat, Substitute.For<INotificationService>(),
            Substitute.For<NOOSE_Website.Services.Public.IPublicWantedService>(), Substitute.For<IRecencyService>(),
            new InlineThreatScoreQueue(threat), new SapGrantService(_ctx.Factory));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task A_partner_gets_the_marks_only_with_the_photo(bool wholeRecord, bool sees)
    {
        await SeedAsync(marks: PhotoMarkRules.Apply(PhotoMarkSet.Empty, [Circle()], 1.5, "junior", DateTime.UtcNow).Stored());
        await using (var db = _ctx.NewContext())
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = "p1", Agency = PartnerAgency.LSPD, IncludesChildren = wholeRecord });
            await db.SaveChangesAsync();
        }

        foreach (var person in new[]
        {
            await People().GetHeadAsync("p1", ViewerScope.From(As("partner"))),
            await People().GetDetailAsync("p1", ViewerScope.From(As("partner"))),
        })
        {
            Assert.Equal(sees, Assert.Single(person!.Photos).PhotoMarks is not null);
        }
        Assert.NotNull(Assert.Single((await People().GetHeadAsync("p1", ViewerScope.From(As("supervision"))))!.Photos).PhotoMarks);
    }
}

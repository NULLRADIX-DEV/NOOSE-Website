using System.IO.Compression;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Common;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Images;
using NOOSE_Website.Tests.Infrastructure;
using NOOSE_Website.Tests.Services.Images;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>The shapes on the shelves: the items of the list, for whoever sees the room, and how the answer travels.</summary>
public sealed class EvidenceShapeAccessTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();
    private readonly IEvidenceImageStorageService _storage = Substitute.For<IEvidenceImageStorageService>();
    private readonly EvidenceShapeService _shapes;

    public EvidenceShapeAccessTests()
    {
        _storage.OpenRead(Arg.Any<string>()).Returns(call => call.Arg<string>() == "gone.png"
            ? throw new FileNotFoundException()
            : new MemoryStream(ImageShapeTests.Disc()));
        _shapes = new EvidenceShapeService(_ctx.Factory, _storage, new ImageShapeService(NullLogger<ImageShapeService>.Instance));
        using var db = _ctx.NewContext();
        db.EvidenceItems.AddRange(
            Pictured("full", "a.png"),
            Pictured("lost", "gone.png"),
            Pictured("deleted", "b.png", deleted: true),
            new EvidenceItem { Id = "plain", Name = "plain" });
        db.SaveChanges();
    }

    public void Dispose() => _ctx.Dispose();

    private static EvidenceItem Pictured(string id, string file, bool deleted = false)
        => new() { Id = id, Name = id, ImageFileName = file, ImageContentType = "image/png", IsDeleted = deleted };

    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.Trainee).Build();

    /// <summary>Everyone who opens the page of the room.</summary>
    private static readonly Dictionary<string, ClaimsPrincipal> Inside = new()
    {
        ["agent"] = Agent,
        ["leadership"] = ClaimsPrincipalBuilder.Agent("l").WithRank(Rank.Director).Build(),
        ["supervision"] = ClaimsPrincipalBuilder.Agent("t").WithRank(Rank.Director).AsTeamLead().Build(),
        ["demo"] = ClaimsPrincipalBuilder.Agent(DemoIdentity.AgentId).WithRank(Rank.Director).AsDemo().Build(),
    };

    private static readonly Dictionary<string, ClaimsPrincipal> Outside = new()
    {
        ["partner"] = ClaimsPrincipalBuilder.Agent("p").AsPartner(PartnerAgency.DoJ, PartnerRank.Chief).Build(),
        ["citizen"] = ClaimsPrincipalBuilder.Agent("c").WithStatus(AgentStatus.Civilian).Build(),
        ["applicant"] = ClaimsPrincipalBuilder.Agent("b").WithStatus(AgentStatus.Applicant).Build(),
        ["visitor"] = ClaimsPrincipalBuilder.Anonymous(),
    };

    public static TheoryData<string> InsideNames => [.. Inside.Keys];
    public static TheoryData<string> OutsideNames => [.. Outside.Keys];

    [Theory]
    [MemberData(nameof(InsideNames))]
    public async Task Who_sees_the_room_gets_the_shapes_of_the_items_in_it(string viewer)
    {
        var sheet = await _shapes.GetSheetAsync(Inside[viewer]);

        // no deleted one, none without a picture, none whose file is gone
        Assert.Equal(["full"], ImageShapeServiceTests.Read(sheet.Packed).Select(s => s.Id));
        _storage.DidNotReceive().OpenRead("b.png");
    }

    [Theory]
    [MemberData(nameof(OutsideNames))]
    public async Task Nobody_else_gets_any(string viewer)
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _shapes.GetSheetAsync(Outside[viewer]));
        _storage.DidNotReceiveWithAnyArgs().OpenRead(default!);
    }

    [Fact]
    public async Task A_deleted_item_leaves_the_sheet()
    {
        var before = await _shapes.GetSheetAsync(Agent);
        using (var db = _ctx.NewContext())
        {
            db.EvidenceItems.Single(i => i.Id == "full").IsDeleted = true;
            db.SaveChanges();
        }

        var after = await _shapes.GetSheetAsync(Agent);

        Assert.Empty(ImageShapeServiceTests.Read(after.Packed));
        Assert.NotEqual(before.Tag, after.Tag);
    }

    // ---- the route ----

    private sealed class Route : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly RouteEndpoint _endpoint;
        public IAccessLogService Access { get; } = Substitute.For<IAccessLogService>();

        public Route(IEvidenceShapeService shapes)
        {
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddNooseAuthorization();
            builder.Services.AddSingleton(shapes);
            builder.Services.AddSingleton(Access);
            _app = builder.Build();
            _app.MapNooseEvidenceFileEndpoints();
            _endpoint = ((IEndpointRouteBuilder)_app).DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>()
                .Single(e => e.RoutePattern.RawText == NOOSE_Website.Models.Evidence.EvidenceRoomSections.ShapesAddress);
        }

        public async Task<bool> AdmitsAsync(ClaimsPrincipal user)
        {
            var policy = await AuthorizationPolicy.CombineAsync(_app.Services.GetRequiredService<IAuthorizationPolicyProvider>(),
                _endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>());
            await using var scope = _app.Services.CreateAsyncScope();
            return (await scope.ServiceProvider.GetRequiredService<IAuthorizationService>().AuthorizeAsync(user, null, policy!)).Succeeded;
        }

        public async Task<HttpContext> GetAsync(ClaimsPrincipal user, string? encoding = "gzip, deflate, br", string? known = null)
        {
            await using var scope = _app.Services.CreateAsyncScope();
            var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider, User = user };
            http.Request.Method = HttpMethods.Get;
            http.Request.Headers.AcceptEncoding = encoding;
            http.Request.Headers.IfNoneMatch = known;
            http.Response.Body = new MemoryStream();
            await _endpoint.RequestDelegate!(http);
            return http;
        }

        public ValueTask DisposeAsync() => _app.DisposeAsync();
    }

    [Fact]
    public async Task The_route_lets_in_whoever_opens_the_page()
    {
        await using var route = new Route(_shapes);

        foreach (var (name, user) in Inside)
        {
            Assert.True(await route.AdmitsAsync(user), name);
        }
        foreach (var (name, user) in Outside)
        {
            Assert.False(await route.AdmitsAsync(user), name);
        }
    }

    [Fact]
    public async Task The_answer_stays_with_the_browser_and_is_asked_for_again()
    {
        await using var route = new Route(_shapes);

        var first = await route.GetAsync(Agent);
        var tag = first.Response.Headers.ETag.ToString();
        var again = await route.GetAsync(Agent, known: tag);

        Assert.Equal(200, first.Response.StatusCode);
        Assert.Equal("private, no-cache", first.Response.Headers.CacheControl.ToString());
        Assert.Equal("gzip", first.Response.Headers.ContentEncoding.ToString());
        Assert.Equal(["full"], ImageShapeServiceTests.Read(((MemoryStream)first.Response.Body).ToArray()).Select(s => s.Id));
        Assert.Equal(304, again.Response.StatusCode);
        Assert.Equal(0, again.Response.Body.Length);
        Assert.Equal("private, no-cache", again.Response.Headers.CacheControl.ToString());
        // a look at the shelves is no look at a file
        await route.Access.DidNotReceiveWithAnyArgs().LogViewAsync(default!, default!, default);
    }

    [Fact]
    public async Task Who_cannot_unpack_gets_it_plain()
    {
        await using var route = new Route(_shapes);

        var http = await route.GetAsync(Agent, encoding: null);

        Assert.Empty(http.Response.Headers.ContentEncoding.ToString());
        using var packed = new MemoryStream();
        using (var zip = new GZipStream(packed, CompressionLevel.Fastest, leaveOpen: true))
        {
            zip.Write(((MemoryStream)http.Response.Body).ToArray());
        }
        Assert.Single(ImageShapeServiceTests.Read(packed.ToArray()));
    }
}

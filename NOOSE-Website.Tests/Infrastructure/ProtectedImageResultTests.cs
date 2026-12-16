using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NOOSE_Website.Infrastructure.Storage;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Protected images revalidate on every request and never get a lifetime.</summary>
public sealed class ProtectedImageResultTests
{
    private const string Name = "3f2b8c1e-aaaa-bbbb-cccc-0123456789ab.png";

    private static readonly Dictionary<string, string> ExcludedFiles = new()
    {
        ["LibraryFileEndpointRouteBuilderExtensions.cs"] = "documents, not images",
        ["SourcesFileEndpointRouteBuilderExtensions.cs"] = "documents, not images",
        ["TicketFileEndpointRouteBuilderExtensions.cs"] = "attachments of any type",
        ["TipFileEndpointRouteBuilderExtensions.cs"] = "attachments of any type",
        ["RecruitingFileEndpointRouteBuilderExtensions.cs"] = "application attachments",
        ["StatisticsExportEndpointRouteBuilderExtensions.cs"] = "CSV export",
        ["TextImageFileEndpointRouteBuilderExtensions.cs"] = "inline editor images, no photo record",
        ["PresentationFileEndpointRouteBuilderExtensions.cs"] = "PDF presentations",
        ["SystemEndpointRouteBuilderExtensions.cs"] = "public logo",
    };

    private static readonly string[] NoAccessLogFiles =
    [
        "AgentFileEndpointRouteBuilderExtensions.cs",
        "PublicWantedFileEndpointRouteBuilderExtensions.cs",
        "PublicLeadershipFileEndpointRouteBuilderExtensions.cs",
    ];

    private static DefaultHttpContext NewContext(string? ifNoneMatch = null)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };
        http.Response.Body = new MemoryStream();
        if (ifNoneMatch is not null)
        {
            http.Request.Headers.IfNoneMatch = ifNoneMatch;
        }

        return http;
    }

    private static async Task<DefaultHttpContext> RunAsync(string? ifNoneMatch = null, int? width = null, Stream? stream = null)
    {
        var http = NewContext(ifNoneMatch);
        var result = ProtectedImageResult.Create(http, stream ?? new MemoryStream([1, 2, 3]), "image/png", Name, width);
        await result.ExecuteAsync(http);
        return http;
    }

    [Fact]
    public async Task Sets_private_no_cache_and_etag()
    {
        var http = await RunAsync();

        Assert.Equal(200, http.Response.StatusCode);
        Assert.Equal("private, no-cache", http.Response.Headers.CacheControl.ToString());
        Assert.Equal("nosniff", http.Response.Headers.XContentTypeOptions.ToString());
        Assert.Equal($"\"{Name}\"", http.Response.Headers.ETag.ToString());
    }

    [Fact]
    public async Task Matching_if_none_match_returns_304()
    {
        var http = await RunAsync($"\"{Name}\"");

        Assert.Equal(304, http.Response.StatusCode);
        Assert.Equal(0, http.Response.Body.Length);
        Assert.Equal("private, no-cache", http.Response.Headers.CacheControl.ToString());
    }

    [Fact]
    public async Task Stale_if_none_match_returns_the_file()
    {
        var http = await RunAsync("\"other.png\"");

        Assert.Equal(200, http.Response.StatusCode);
        Assert.Equal(3, http.Response.Body.Length);
    }

    [Fact]
    public async Task Different_width_has_a_different_etag()
    {
        var original = await RunAsync();
        var small = await RunAsync(width: 160);
        var matching = await RunAsync($"\"{Name}-w160\"", 160);
        var crossed = await RunAsync($"\"{Name}\"", 160);

        Assert.Equal($"\"{Name}-w160\"", small.Response.Headers.ETag.ToString());
        Assert.NotEqual(original.Response.Headers.ETag.ToString(), small.Response.Headers.ETag.ToString());
        Assert.Equal(304, matching.Response.StatusCode);
        Assert.Equal(200, crossed.Response.StatusCode);
    }

    [Fact]
    public async Task Never_sets_max_age_or_public()
    {
        var http = await RunAsync($"\"{Name}\"");
        var fresh = await RunAsync();

        foreach (var cacheControl in new[] { http, fresh }.Select(h => h.Response.Headers.CacheControl.ToString()))
        {
            Assert.DoesNotContain("max-age", cacheControl);
            Assert.DoesNotContain("public", cacheControl);
            Assert.DoesNotContain("immutable", cacheControl);
        }
    }

    [Fact]
    public async Task Stream_is_disposed_on_200_and_on_304()
    {
        var served = new TrackingStream();
        await RunAsync(stream: served);
        var notModified = new TrackingStream();
        await RunAsync($"\"{Name}\"", stream: notModified);

        Assert.True(served.Disposed);
        Assert.True(notModified.Disposed);
    }

    [Fact]
    public void Every_photo_endpoint_uses_the_helper()
    {
        var offenders = new List<string>();
        foreach (var file in EndpointFiles())
        {
            var name = Path.GetFileName(file);
            var text = File.ReadAllText(file);
            if (!text.Contains("Results.File(", StringComparison.Ordinal) && !text.Contains("ProtectedImageResult.Create(", StringComparison.Ordinal))
            {
                continue;
            }

            if (ExcludedFiles.ContainsKey(name))
            {
                continue;
            }

            if (text.Contains("Results.File(", StringComparison.Ordinal)
                || !text.Contains("ProtectedImageResult.Create(", StringComparison.Ordinal))
            {
                offenders.Add(name);
            }
        }

        Assert.Empty(offenders);
        Assert.Equal(10, EndpointFiles().Count(f => File.ReadAllText(f).Contains("ProtectedImageResult.Create(", StringComparison.Ordinal)));
    }

    [Fact]
    public void Excluded_files_still_exist_and_serve_files_directly()
    {
        var present = EndpointFiles().Select(Path.GetFileName).ToHashSet();

        Assert.All(ExcludedFiles.Keys, name => Assert.Contains(name, present));
        Assert.All(ExcludedFiles.Keys, name =>
            Assert.Contains("Results.File(", File.ReadAllText(EndpointFiles().Single(f => Path.GetFileName(f) == name))));
    }

    [Fact]
    public void Access_log_call_precedes_the_result()
    {
        foreach (var file in EndpointFiles())
        {
            var name = Path.GetFileName(file);
            var text = File.ReadAllText(file);
            var create = text.IndexOf("ProtectedImageResult.Create(", StringComparison.Ordinal);
            if (create < 0)
            {
                continue;
            }

            var log = text.IndexOf("LogViewAsync(", StringComparison.Ordinal);
            if (NoAccessLogFiles.Contains(name))
            {
                Assert.True(log < 0, $"{name} carries no access log by design");
                continue;
            }

            Assert.True(log >= 0, $"{name} lost its access log call");
            Assert.True(log < create, $"{name} must log the view before building the result");
        }
    }

    private static IEnumerable<string> EndpointFiles([CallerFilePath] string here = "")
        => Directory.GetFiles(
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components")),
            "*EndpointRouteBuilderExtensions.cs",
            SearchOption.AllDirectories);

    private sealed class TrackingStream : MemoryStream
    {
        public bool Disposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }

        public override ValueTask DisposeAsync()
        {
            Disposed = true;
            return base.DisposeAsync();
        }
    }
}

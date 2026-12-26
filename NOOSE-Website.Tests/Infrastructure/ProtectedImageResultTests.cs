using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Protected images revalidate on every request and never get a lifetime.</summary>
public sealed class ProtectedImageResultTests
{
    private const string Name = "3f2b8c1e-aaaa-bbbb-cccc-0123456789ab.png";

    private static readonly Dictionary<string, (int Count, string Reason)> ExcludedFiles = new()
    {
        ["LibraryFileEndpointRouteBuilderExtensions.cs"] = (2, "documents, not images"),
        ["SourcesFileEndpointRouteBuilderExtensions.cs"] = (2, "documents, not images"),
        ["TicketFileEndpointRouteBuilderExtensions.cs"] = (2, "attachments of any type"),
        ["TipFileEndpointRouteBuilderExtensions.cs"] = (2, "attachments of any type"),
        ["RecruitingFileEndpointRouteBuilderExtensions.cs"] = (2, "application attachments"),
        ["StatisticsExportEndpointRouteBuilderExtensions.cs"] = (6, "CSV export"),
        ["TextImageFileEndpointRouteBuilderExtensions.cs"] = (1, "inline editor images, no photo record"),
        ["PresentationFileEndpointRouteBuilderExtensions.cs"] = (1, "PDF presentations"),
        ["SystemEndpointRouteBuilderExtensions.cs"] = (1, "public logo"),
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
        var result = ProtectedImageResult.Create(stream ?? new MemoryStream([1, 2, 3]), "image/png", Name, width);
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
    public void Created_result_leaves_the_response_untouched_until_executed()
    {
        var http = NewContext();
        ProtectedImageResult.Create(new MemoryStream([1, 2, 3]), "image/png", Name);

        Assert.Empty(http.Response.Headers.CacheControl.ToString());
        Assert.Empty(http.Response.Headers.XContentTypeOptions.ToString());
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
            if (!text.Contains("Results.File(", StringComparison.Ordinal) && !text.Contains("ProtectedImageResult.CreateAsync(", StringComparison.Ordinal))
            {
                continue;
            }

            if (ExcludedFiles.TryGetValue(name, out var excluded))
            {
                if (Count(text, "Results.File(") != excluded.Count || text.Contains("ProtectedImageResult.", StringComparison.Ordinal))
                {
                    offenders.Add(name);
                }

                continue;
            }

            if (text.Contains("Results.File(", StringComparison.Ordinal)
                || !text.Contains("ProtectedImageResult.CreateAsync(", StringComparison.Ordinal))
            {
                offenders.Add(name);
            }
        }

        Assert.Empty(offenders);
        Assert.Equal(11, EndpointFiles().Count(f => File.ReadAllText(f).Contains("ProtectedImageResult.CreateAsync(", StringComparison.Ordinal)));
    }

    [Fact]
    public void Variant_is_resolved_after_the_check_the_open_and_the_log()
    {
        foreach (var file in EndpointFiles())
        {
            var name = Path.GetFileName(file);
            var text = File.ReadAllText(file);
            var create = text.IndexOf("ProtectedImageResult.CreateAsync(", StringComparison.Ordinal);
            if (create < 0)
            {
                continue;
            }

            Assert.True(text.IndexOf("OpenRead(", StringComparison.Ordinal) < create, $"{name} must open the original before the result");
            Assert.DoesNotContain("variants.GetAsync(", text);
            Assert.DoesNotContain("ImageVariants.Parse", text);
            Assert.DoesNotContain("Query[\"w\"]", text);
            Assert.Equal(1, text.Split("ProtectedImageResult.CreateAsync(").Length - 1);
        }
    }

    private sealed class FakeVariants(string? path) : IImageVariantService
    {
        public List<int> Widths { get; } = [];

        public Task<ImageVariant?> GetAsync(string kind, string fileNameSaved, Func<Stream> openOriginal, string contentType, int width, CancellationToken cancellationToken = default)
        {
            Widths.Add(width);
            return Task.FromResult(path is null ? null : new ImageVariant(path, "image/webp"));
        }

        public Task DeleteVariants(string kind, string fileNameSaved) => Task.CompletedTask;
    }

    private static async Task<DefaultHttpContext> RunVariantAsync(string? w, FakeVariants variants)
    {
        var http = NewContext();
        if (w is not null)
        {
            http.Request.QueryString = new QueryString($"?w={w}");
        }

        var result = await ProtectedImageResult.CreateAsync(
            http, new MemoryStream([1, 2, 3]), "image/png", Name, variants, "fraktionen", () => new MemoryStream(), CancellationToken.None);
        await result.ExecuteAsync(http);
        return http;
    }

    [Fact]
    public async Task Known_width_serves_the_variant_with_its_own_etag()
    {
        var file = Path.GetTempFileName();
        await File.WriteAllBytesAsync(file, [9, 9]);
        try
        {
            var variants = new FakeVariants(file);
            var http = await RunVariantAsync("128", variants);

            Assert.Equal([128], variants.Widths);
            Assert.Equal("image/webp", http.Response.ContentType);
            Assert.Equal($"\"{Name}-w128\"", http.Response.Headers.ETag.ToString());
            Assert.Equal("private, no-cache", http.Response.Headers.CacheControl.ToString());
            Assert.Equal(2, http.Response.Body.Length);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Theory]
    [InlineData("999")]
    [InlineData("abc")]
    [InlineData(null)]
    public async Task Unknown_width_serves_the_original_and_never_asks_the_service(string? w)
    {
        var variants = new FakeVariants("unused");
        var http = await RunVariantAsync(w, variants);

        Assert.Empty(variants.Widths);
        Assert.Equal("image/png", http.Response.ContentType);
        Assert.Equal($"\"{Name}\"", http.Response.Headers.ETag.ToString());
        Assert.Equal(3, http.Response.Body.Length);
    }

    [Fact]
    public async Task Missing_variant_falls_back_to_the_original_etag()
    {
        var variants = new FakeVariants(null);
        var http = await RunVariantAsync("128", variants);

        Assert.Equal([128], variants.Widths);
        Assert.Equal($"\"{Name}\"", http.Response.Headers.ETag.ToString());
        Assert.Equal(3, http.Response.Body.Length);
    }

    [Fact]
    public async Task Vanished_variant_file_falls_back_to_the_original()
    {
        var variants = new FakeVariants(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".webp"));
        var http = await RunVariantAsync("384", variants);

        Assert.Equal($"\"{Name}\"", http.Response.Headers.ETag.ToString());
        Assert.Equal(3, http.Response.Body.Length);
    }

    [Fact]
    public async Task Unreadable_variant_file_falls_back_to_the_original_with_a_warning()
    {
        var provider = new WarningProvider();
        var http = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging(b => b.AddProvider(provider)).BuildServiceProvider(),
        };
        http.Response.Body = new MemoryStream();
        http.Request.QueryString = new QueryString("?w=128");
        var variants = new FakeVariants(Path.GetTempPath());

        var result = await ProtectedImageResult.CreateAsync(
            http, new MemoryStream([1, 2, 3]), "image/png", Name, variants, "fraktionen", () => new MemoryStream(), CancellationToken.None);
        await result.ExecuteAsync(http);

        Assert.Equal(200, http.Response.StatusCode);
        Assert.Equal($"\"{Name}\"", http.Response.Headers.ETag.ToString());
        Assert.Equal(3, http.Response.Body.Length);
        Assert.Equal(1, provider.Warnings);
    }

    private sealed class WarningProvider : ILoggerProvider
    {
        public int Warnings;

        public ILogger CreateLogger(string categoryName) => new Sink(this);

        public void Dispose()
        {
        }

        private sealed class Sink(WarningProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (logLevel == LogLevel.Warning)
                {
                    Interlocked.Increment(ref owner.Warnings);
                }
            }
        }
    }

    [Fact]
    public void Excluded_files_still_exist_and_serve_files_directly()
    {
        var present = EndpointFiles().Select(Path.GetFileName).ToHashSet();

        Assert.All(ExcludedFiles.Keys, name => Assert.Contains(name, present));
        Assert.All(ExcludedFiles.Values, v => Assert.False(string.IsNullOrWhiteSpace(v.Reason)));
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
            var creates = Positions(text, "ProtectedImageResult.CreateAsync(");
            if (creates.Count == 0)
            {
                continue;
            }

            var logs = Positions(text, "LogViewAsync(");
            if (NoAccessLogFiles.Contains(name))
            {
                Assert.Empty(logs);
                continue;
            }

            for (var i = 0; i < creates.Count; i++)
            {
                var from = i == 0 ? 0 : creates[i - 1];
                var own = logs.Count(l => l > from && l < creates[i]);
                Assert.True(own == 1, $"{name} must log the view exactly once before building result {i + 1}");
            }
        }
    }

    private static List<int> Positions(string text, string needle)
    {
        var found = new List<int>();
        for (var at = text.IndexOf(needle, StringComparison.Ordinal); at >= 0; at = text.IndexOf(needle, at + needle.Length, StringComparison.Ordinal))
        {
            found.Add(at);
        }

        return found;
    }

    private static int Count(string text, string needle) => Positions(text, needle).Count;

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

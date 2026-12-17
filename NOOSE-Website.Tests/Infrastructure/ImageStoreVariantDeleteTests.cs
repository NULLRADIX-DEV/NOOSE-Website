using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services.Images;
using NSubstitute;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Every photo store drops its previews with the original.</summary>
public sealed class ImageStoreVariantDeleteTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "noose-store-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* best effort */ }
    }

    private static IEnumerable<Type> Stores()
        => typeof(FileStorageService).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false }
                && t.GetConstructors().Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(IImageVariantService))
                    && c.GetParameters().Any(p => p.ParameterType == typeof(IImagePreviewQueue))));

    private object Build(Type store, IImageVariantService variants, IImagePreviewQueue? queue = null)
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.ContentRootPath.Returns(_root);
        env.WebRootPath.Returns(_root);
        var options = Options.Create(new FileUploadOptions());
        var ctor = store.GetConstructors().Single();
        var args = ctor.GetParameters().Select(p => p.ParameterType switch
        {
            var t when t == typeof(IWebHostEnvironment) => env,
            var t when t == typeof(IOptions<FileUploadOptions>) => options,
            var t when t == typeof(IImageVariantService) => (object)variants,
            var t when t == typeof(IImagePreviewQueue) => (object?)queue,
            var t => throw new InvalidOperationException($"{store.Name} needs {t.Name}"),
        }).ToArray();
        return ctor.Invoke(args);
    }

    [Fact]
    public void Every_store_with_previews_is_found()
    {
        Assert.Equal(typeof(ImageKinds).GetFields().Length, Stores().Count());
    }

    [Fact]
    public void Every_store_takes_the_preview_queue_last()
    {
        foreach (var store in Stores())
        {
            var last = store.GetConstructors().Single().GetParameters().Last();
            Assert.Equal(typeof(IImagePreviewQueue), last.ParameterType);
            Assert.True(last.IsOptional, store.Name);
        }
    }

    [Fact]
    public async Task Save_queues_the_kind_the_delete_uses()
    {
        foreach (var store in Stores().Where(t => !t.IsAbstract))
        {
            var variants = Substitute.For<IImageVariantService>();
            var queue = Substitute.For<IImagePreviewQueue>();
            var instance = Build(store, variants, queue);
            var png = new byte[] { 1, 2, 3 };

            var name = await (Task<string>)store.GetMethod("SaveAsync")!.Invoke(instance, [new MemoryStream(png), "image/png", CancellationToken.None])!;
            store.GetMethod("Delete", [typeof(string)])!.Invoke(instance, [name]);

            var queued = (ImagePreviewJob)Assert.Single(queue.ReceivedCalls()).GetArguments()[0]!;
            var deleted = (string)Assert.Single(variants.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(IImageVariantService.DeleteVariants)).GetArguments()[0]!;
            Assert.Equal(deleted, queued.Kind);
            Assert.Equal(name, queued.FileName);
        }
    }

    [Fact]
    public void Delete_drops_the_previews_in_a_kind_of_its_own()
    {
        var kinds = new Dictionary<string, string>();
        foreach (var store in Stores())
        {
            var variants = Substitute.For<IImageVariantService>();
            var instance = Build(store, variants);

            store.GetMethod("Delete", [typeof(string)])!.Invoke(instance, ["gone.png"]);

            var call = Assert.Single(variants.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(IImageVariantService.DeleteVariants));
            var kind = (string)call.GetArguments()[0]!;
            Assert.Equal("gone.png", call.GetArguments()[1]);
            Assert.True(kinds.TryAdd(kind, store.Name), $"{store.Name} shares the preview folder {kind} with {kinds.GetValueOrDefault(kind)}");
        }
    }
}

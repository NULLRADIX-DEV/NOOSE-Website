using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services.Images;
using NSubstitute;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Every photo store drops its previews with the original, each in a folder of its own.</summary>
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
                && t.GetConstructors().Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(IImageVariantService))));

    private object Build(Type store, IImageVariantService variants)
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

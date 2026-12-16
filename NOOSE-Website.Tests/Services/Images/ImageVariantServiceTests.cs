using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Services.Images;
using SkiaSharp;

namespace NOOSE_Website.Tests.Services.Images;

/// <summary>A preview falls back to the original when it cannot be made.</summary>
public sealed class ImageVariantServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "noose-variant-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* best effort */ }
    }

    private ImageVariantService Service() => new(_root, NullLogger<ImageVariantService>.Instance);

    private static byte[] Image(int width, int height, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(new SKColor(200, 30, 30));
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(format, 90).ToArray();
    }

    private sealed class Opens(byte[] bytes)
    {
        public int Count;

        public Stream Open()
        {
            Interlocked.Increment(ref Count);
            return new MemoryStream(bytes);
        }
    }

    [Fact]
    public void Unknown_width_is_ignored()
    {
        Assert.Null(ImageVariants.Parse("999"));
        Assert.Null(ImageVariants.Parse("abc"));
        Assert.Null(ImageVariants.Parse(null));
        Assert.Null(ImageVariants.Parse(""));
        Assert.Null(ImageVariants.Parse("-128"));
        Assert.Null(ImageVariants.Parse("128,384"));
        Assert.Equal(128, ImageVariants.Parse("128"));
        Assert.Equal(384, ImageVariants.Parse("384"));
    }

    [Fact]
    public void Url_appends_w()
    {
        Assert.Equal("/dateien/x/foto/a?w=128", ImageVariants.Url("/dateien/x/foto/a", 128));
        Assert.Equal("/dateien/x/foto/a?inline=true&w=384", ImageVariants.Url("/dateien/x/foto/a?inline=true", 384));
    }

    [Fact]
    public async Task Creates_a_smaller_file_once()
    {
        var original = new Opens(Image(3000, 2000));
        var service = Service();

        var first = await service.GetAsync("fraktionen", "abc.png", original.Open, "image/png", 128);
        var second = await service.GetAsync("fraktionen", "abc.png", original.Open, "image/png", 128);

        Assert.NotNull(first);
        Assert.Equal("image/webp", first.ContentType);
        Assert.Equal(first.Path, second!.Path);
        Assert.Equal(1, original.Count);
        Assert.StartsWith(Path.Combine(_root, "fraktionen", "128"), first.Path);
        Assert.EndsWith("abc.png.webp", first.Path);
        using var decoded = SKBitmap.Decode(first.Path);
        Assert.Equal(192, decoded.Width);
        Assert.Equal(128, decoded.Height);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(first.Path)!, "*.tmp"));
    }

    [Theory]
    [InlineData(3000, 2000, 128, 192, 128)]
    [InlineData(2000, 3000, 128, 128, 192)]
    [InlineData(2000, 400, 128, 640, 128)]
    [InlineData(4000, 200, 128, 1024, 51)]
    [InlineData(4000, 3000, 384, 512, 384)]
    public void Fit_covers_the_width_with_the_short_side(int width, int height, int target, int fitWidth, int fitHeight)
    {
        Assert.Equal((fitWidth, fitHeight), ImageVariants.Fit(width, height, target));
    }

    [Theory]
    [InlineData(100, 80, 128)]
    [InlineData(500, 128, 128)]
    [InlineData(0, 100, 128)]
    public void Fit_refuses_what_would_not_shrink(int width, int height, int target)
    {
        Assert.Null(ImageVariants.Fit(width, height, target));
    }

    [Fact]
    public async Task Panorama_keeps_a_sharp_short_side()
    {
        var original = new Opens(Image(2000, 400));

        var variant = await Service().GetAsync("personen", "pano.png", original.Open, "image/png", 128);

        Assert.NotNull(variant);
        using var decoded = SKBitmap.Decode(variant.Path);
        Assert.Equal(640, decoded.Width);
        Assert.Equal(128, decoded.Height);
    }

    [Fact]
    public async Task Large_jpeg_decodes_scaled_to_the_right_size()
    {
        var original = new Opens(Image(4000, 3000, SKEncodedImageFormat.Jpeg));

        var variant = await Service().GetAsync("asservate", "big.jpg", original.Open, "image/jpeg", 128);

        Assert.NotNull(variant);
        using var decoded = SKBitmap.Decode(variant.Path);
        Assert.Equal(171, decoded.Width);
        Assert.Equal(128, decoded.Height);
    }

    [Theory]
    [InlineData(4032, 3024, 512, 384, 1008, 756)]
    [InlineData(3840, 2160, 683, 384, 960, 540)]
    [InlineData(4000, 3000, 171, 128, 500, 375)]
    public void Jpeg_decodes_at_the_smallest_covering_eighth(int width, int height, int targetWidth, int targetHeight, int decodeWidth, int decodeHeight)
    {
        using var codec = SKCodec.Create(new MemoryStream(Image(width, height, SKEncodedImageFormat.Jpeg)));

        var size = ImageVariantService.DecodeSize(codec, new SKSizeI(targetWidth, targetHeight));

        Assert.Equal(new SKSizeI(decodeWidth, decodeHeight), size);
    }

    [Fact]
    public void Png_decodes_in_full()
    {
        using var codec = SKCodec.Create(new MemoryStream(Image(2000, 1000)));

        Assert.Equal(new SKSizeI(2000, 1000), ImageVariantService.DecodeSize(codec, new SKSizeI(256, 128)));
    }

    [Fact]
    public async Task Never_upscales_a_small_original()
    {
        var original = new Opens(Image(100, 80));

        Assert.Null(await Service().GetAsync("parteien", "small.png", original.Open, "image/png", 128));
        Assert.False(Directory.Exists(Path.Combine(_root, "parteien", "128")));
    }

    [Fact]
    public async Task Concurrent_calls_make_one_file()
    {
        var original = new Opens(Image(3000, 2000));
        var service = Service();

        var results = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() => service.GetAsync("personen", "race.png", original.Open, "image/png", 384)))).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.All(results, r => Assert.NotNull(r));
        Assert.Single(results.Select(r => r!.Path).Distinct());
        Assert.Equal(1, original.Count);
        var files = Directory.GetFiles(Path.GetDirectoryName(results[0]!.Path)!);
        Assert.Single(files);
        using var decoded = SKBitmap.Decode(files[0]);
        Assert.Equal(384, decoded.Height);
    }

    [Fact]
    public async Task Corrupt_image_falls_back_to_original()
    {
        var garbage = new Opens(new byte[2048]);

        Assert.Null(await Service().GetAsync("fraktionen", "bad.png", garbage.Open, "image/png", 128));
        Assert.False(Directory.Exists(Path.Combine(_root, "fraktionen", "128")));
    }

    [Fact]
    public async Task Missing_original_falls_back_to_original()
    {
        Stream Gone() => throw new FileNotFoundException();

        Assert.Null(await Service().GetAsync("fraktionen", "gone.png", Gone, "image/png", 128));
    }

    [Fact]
    public async Task Huge_image_is_refused()
    {
        var huge = new Opens(Image(8000, 5200));

        Assert.Null(await Service().GetAsync("fraktionen", "huge.png", huge.Open, "image/png", 128));
        Assert.False(Directory.Exists(Path.Combine(_root, "fraktionen", "128")));
    }

    [Fact]
    public async Task Gif_stays_original()
    {
        var gif = new Opens("GIF89a"u8.ToArray());

        Assert.Null(await Service().GetAsync("fraktionen", "anim.gif", gif.Open, "image/gif", 128));
        Assert.Equal(0, gif.Count);
    }

    [Theory]
    [InlineData("../evil", "a.png")]
    [InlineData("fraktionen", "../a.png")]
    [InlineData("fraktionen", "a/b.png")]
    [InlineData("fraktionen", "a\\b.png")]
    [InlineData("fraktionen", ".hidden.png")]
    [InlineData("", "a.png")]
    public async Task Unsafe_names_never_touch_the_disk(string kind, string file)
    {
        var original = new Opens(Image(3000, 2000));

        Assert.Null(await Service().GetAsync(kind, file, original.Open, "image/png", 128));
        Assert.Equal(0, original.Count);
        Assert.False(Directory.Exists(_root));
    }

    [Fact]
    public async Task Unsupported_width_is_not_created()
    {
        var original = new Opens(Image(3000, 2000));

        Assert.Null(await Service().GetAsync("fraktionen", "a.png", original.Open, "image/png", 200));
        Assert.Equal(0, original.Count);
    }

    [Fact]
    public async Task Delete_removes_variants()
    {
        var original = new Opens(Image(3000, 2000));
        var service = Service();
        var thumb = await service.GetAsync("fraktionen", "del.png", original.Open, "image/png", 128);
        var medium = await service.GetAsync("fraktionen", "del.png", original.Open, "image/png", 384);
        var other = await service.GetAsync("fraktionen", "keep.png", original.Open, "image/png", 128);

        await service.DeleteVariants("fraktionen", "del.png");

        Assert.False(File.Exists(thumb!.Path));
        Assert.False(File.Exists(medium!.Path));
        Assert.True(File.Exists(other!.Path));
    }

    [Fact]
    public async Task Delete_without_variants_is_quiet()
    {
        await Service().DeleteVariants("fraktionen", "none.png");
        await Service().DeleteVariants("../x", "none.png");
    }

    private sealed class CountingLogger : ILogger<ImageVariantService>
    {
        public int Warnings;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Interlocked.Increment(ref Warnings);
            }
        }
    }

    [Theory]
    [InlineData("corrupt")]
    [InlineData("small")]
    [InlineData("huge")]
    public async Task Refused_image_is_remembered_and_logged_once(string kind)
    {
        var bytes = kind switch
        {
            "corrupt" => new byte[2048],
            "small" => Image(100, 80),
            _ => Image(8000, 5200),
        };
        var original = new Opens(bytes);
        var logger = new CountingLogger();
        var service = new ImageVariantService(_root, logger);

        for (var i = 0; i < 3; i++)
        {
            Assert.Null(await service.GetAsync("fahndung", "x.png", original.Open, "image/png", 128));
        }

        Assert.Equal(1, original.Count);
        Assert.True(logger.Warnings <= 1);
        Assert.Equal(kind == "small" ? 0 : 1, logger.Warnings);

        await service.DeleteVariants("fahndung", "x.png");
        await service.GetAsync("fahndung", "x.png", original.Open, "image/png", 128);
        Assert.Equal(2, original.Count);
    }

    [Fact]
    public async Task Unreadable_original_is_not_remembered()
    {
        var calls = 0;
        Stream Gone()
        {
            calls++;
            throw new FileNotFoundException();
        }

        var service = Service();
        await service.GetAsync("fahndung", "y.png", Gone, "image/png", 128);
        await service.GetAsync("fahndung", "y.png", Gone, "image/png", 128);

        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Delete_waits_for_a_running_preview()
    {
        var bytes = Image(3000, 2000);
        var entered = new SemaphoreSlim(0);
        var release = new SemaphoreSlim(0);
        Stream Open()
        {
            entered.Release();
            release.Wait(TimeSpan.FromSeconds(10));
            return new MemoryStream(bytes);
        }

        var service = Service();
        var get = Task.Run(() => service.GetAsync("fraktionen", "race.png", Open, "image/png", 128));
        Assert.True(await entered.WaitAsync(TimeSpan.FromSeconds(10)));

        var delete = service.DeleteVariants("fraktionen", "race.png");
        await Task.Delay(300);
        Assert.False(delete.IsCompleted);

        release.Release();
        await Task.WhenAll(get, delete).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.False(File.Exists(Path.Combine(_root, "fraktionen", "128", "race.png.webp")));
    }

    [Theory]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(IOException))]
    public async Task Failed_write_is_not_remembered(Type failure)
    {
        var original = new Opens(Image(3000, 2000));
        var saves = 0;
        void Save(string path, SKData data)
        {
            saves++;
            throw (Exception)Activator.CreateInstance(failure)!;
        }

        var service = new ImageVariantService(_root, NullLogger<ImageVariantService>.Instance, Save);

        Assert.Null(await service.GetAsync("fraktionen", "ro.png", original.Open, "image/png", 128));
        Assert.Null(await service.GetAsync("fraktionen", "ro.png", original.Open, "image/png", 128));

        Assert.Equal(2, saves);
        Assert.Equal(2, original.Count);
    }

    [Fact]
    public async Task Wide_gamut_original_is_converted_to_srgb()
    {
        var p3 = SKColorSpace.CreateRgb(SKColorSpaceTransferFn.Srgb, SKColorSpaceXyz.DisplayP3);
        byte[] png;
        using (var bitmap = new SKBitmap(new SKImageInfo(600, 400, SKColorType.Bgra8888, SKAlphaType.Premul, p3)))
        {
            var raw = new byte[600 * 400 * 4];
            for (var i = 0; i < raw.Length; i += 4)
            {
                (raw[i], raw[i + 1], raw[i + 2], raw[i + 3]) = (90, 90, 200, 255);
            }

            System.Runtime.InteropServices.Marshal.Copy(raw, 0, bitmap.GetPixels(), raw.Length);
            using var image = SKImage.FromBitmap(bitmap);
            png = image.Encode(SKEncodedImageFormat.Png, 100).ToArray();
        }

        using var probe = SKCodec.Create(new MemoryStream(png));
        Assert.NotNull(probe.Info.ColorSpace);
        Assert.False(probe.Info.ColorSpace!.IsSrgb);
        using var expectedBitmap = SKBitmap.Decode(png, new SKImageInfo(600, 400, SKColorType.Bgra8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb()));
        var expected = expectedBitmap.GetPixel(10, 10);

        var original = new Opens(png);
        var variant = await Service().GetAsync("personen", "p3.png", original.Open, "image/png", 128);

        Assert.NotNull(variant);
        using var decoded = SKBitmap.Decode(variant.Path);
        var actual = decoded.GetPixel(10, 10);
        Assert.NotEqual(200, expected.Red);
        Assert.InRange(actual.Red, expected.Red - 6, expected.Red + 6);
        Assert.InRange(actual.Green, expected.Green - 6, expected.Green + 6);
        Assert.InRange(actual.Blue, expected.Blue - 6, expected.Blue + 6);
    }

    [Fact]
    public async Task Exif_rotation_is_applied()
    {
        var rotated = new Opens(WithOrientation(Image(1000, 400, SKEncodedImageFormat.Jpeg), 6));

        var variant = await Service().GetAsync("personen", "rot.jpg", rotated.Open, "image/jpeg", 128);

        Assert.NotNull(variant);
        using var decoded = SKBitmap.Decode(variant.Path);
        Assert.Equal(128, decoded.Width);
        Assert.Equal(320, decoded.Height);
    }

    private static byte[] WithOrientation(byte[] jpeg, byte orientation)
    {
        byte[] exif =
        [
            0xFF, 0xE1, 0x00, 0x22,
            0x45, 0x78, 0x69, 0x66, 0x00, 0x00,
            0x4D, 0x4D, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08,
            0x00, 0x01,
            0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, 0x00, orientation, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,
        ];
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }
}

using System.Runtime.InteropServices;
using System.Text;
using NOOSE_Website.Services.Images;
using SkiaSharp;

namespace NOOSE_Website.Tests.Services.Images;

/// <summary>A screenshot goes out clean, upright and no larger than the model reads.</summary>
public sealed class ScanImageTests
{
    private static byte[] Png(SKBitmap bitmap)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    [Theory]
    [InlineData(800, 600, 800, 600)]
    [InlineData(2576, 1449, 2576, 1449)]
    [InlineData(4000, 1000, 2576, 644)]
    [InlineData(1000, 4000, 644, 2576)]
    public async Task Prepare_ShrinksOnlyWhatIsTooLarge(int width, int height, int expectedWidth, int expectedHeight)
    {
        var picture = await ScanImage.PrepareAsync(new MemoryStream(TestImages.Jpeg(width, height)));

        using var sent = SKBitmap.Decode(picture.Bytes);
        Assert.Equal("image/png", picture.ContentType);
        Assert.Equal((expectedWidth, expectedHeight), (sent.Width, sent.Height));
    }

    [Fact]
    public async Task Prepare_TurnsThePictureUpright_AndDropsTheMetadata()
    {
        var rotated = TestImages.WithOrientation(TestImages.Jpeg(400, 200), 6);

        var picture = await ScanImage.PrepareAsync(new MemoryStream(rotated));

        using var sent = SKBitmap.Decode(picture.Bytes);
        Assert.Equal((200, 400), (sent.Width, sent.Height));
        Assert.DoesNotContain("exif", Encoding.Latin1.GetString(picture.Bytes), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Prepare_SendsAJpeg_WhenTheLosslessCopyIsTooHeavy()
    {
        const int width = 2000, height = 1500;
        var noise = new byte[width * height * 4];
        new Random(1).NextBytes(noise);
        for (var i = 3; i < noise.Length; i += 4)
        {
            noise[i] = 255;
        }
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        Marshal.Copy(noise, 0, bitmap.GetPixels(), noise.Length);

        var picture = await ScanImage.PrepareAsync(new MemoryStream(Png(bitmap)));

        Assert.Equal("image/jpeg", picture.ContentType);
        Assert.InRange(picture.Bytes.Length, 1, 7_000_000);
    }

    [Theory]
    [InlineData(2576, 1449, 256, 144)]
    [InlineData(100, 80, 100, 80)]
    public async Task Preview_IsASmallCopyOfAFewKilobytes(int width, int height, int expectedWidth, int expectedHeight)
    {
        const string head = "data:image/webp;base64,";

        var preview = await ScanImage.PreviewAsync(new MemoryStream(TestImages.Jpeg(width, height)));

        Assert.StartsWith(head, preview);
        Assert.InRange(preview.Length, head.Length + 1, 40_000);
        using var shown = SKBitmap.Decode(Convert.FromBase64String(preview[head.Length..]));
        Assert.Equal((expectedWidth, expectedHeight), (shown.Width, shown.Height));
    }

    [Fact]
    public async Task Large_IsReadableButCapped()
    {
        const string head = "data:image/webp;base64,";

        var large = await ScanImage.LargeAsync(new MemoryStream(TestImages.Jpeg(3200, 1800)));

        Assert.StartsWith(head, large);
        using var shown = SKBitmap.Decode(Convert.FromBase64String(large[head.Length..]));
        Assert.Equal((1600, 900), (shown.Width, shown.Height));
    }

    [Fact]
    public async Task Preview_RefusesWhatCannotBeRead()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ScanImage.PreviewAsync(new MemoryStream("kein Bild"u8.ToArray())));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => ScanImage.PreviewAsync(new MemoryStream(TestImages.AnimatedGif())));

        Assert.Equal("Animierte Bilder lassen sich nicht auslesen.", error.Message);
    }

    [Fact]
    public async Task Prepare_RefusesAnimations_InNeutralWords()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => ScanImage.PrepareAsync(new MemoryStream(TestImages.AnimatedGif())));

        Assert.Equal("Animierte Bilder lassen sich nicht auslesen.", error.Message);
    }

    [Fact]
    public async Task Prepare_RefusesMoreThanFortyMillionPixels()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(8000, 5001, SKColorType.Gray8, SKAlphaType.Opaque));
        bitmap.Erase(SKColors.White);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => ScanImage.PrepareAsync(new MemoryStream(Png(bitmap))));

        Assert.Contains("zu viele Bildpunkte", error.Message);
    }

    [Fact]
    public async Task Prepare_RefusesAnythingElse()
        => await Assert.ThrowsAsync<InvalidOperationException>(
            () => ScanImage.PrepareAsync(new MemoryStream("kein Bild"u8.ToArray())));
}

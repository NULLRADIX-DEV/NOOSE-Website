using System.Runtime.CompilerServices;
using NOOSE_Website.Services.Images;
using SkiaSharp;

namespace NOOSE_Website.Tests.Services.Images;

/// <summary>A cut-out picture turns into a small mask of light; anything else has no shape.</summary>
public sealed class ImageShapeTests
{
    /// <summary>A drawing on transparent ground.</summary>
    internal static byte[] Drawn(int width, int height, Action<SKCanvas> draw, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Transparent);
        draw(surface.Canvas);
        using var image = surface.Snapshot();
        using var data = image.Encode(format, 100);
        return data.ToArray();
    }

    internal static byte[] Disc(int size = 200, byte tone = 120)
        => Drawn(size, size, c =>
        {
            using var paint = new SKPaint { Color = new SKColor(tone, tone, tone) };
            c.DrawCircle(size / 2f, size / 2f, size * 0.35f, paint);
        });

    private static ImageShape? Of(byte[] picture)
    {
        using var stream = new MemoryStream(picture);
        return ImageShape.From(stream);
    }

    private static byte At(ImageShape shape, double x, double y)
        => shape.Light[(int)(y * (shape.Height - 1)) * shape.Width + (int)(x * (shape.Width - 1))];

    [Fact]
    public void A_cut_out_thing_fills_its_mask_and_the_ground_stays_empty()
    {
        var shape = Of(Disc())!;

        // the empty border of the picture is cut away
        Assert.InRange(shape.Width, 50, 52);
        Assert.InRange(shape.Height, 50, 52);
        Assert.Equal(shape.Width * shape.Height, shape.Light.Length);
        Assert.NotEqual(0, At(shape, 0.5, 0.5));
        Assert.Equal(0, At(shape, 0, 0));
        Assert.Equal(0, At(shape, 1, 1));
        Assert.All(shape.Light, v => Assert.InRange(v, 0, ImageShape.Steps));
    }

    [Fact]
    public void Light_and_dark_of_a_nearly_black_thing_are_told_apart()
    {
        var shape = Of(Drawn(200, 200, c =>
        {
            using var dark = new SKPaint { Color = new SKColor(5, 5, 5) };
            using var less = new SKPaint { Color = new SKColor(95, 95, 95) };
            c.DrawRect(40, 40, 60, 120, dark);
            c.DrawRect(100, 40, 60, 120, less);
        }))!;

        Assert.Equal(1, At(shape, 0.2, 0.5));
        Assert.Equal(ImageShape.Steps, At(shape, 0.8, 0.5));
    }

    [Fact]
    public void A_thing_of_one_tone_stays_even()
    {
        var shape = Of(Disc())!;

        Assert.Single(shape.Light.Where(v => v > 0).Distinct());
    }

    [Theory]
    [InlineData(256, 40)]
    [InlineData(40, 256)]
    [InlineData(1000, 30)]
    public void A_long_thing_gets_its_places_along_its_length(int width, int height)
    {
        var shape = Of(Drawn(width, height, c =>
        {
            using var paint = new SKPaint { Color = SKColors.Gray };
            c.DrawRect(width * 0.02f, height * 0.1f, width * 0.96f, height * 0.8f, paint);
        }))!;

        Assert.Equal(width > height, shape.Width > shape.Height);
        Assert.InRange(Math.Max(shape.Width, shape.Height), ImageShape.Longest - 2, ImageShape.Longest);
        Assert.True(shape.Width * shape.Height <= ImageShape.MostPlaces);
    }

    [Fact]
    public void A_small_picture_is_never_enlarged()
    {
        var shape = Of(Drawn(16, 16, c =>
        {
            using var paint = new SKPaint { Color = SKColors.White };
            c.DrawRect(3, 4, 10, 6, paint);
        }))!;

        Assert.Equal((10, 6), (shape.Width, shape.Height));
    }

    [Fact]
    public void A_picture_with_its_own_ground_has_no_shape()
    {
        Assert.Null(Of(Drawn(128, 128, c => c.Clear(SKColors.SteelBlue))));
        Assert.Null(Of(Drawn(128, 128, c => c.Clear(SKColors.SteelBlue), SKEncodedImageFormat.Jpeg)));
    }

    [Fact]
    public void An_empty_a_tiny_and_a_broken_picture_have_no_shape()
    {
        Assert.Null(Of(Drawn(64, 64, _ => { })));
        Assert.Null(Of(Drawn(4, 4, c => { using var paint = new SKPaint { Color = SKColors.White }; c.DrawRect(1, 1, 2, 2, paint); })));
        Assert.Null(Of([1, 2, 3, 4]));
        Assert.Null(Of([]));
        Assert.Null(Of(Disc()[..200]));
    }

    [Fact]
    public void The_script_counts_the_same_steps()
        => Assert.Contains($"export const STEPS = {ImageShape.Steps};", File.ReadAllText(Script()), StringComparison.Ordinal);

    private static string Script([CallerFilePath] string here = "")
        => Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", "NOOSE-Website", "wwwroot", "nr", "kammer-formen.js");
}

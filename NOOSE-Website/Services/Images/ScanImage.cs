using NOOSE_Website.Models.Llm;
using SkiaSharp;

namespace NOOSE_Website.Services.Images;

/// <summary>Prepares a screenshot for reading: no metadata, no more pixels than the model takes.</summary>
public static class ScanImage
{
    /// <summary>Longest side the model reads without shrinking the picture itself.</summary>
    public const int MaxLongSide = 2576;

    /// <summary>Largest lossless picture sent; base64 adds a third and the API stops at 10 MB.</summary>
    private const int MaxPngBytes = 7_000_000;

    private const int JpegQuality = 92;

    /// <summary>Clean copy ready to send; throws a readable refusal otherwise.</summary>
    public static async Task<LlmImage> PrepareAsync(Stream content, CancellationToken cancellationToken = default)
    {
        var (picture, _) = await OutgoingImage.DecodeAsync(content,
            "Animierte Bilder lassen sich nicht auslesen.", cancellationToken);
        using var upright = picture;
        using var small = Shrink(upright);
        using var image = SKImage.FromBitmap(small ?? upright);

        var png = Encode(image, SKEncodedImageFormat.Png, 100);
        return png.Length <= MaxPngBytes
            ? new LlmImage(png, "image/png")
            : new LlmImage(Encode(image, SKEncodedImageFormat.Jpeg, JpegQuality), "image/jpeg");
    }

    /// <summary>Smaller copy, or null when the picture already fits.</summary>
    private static SKBitmap? Shrink(SKBitmap picture)
    {
        var longSide = Math.Max(picture.Width, picture.Height);
        if (longSide <= MaxLongSide)
        {
            return null;
        }
        var scale = MaxLongSide / (double)longSide;
        var size = new SKImageInfo(Math.Max(1, (int)Math.Round(picture.Width * scale)),
            Math.Max(1, (int)Math.Round(picture.Height * scale)),
            SKColorType.Bgra8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        return picture.Resize(size, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
            ?? throw new InvalidOperationException("Das Bild lässt sich nicht verkleinern. Bitte wähle eine andere Datei.");
    }

    private static byte[] Encode(SKImage image, SKEncodedImageFormat format, int quality)
    {
        using var data = image.Encode(format, quality)
            ?? throw new InvalidOperationException("Das Bild lässt sich nicht speichern. Bitte wähle eine andere Datei.");
        return data.ToArray();
    }
}

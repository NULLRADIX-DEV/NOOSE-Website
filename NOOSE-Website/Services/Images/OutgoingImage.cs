using SkiaSharp;

namespace NOOSE_Website.Services.Images;

/// <summary>Re-encodes an image before it leaves the house, so no metadata travels with it.</summary>
public static class OutgoingImage
{
    private const long MaxPixels = 40_000_000;
    private const int Quality = 90;

    /// <summary>Clean copy and its content type; throws a readable refusal otherwise.</summary>
    public static async Task<(MemoryStream Content, string ContentType)> CleanAsync(Stream content,
        CancellationToken cancellationToken = default)
    {
        var (picture, encoded) = await DecodeAsync(content,
            "Animierte Bilder gehen nicht an Bürger. Bitte sende ein Standbild.", cancellationToken);
        using var upright = picture;
        using var image = SKImage.FromBitmap(upright);

        var (format, type) = encoded switch
        {
            SKEncodedImageFormat.Jpeg => (SKEncodedImageFormat.Jpeg, "image/jpeg"),
            SKEncodedImageFormat.Webp => (SKEncodedImageFormat.Webp, "image/webp"),
            _ => (SKEncodedImageFormat.Png, "image/png"),
        };
        using var data = image.Encode(format, Quality)
            ?? throw new InvalidOperationException("Das Bild lässt sich nicht speichern. Bitte wähle eine andere Datei.");
        return (new MemoryStream(data.ToArray()), type);
    }

    /// <summary>Upright sRGB pixels of a still picture and its source format; the caller disposes them.</summary>
    internal static async Task<(SKBitmap Picture, SKEncodedImageFormat Format)> DecodeAsync(Stream content,
        string animated, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;

        using var codec = SKCodec.Create(buffer)
            ?? throw new InvalidOperationException("Das Bild lässt sich nicht lesen. Bitte wähle eine andere Datei.");
        if (codec.FrameCount > 1)
        {
            throw new InvalidOperationException(animated);
        }
        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels)
        {
            throw new InvalidOperationException("Das Bild hat zu viele Bildpunkte. Bitte verkleinere es.");
        }

        var decoded = SKBitmap.Decode(codec, new SKImageInfo(codec.Info.Width, codec.Info.Height,
                SKColorType.Bgra8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb()))
            ?? throw new InvalidOperationException("Das Bild lässt sich nicht lesen. Bitte wähle eine andere Datei.");
        SKBitmap? turned;
        try
        {
            turned = ImageVariantService.Orient(decoded, codec.EncodedOrigin);
        }
        catch
        {
            decoded.Dispose();
            throw;
        }
        if (turned is null)
        {
            return (decoded, codec.EncodedFormat);
        }
        decoded.Dispose();
        return (turned, codec.EncodedFormat);
    }
}

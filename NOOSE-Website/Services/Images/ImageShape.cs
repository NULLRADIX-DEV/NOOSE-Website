using SkiaSharp;

namespace NOOSE_Website.Services.Images;

/// <summary>A cut-out picture as a small mask of light, row by row: 0 is nothing, 1 the darkest, <see cref="Steps"/> the brightest.</summary>
public sealed record ImageShape(int Width, int Height, byte[] Light)
{
    /// <summary>Longest side of a mask.</summary>
    public const int Longest = 80;

    /// <summary>Places a mask has at most, so a long rifle gets more of them across than a round tin.</summary>
    public const int MostPlaces = 2704;

    /// <summary>Steps from dark to bright; kammer-formen.js counts with the same number.</summary>
    public const int Steps = 15;

    private const long MaxPixels = 16_000_000;
    private const int Solid = 102;
    private const int FewestPixels = 24;
    // more than this and the picture has a ground of its own
    private const double FullGround = 0.93;
    private const double SmallestSpan = 0.3;

    /// <summary>The shape of a picture; null when it has none: unreadable, too large, nearly empty or without a transparent ground.</summary>
    public static ImageShape? From(Stream picture)
    {
        using var codec = SKCodec.Create(picture);
        if (codec is null || codec.Info.AlphaType == SKAlphaType.Opaque
            || (long)codec.Info.Width * codec.Info.Height is <= 0 or > MaxPixels)
        {
            return null;
        }
        var full = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        using var decoded = new SKBitmap(full);
        // half a file is no picture
        if (codec.GetPixels(full, decoded.GetPixels()) != SKCodecResult.Success)
        {
            return null;
        }
        using var turned = ImageVariantService.Orient(decoded, codec.EncodedOrigin);
        var upright = turned ?? decoded;
        return From(upright.GetPixelSpan(), upright.Width, upright.Height, upright.RowBytes);
    }

    private static ImageShape? From(ReadOnlySpan<byte> pixels, int width, int height, int rowBytes)
    {
        var (left, right, top, bottom, count) = (width, -1, height, -1, 0L);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (pixels[y * rowBytes + x * 4 + 3] <= Solid)
                {
                    continue;
                }
                (left, right) = (Math.Min(left, x), Math.Max(right, x));
                (top, bottom) = (Math.Min(top, y), Math.Max(bottom, y));
                count++;
            }
        }
        if (count < FewestPixels || count > (double)width * height * FullGround)
        {
            return null;
        }

        // only the thing itself, never enlarged
        var (wide, high) = (right - left + 1, bottom - top + 1);
        var share = Math.Min(1, Math.Min(Math.Sqrt(MostPlaces / ((double)wide * high)), Longest / (double)Math.Max(wide, high)));
        var (w, h) = (Math.Max(1, (int)(wide * share)), Math.Max(1, (int)(high * share)));
        var tones = Shrink(pixels, rowBytes, left, top, wide, high, w, h);
        return Lit(tones) is { } light ? new ImageShape(w, h, light) : null;
    }

    // the mean of all pixels that fall on a place; below zero where there is nothing
    private static double[] Shrink(ReadOnlySpan<byte> pixels, int rowBytes, int left, int top, int wide, int high, int w, int h)
    {
        var tone = new double[w * h];
        var alpha = new double[w * h];
        var hits = new int[w * h];
        for (var y = 0; y < high; y++)
        {
            var row = (int)((long)y * h / high) * w;
            for (var x = 0; x < wide; x++)
            {
                var from = (top + y) * rowBytes + (left + x) * 4;
                var to = row + (int)((long)x * w / wide);
                tone[to] += pixels[from] * 0.11 + pixels[from + 1] * 0.59 + pixels[from + 2] * 0.3;
                alpha[to] += pixels[from + 3];
                hits[to]++;
            }
        }
        for (var i = 0; i < tone.Length; i++)
        {
            tone[i] = alpha[i] > (double)Solid * hits[i] ? Math.Min(1, tone[i] / alpha[i]) : -1;
        }
        return tone;
    }

    // the darkest and the brightest of the picture become dark and bright, so a black gun shows its parts too
    private static byte[]? Lit(double[] tones)
    {
        var seen = tones.Where(t => t >= 0).Order().ToArray();
        if (seen.Length == 0)
        {
            return null;
        }
        var (low, high) = (seen[(int)(seen.Length * 0.03)], seen[(int)((seen.Length - 1) * 0.97)]);
        var (middle, span) = ((low + high) / 2, Math.Max(high - low, SmallestSpan));
        return [.. tones.Select(t => t < 0 ? (byte)0 : (byte)(1 + Math.Round(Math.Clamp((t - middle) / span + 0.5, 0, 1) * (Steps - 1))))];
    }
}

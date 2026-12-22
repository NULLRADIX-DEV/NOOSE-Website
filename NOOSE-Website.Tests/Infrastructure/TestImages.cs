using SkiaSharp;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Small real pictures for upload paths.</summary>
public static class TestImages
{
    public static byte[] Jpeg(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.SteelBlue);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    /// <summary>Two one-pixel frames.</summary>
    public static byte[] AnimatedGif()
    {
        byte[] frame =
        [
            0x21, 0xF9, 0x04, 0x00, 0x0A, 0x00, 0x00, 0x00,
            0x2C, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00,
            0x02, 0x02, 0x44, 0x01, 0x00,
        ];
        return
        [
            .. "GIF89a"u8.ToArray(), 0x01, 0x00, 0x01, 0x00, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0xFF,
            .. frame, .. frame, 0x3B,
        ];
    }
}

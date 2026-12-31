using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Services.Images;
using SkiaSharp;

namespace NOOSE_Website.Tests.Services.Images;

/// <summary>All shapes in one sheet: its order, what is worked out again and what never is.</summary>
public sealed class ImageShapeServiceTests
{
    private readonly ImageShapeService _service = new(NullLogger<ImageShapeService>.Instance);
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal);
    private readonly List<string> _opened = [];

    private Stream Open(string name)
    {
        _opened.Add(name);
        return _files.TryGetValue(name, out var bytes) ? new MemoryStream(bytes) : throw new FileNotFoundException(name);
    }

    private Task<ShapeSheet> SheetAsync(params (string Id, string File)[] items)
        => _service.GetSheetAsync(items.Select(i => new ShapeSource(i.Id, i.File, "image/png")).ToList(), Open);

    /// <summary>Reads a sheet the way the script does.</summary>
    internal static List<(string Id, int Width, int Height, byte[] Light)> Read(byte[] packed)
    {
        using var plain = new MemoryStream();
        using (var zip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress))
        {
            zip.CopyTo(plain);
        }
        var bytes = plain.ToArray();
        var length = BinaryPrimitives.ReadInt32LittleEndian(bytes);
        using var list = JsonDocument.Parse(bytes.AsMemory(4, length));
        var at = 4 + length;
        var shapes = new List<(string, int, int, byte[])>();
        foreach (var row in list.RootElement.EnumerateArray())
        {
            var (w, h) = (row[1].GetInt32(), row[2].GetInt32());
            shapes.Add((row[0].GetString()!, w, h, bytes[at..(at + w * h)]));
            at += w * h;
        }
        Assert.Equal(bytes.Length, at);
        return shapes;
    }

    private static byte[] Bar() => ImageShapeTests.Drawn(200, 60, c =>
    {
        using var paint = new SKPaint { Color = SKColors.Silver };
        c.DrawRect(10, 20, 180, 20, paint);
    });

    [Fact]
    public async Task The_sheet_holds_every_shape_in_the_order_of_the_ids()
    {
        _files["disc.png"] = ImageShapeTests.Disc();
        _files["bar.png"] = Bar();

        var sheet = await SheetAsync(("b", "disc.png"), ("a", "bar.png"));

        var shapes = Read(sheet.Packed);
        Assert.Equal(["a", "b"], shapes.Select(s => s.Id));
        Assert.Equal(2, sheet.Count);
        Assert.True(shapes[0].Width > shapes[0].Height * 5);
        Assert.Equal(shapes[1].Width, shapes[1].Height);
        var (_, width, height, light) = shapes[1];
        Assert.NotEqual(0, light[height / 2 * width + width / 2]);
        Assert.Equal(0, light[0]);
    }

    [Fact]
    public async Task A_picture_is_worked_out_once_and_the_same_stock_gives_the_same_sheet()
    {
        _files["disc.png"] = ImageShapeTests.Disc();

        var first = await SheetAsync(("a", "disc.png"));
        var second = await SheetAsync(("a", "disc.png"));

        Assert.Same(first, second);
        Assert.Equal(["disc.png"], _opened);
    }

    [Fact]
    public async Task A_new_picture_gives_a_new_shape_and_a_new_tag()
    {
        _files["old.png"] = ImageShapeTests.Disc();
        _files["new.png"] = Bar();

        var before = await SheetAsync(("a", "old.png"));
        var after = await SheetAsync(("a", "new.png"));

        Assert.NotEqual(before.Tag, after.Tag);
        Assert.NotEqual(Read(before.Packed)[0].Height, Read(after.Packed)[0].Height);

        await SheetAsync(("a", "old.png"));
        Assert.Equal(["old.png", "new.png", "old.png"], _opened);
    }

    [Fact]
    public async Task A_shape_travels_with_the_name_of_its_item()
    {
        _files["disc.png"] = ImageShapeTests.Disc();

        var before = await _service.GetSheetAsync([new ShapeSource("a", "disc.png", "image/png", "Dose")], Open);
        var after = await _service.GetSheetAsync([new ShapeSource("a", "disc.png", "image/png", "Büchse")], Open);

        Assert.NotEqual(before.Tag, after.Tag);
        using var zip = new GZipStream(new MemoryStream(after.Packed), CompressionMode.Decompress);
        using var plain = new MemoryStream();
        zip.CopyTo(plain);
        var bytes = plain.ToArray();
        using var list = JsonDocument.Parse(bytes.AsMemory(4, BinaryPrimitives.ReadInt32LittleEndian(bytes)));
        Assert.Equal("Büchse", list.RootElement[0][3].GetString());
    }

    [Fact]
    public async Task A_missing_file_is_left_out_until_it_is_back()
    {
        _files["disc.png"] = ImageShapeTests.Disc();

        var without = await SheetAsync(("a", "disc.png"), ("b", "later.png"));
        _files["later.png"] = Bar();
        var with = await SheetAsync(("a", "disc.png"), ("b", "later.png"));

        Assert.Equal(["a"], Read(without.Packed).Select(s => s.Id));
        Assert.Equal(["a", "b"], Read(with.Packed).Select(s => s.Id));
        Assert.NotEqual(without.Tag, with.Tag);
    }

    [Fact]
    public async Task A_broken_file_and_a_photo_are_left_out_and_not_tried_again()
    {
        _files["broken.png"] = [1, 2, 3];
        _files["photo.png"] = ImageShapeTests.Drawn(64, 64, c => c.Clear(SKColors.Olive));

        await SheetAsync(("a", "broken.png"), ("b", "photo.png"));
        var sheet = await SheetAsync(("a", "broken.png"), ("b", "photo.png"));

        Assert.Empty(Read(sheet.Packed));
        Assert.Equal(["broken.png", "photo.png"], _opened);
    }

    [Fact]
    public async Task A_type_without_transparency_is_never_opened()
    {
        var sheet = await _service.GetSheetAsync([new ShapeSource("a", "photo.jpg", "image/jpeg")], Open);

        Assert.Equal(0, sheet.Count);
        Assert.Empty(_opened);
    }

    [Fact]
    public async Task Hundreds_of_shapes_stay_a_small_answer()
    {
        var random = new Random(7);
        for (var i = 0; i < 60; i++)
        {
            _files[$"{i}.png"] = ImageShapeTests.Drawn(256, 256, c =>
            {
                using var paint = new SKPaint();
                for (var k = 0; k < 40; k++)
                {
                    var tone = (byte)random.Next(256);
                    paint.Color = new SKColor(tone, tone, tone);
                    c.DrawCircle(random.Next(50, 206), random.Next(50, 206), random.Next(8, 45), paint);
                }
            });
        }

        var sheet = await SheetAsync(Enumerable.Range(0, 60).Select(i => ($"{i:000}", $"{i}.png")).ToArray());

        Assert.Equal(60, sheet.Count);
        // 456 under 400KB
        Assert.True(sheet.Packed.Length / 60 < 400_000 / 456, $"{sheet.Packed.Length / 60} Bytes je Form");
    }
}

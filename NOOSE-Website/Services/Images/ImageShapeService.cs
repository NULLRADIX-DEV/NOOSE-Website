using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NOOSE_Website.Services.Images;

/// <summary>A stored picture and the record it belongs to.</summary>
public sealed record ShapeSource(string Id, string FileName, string ContentType);

/// <summary>Many shapes in one answer, packed with gzip; the tag changes with every picture.</summary>
/// <remarks>
/// Unpacked: the length of the list (four bytes, low one first), the list as JSON with id, width and height of each
/// shape, then the masks in the same order, one byte a place.
/// </remarks>
public sealed record ShapeSheet(byte[] Packed, string Tag, int Count);

/// <summary>Works out the shapes of stored pictures and keeps them until the app stops.</summary>
public interface IImageShapeService
{
    /// <summary>One sheet for all sources, ordered by id; a source without a shape is left out.</summary>
    Task<ShapeSheet> GetSheetAsync(IReadOnlyCollection<ShapeSource> sources, Func<string, Stream> open, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class ImageShapeService(ILogger<ImageShapeService> logger) : IImageShapeService
{
    // a jpeg has no transparent ground
    private static readonly string[] CutOutTypes = ["image/png", "image/webp", "image/gif"];

    // by stored file name: a new picture gets a new name
    private readonly Dictionary<string, ImageShape?> _shapes = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private ShapeSheet? _last;

    public async Task<ShapeSheet> GetSheetAsync(IReadOnlyCollection<ShapeSource> sources, Func<string, Stream> open, CancellationToken cancellationToken = default)
    {
        var wanted = sources.Where(s => CutOutTypes.Contains(s.ContentType, StringComparer.OrdinalIgnoreCase))
            .OrderBy(s => s.Id, StringComparer.Ordinal).ToList();

        // one core at most, however many ask
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var found = new List<(ShapeSource Source, ImageShape Shape)>();
            foreach (var source in wanted)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Shape(source.FileName, open) is { } shape)
                {
                    found.Add((source, shape));
                }
            }
            // pictures that are gone are forgotten
            var live = wanted.Select(s => s.FileName).ToHashSet(StringComparer.Ordinal);
            foreach (var gone in _shapes.Keys.Where(name => !live.Contains(name)).ToList())
            {
                _shapes.Remove(gone);
            }

            var tag = Tag(found);
            if (_last is null || _last.Tag != tag)
            {
                _last = new ShapeSheet(Pack(found), tag, found.Count);
            }
            return _last;
        }
        finally
        {
            _gate.Release();
        }
    }

    private ImageShape? Shape(string fileName, Func<string, Stream> open)
    {
        if (_shapes.TryGetValue(fileName, out var known))
        {
            return known;
        }
        try
        {
            using var picture = open(fileName);
            return _shapes[fileName] = ImageShape.From(picture);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // may be back the next time
            logger.LogDebug("Shape skipped, picture not readable: {File} {Error}", fileName, ex.GetType().Name);
            return null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Shape skipped: {File}", fileName);
            return _shapes[fileName] = null;
        }
    }

    private static string Tag(List<(ShapeSource Source, ImageShape Shape)> found)
    {
        var names = new StringBuilder($"{ImageShape.Longest}|{ImageShape.MostPlaces}|{ImageShape.Steps}\n");
        foreach (var (source, _) in found)
        {
            names.Append(source.Id).Append('|').Append(source.FileName).Append('\n');
        }
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(names.ToString())))[..32];
    }

    private static byte[] Pack(List<(ShapeSource Source, ImageShape Shape)> found)
    {
        var list = JsonSerializer.SerializeToUtf8Bytes(found.Select(f => new object[] { f.Source.Id, f.Shape.Width, f.Shape.Height }));
        var length = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, list.Length);
        using var packed = new MemoryStream();
        using (var zip = new GZipStream(packed, CompressionLevel.SmallestSize))
        {
            zip.Write(length);
            zip.Write(list);
            foreach (var (_, shape) in found)
            {
                zip.Write(shape.Light);
            }
        }
        return packed.ToArray();
    }
}

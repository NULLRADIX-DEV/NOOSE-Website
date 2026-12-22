using System.Collections.Concurrent;
using SkiaSharp;

namespace NOOSE_Website.Services.Images;

/// <inheritdoc />
public sealed class ImageVariantService : IImageVariantService
{
    private const long MaxPixels = 40_000_000;
    private const int Quality = 80;
    private const int LockStripes = 128;
    private const int MaxRemembered = 20_000;

    private static readonly int[] DeletedWidths = [ImageVariants.Thumb, ImageVariants.Medium];
    private static readonly string[] ResizableTypes = ["image/jpeg", "image/png", "image/webp"];

    private readonly string _basePath;
    private readonly ILogger<ImageVariantService> _logger;
    private readonly SemaphoreSlim[] _locks = Enumerable.Range(0, LockStripes).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly ConcurrentDictionary<string, byte> _unavailable = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _encodeSlots = new(2, 2);
    private readonly Action<string, SKData> _save;

    public ImageVariantService(string basePath, ILogger<ImageVariantService> logger, Action<string, SKData>? save = null)
    {
        _basePath = basePath;
        _logger = logger;
        _save = save ?? Save;
    }

    /// <summary>Resolves the preview folder next to the other uploads.</summary>
    public static string ResolveBasePath(IWebHostEnvironment env, Infrastructure.Storage.FileUploadOptions options)
        => Path.IsPathRooted(options.VariantsPath)
            ? options.VariantsPath
            : Path.Combine(env.ContentRootPath, options.VariantsPath);

    public async Task<ImageVariant?> GetAsync(string kind, string fileNameSaved, Func<Stream> openOriginal, string contentType, int width, CancellationToken cancellationToken = default)
    {
        if (!ImageVariants.IsSupported(width)
            || !IsSafeSegment(kind) || !IsSafeSegment(fileNameSaved)
            || !ResizableTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        var target = TargetPath(kind, width, fileNameSaved);
        if (_unavailable.ContainsKey(target))
        {
            return null;
        }

        if (File.Exists(target))
        {
            return new ImageVariant(target, "image/webp");
        }

        var gate = GateFor(target);
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (File.Exists(target))
            {
                return new ImageVariant(target, "image/webp");
            }

            if (_unavailable.ContainsKey(target))
            {
                return null;
            }

            await _encodeSlots.WaitAsync(cancellationToken);
            try
            {
                return Create(target, fileNameSaved, openOriginal, width);
            }
            finally
            {
                _encodeSlots.Release();
            }
        }
        finally
        {
            gate.Release();
        }
    }

    public Task DeleteVariants(string kind, string fileNameSaved)
    {
        if (!IsSafeSegment(kind) || !IsSafeSegment(fileNameSaved))
        {
            _logger.LogWarning("Preview delete skipped for an unsafe name: {File}", fileNameSaved);
            return Task.CompletedTask;
        }

        for (var i = 0; i < DeletedWidths.Length; i++)
        {
            var target = TargetPath(kind, DeletedWidths[i], fileNameSaved);
            var gate = GateFor(target);
            if (!gate.Wait(0))
            {
                return DeleteDeferredAsync(kind, fileNameSaved, i);
            }

            try
            {
                Forget(target);
            }
            finally
            {
                gate.Release();
            }
        }

        SweepOtherWidths(kind, fileNameSaved);
        return Task.CompletedTask;
    }

    private async Task DeleteDeferredAsync(string kind, string fileNameSaved, int from)
    {
        try
        {
            for (var i = from; i < DeletedWidths.Length; i++)
            {
                var target = TargetPath(kind, DeletedWidths[i], fileNameSaved);
                var gate = GateFor(target);
                await gate.WaitAsync().ConfigureAwait(false);
                try
                {
                    Forget(target);
                }
                finally
                {
                    gate.Release();
                }
            }

            SweepOtherWidths(kind, fileNameSaved);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Preview delete failed: {File}", fileNameSaved);
        }
    }

    private void Forget(string target)
    {
        _unavailable.TryRemove(target, out _);
        DeleteFile(target);
    }

    private void SweepOtherWidths(string kind, string fileNameSaved)
    {
        var kindPath = Path.Combine(_basePath, kind);
        if (!Directory.Exists(kindPath))
        {
            return;
        }

        foreach (var widthDir in Directory.EnumerateDirectories(kindPath))
        {
            DeleteFile(Path.Combine(widthDir, fileNameSaved + ".webp"));
        }
    }

    private SemaphoreSlim GateFor(string target)
        => _locks[(uint)StringComparer.Ordinal.GetHashCode(target) % LockStripes];

    private void DeleteFile(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Preview could not be deleted: {File}", file);
        }
    }

    private ImageVariant? Create(string target, string fileNameSaved, Func<Stream> openOriginal, int width)
    {
        Stream source;
        try
        {
            source = openOriginal();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Preview skipped, original not readable: {File}", fileNameSaved);
            return null;
        }

        using (source)
        {
            try
            {
                return Build(target, fileNameSaved, source, width);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Preview skipped, creation failed: {File}", fileNameSaved);
                return ex is IOException or UnauthorizedAccessException ? null : Refuse(target);
            }
        }
    }

    private ImageVariant? Build(string target, string fileNameSaved, Stream source, int width)
    {
        using var codec = SKCodec.Create(source);
        if (codec is null)
        {
            _logger.LogWarning("Preview skipped, image not readable: {File}", fileNameSaved);
            return Refuse(target);
        }

        var info = codec.Info;
        if ((long)info.Width * info.Height > MaxPixels)
        {
            _logger.LogWarning("Preview skipped, image too large: {File}", fileNameSaved);
            return Refuse(target);
        }

        var origin = codec.EncodedOrigin;
        var swapped = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var shownWidth = swapped ? info.Height : info.Width;
        var shownHeight = swapped ? info.Width : info.Height;
        if (ImageVariants.Fit(shownWidth, shownHeight, width) is not { } fit)
        {
            return Refuse(target);
        }

        var rawSize = swapped ? new SKSizeI(fit.Height, fit.Width) : new SKSizeI(fit.Width, fit.Height);
        var decodeSize = DecodeSize(codec, rawSize);

        var srgb = SKColorSpace.CreateSrgb();
        using var decoded = SKBitmap.Decode(codec, new SKImageInfo(decodeSize.Width, decodeSize.Height, SKColorType.Bgra8888, SKAlphaType.Premul, srgb));
        if (decoded is null)
        {
            _logger.LogWarning("Preview skipped, image not decodable: {File}", fileNameSaved);
            return Refuse(target);
        }

        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
        using var small = decoded.Resize(new SKImageInfo(rawSize.Width, rawSize.Height, SKColorType.Bgra8888, SKAlphaType.Premul, srgb), sampling);
        if (small is null)
        {
            _logger.LogWarning("Preview skipped, resize failed: {File}", fileNameSaved);
            return Refuse(target);
        }

        using var turned = Orient(small, origin);
        using var image = SKImage.FromBitmap(turned ?? small);
        using var data = image.Encode(SKEncodedImageFormat.Webp, Quality);
        if (data is null)
        {
            _logger.LogWarning("Preview skipped, encode failed: {File}", fileNameSaved);
            return Refuse(target);
        }

        _save(target, data);
        return new ImageVariant(target, "image/webp");
    }

    /// <summary>Smallest native decode size still covering the preview.</summary>
    public static SKSizeI DecodeSize(SKCodec codec, SKSizeI rawSize)
    {
        var full = codec.Info.Size;
        var desired = Math.Max(rawSize.Width / (float)full.Width, rawSize.Height / (float)full.Height);
        // jpeg rounds down
        foreach (var scale in new[] { desired }.Concat(Enumerable.Range(1, 8).Select(k => k / 8f)))
        {
            var scaled = codec.GetScaledDimensions(scale);
            if (scaled.Width >= rawSize.Width && scaled.Height >= rawSize.Height
                && scaled.Width <= full.Width && scaled.Height <= full.Height)
            {
                return scaled;
            }
        }

        return full;
    }

    private ImageVariant? Refuse(string target)
    {
        if (_unavailable.Count >= MaxRemembered)
        {
            _unavailable.Clear();
        }

        _unavailable[target] = 0;
        return null;
    }

    private static void Save(string target, SKData data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temp = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                data.AsStream().CopyTo(fs);
            }

            File.Move(temp, target, overwrite: false);
        }
        catch (IOException) when (File.Exists(target))
        {
            // lost race
        }
        finally
        {
            try { File.Delete(temp); }
            catch { /* best effort */ }
        }
    }

    /// <summary>Upright copy, or null when the picture already stands.</summary>
    internal static SKBitmap? Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
        {
            return null;
        }

        float w = source.Width, h = source.Height;
        var swapped = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity,
        };

        var result = new SKBitmap(new SKImageInfo(swapped ? source.Height : source.Width, swapped ? source.Width : source.Height, SKColorType.Bgra8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb()));
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(source, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        return result;
    }

    private string TargetPath(string kind, int width, string fileNameSaved)
        => Path.Combine(_basePath, kind, width.ToString(System.Globalization.CultureInfo.InvariantCulture), fileNameSaved + ".webp");

    private static bool IsSafeSegment(string value)
        => !string.IsNullOrEmpty(value)
            && value.Length <= 200
            && !value.Contains("..", StringComparison.Ordinal)
            && value.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '.' or '_' or '-')
            && value[0] != '.';
}

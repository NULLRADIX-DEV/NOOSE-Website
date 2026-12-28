using NOOSE_Website.Data.Entities.Evidence;
using SkiaSharp;

namespace NOOSE_Website.Services;

public partial class DemoDataService
{
    // cut-out drawings on a field of 256: colour and outline of each part, back to front
    private static readonly Dictionary<string, (string Colour, string Outline)[]> EvidenceDrawings = new(StringComparer.Ordinal)
    {
        ["Combat Pistol"] =
        [
            ("#4a4d52", "M150 118 L206 112 L226 214 L168 222 Z"),
            ("#74787f", "M160 134 L198 130 L212 202 L176 208 Z"),
            ("#3a3c40", "M96 118 L152 118 L148 160 L108 162 Z M108 128 L112 150 L138 148 L142 128 Z"),
            ("#8f949c", "M20 62 L228 62 L232 104 L214 116 L28 116 L20 104 Z"),
            ("#c9cdd3", "M28 68 L222 68 L222 78 L28 78 Z"),
            ("#55585e", "M168 82 L174 82 L174 108 L168 108 Z M182 82 L188 82 L188 108 L182 108 Z M196 82 L202 82 L202 108 L196 108 Z"),
            ("#e6e8eb", "M30 54 L40 54 L40 62 L30 62 Z M208 52 L222 52 L222 62 L208 62 Z"),
        ],
        ["Pump Shotgun"] =
        [
            ("#7d5a3a", "M176 108 L250 128 L250 166 L232 166 L176 134 Z"),
            ("#a87d55", "M184 114 L244 131 L244 142 L184 124 Z"),
            ("#5f636a", "M6 96 L180 96 L180 108 L6 108 Z"),
            ("#c4c8ce", "M6 98 L178 98 L178 101 L6 101 Z"),
            ("#3f4247", "M22 112 L140 112 L140 121 L22 121 Z"),
            ("#8a6442", "M54 108 L112 108 L112 128 L54 128 Z"),
            ("#4a4d52", "M132 94 L186 94 L186 132 L132 128 Z M146 128 L178 132 L174 148 L150 146 Z M152 132 L154 142 L170 143 L172 134 Z"),
        ],
        ["Kevlarweste (FIB-Ausgabe)"] =
        [
            ("#3b4048", "M78 20 L104 20 Q128 62 152 20 L178 20 L184 84 L222 108 L218 232 L38 232 L34 108 L72 84 Z"),
            ("#5c636e", "M78 92 L178 92 L178 140 L78 140 Z"),
            ("#e4e6e9", "M94 104 L162 104 L162 128 L94 128 Z"),
            ("#747c88", "M54 156 L98 156 L98 212 L54 212 Z M106 156 L150 156 L150 212 L106 212 Z M158 156 L202 156 L202 212 L158 212 Z"),
            ("#a4abb5", "M54 156 L98 156 L98 168 L54 168 Z M106 156 L150 156 L150 168 L106 168 Z M158 156 L202 156 L202 168 L158 168 Z"),
        ],
        ["Amnestie-Spritze"] =
        [
            ("#d5dbe2", "M10 240 L14 246 L72 188 L66 182 Z"),
            ("#8fa3b5", "M62 176 L80 194 L96 178 L78 160 Z"),
            ("#dfe7ee", "M76 146 L110 180 L206 84 L172 50 Z"),
            ("#5b9cc4", "M84 150 L106 172 L152 126 L130 104 Z"),
            ("#4a4f56", "M126 100 L132 94 L162 124 L156 130 Z M150 76 L156 70 L172 86 L166 92 Z M168 58 L174 52 L190 68 L184 74 Z"),
            ("#aab4be", "M164 40 L216 92 L224 84 L172 32 Z M196 52 L204 60 L232 32 L224 24 Z M212 12 L244 44 L250 38 L218 6 Z"),
        ],
    };

    /// <summary>Gives an invented item its drawing; false when it has one, needs none, or there is no place for files.</summary>
    private async Task<bool> DrawEvidenceAsync(EvidenceItem item, CancellationToken ct)
    {
        if (evidenceImages is null || item.ImageFileName is not null || !EvidenceDrawings.TryGetValue(item.Name, out var parts))
        {
            return false;
        }
        using var data = DrawEvidence(parts);
        try
        {
            item.ImageFileName = await evidenceImages.SaveAsync(data.AsStream(), "image/png", ct);
            item.ImageContentType = "image/png";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // the symbol stays
            return false;
        }
    }

    private static SKData DrawEvidence((string Colour, string Outline)[] parts)
    {
        using var surface = SKSurface.Create(new SKImageInfo(256, 256, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Transparent);
        using var fill = new SKPaint { IsAntialias = true };
        foreach (var (colour, outline) in parts)
        {
            using var path = SKPath.ParseSvgPathData(outline);
            // a part inside another one is a hole
            path.FillType = SKPathFillType.EvenOdd;
            fill.Color = SKColor.Parse(colour);
            surface.Canvas.DrawPath(path, fill);
        }
        using var image = surface.Snapshot();
        return image.Encode(SKEncodedImageFormat.Png, 100);
    }
}

using System.Globalization;
using System.Text;

namespace NOOSE_Website.Models.Nr;

/// <summary>Places the dots of a mark like marken.js, for pages that draw without a script.</summary>
public static class PhotoMarkGeometry
{
    private const int Steps = 360;

    /// <summary>The dots in a picture of the given size, about <paramref name="gap"/> apart.</summary>
    /// <param name="barb">Length of the two strokes at an arrow's tip, five gaps by default.</param>
    public static IReadOnlyList<(double X, double Y)> Dots(PhotoMark mark, double width, double height, double gap, double? barb = null)
    {
        var (x1, y1, x2, y2) = (mark.Points[0] * width, mark.Points[1] * height, mark.Points[2] * width, mark.Points[3] * height);
        return mark.Kind switch
        {
            PhotoMarkKind.Circle => Ellipse(x1, y1, x2, y2, gap),
            PhotoMarkKind.Rectangle => Rectangle([(x1, y1), (x2, y1), (x2, y2), (x1, y2)], gap),
            _ => Arrow(x1, y1, x2, y2, gap, barb ?? gap * 5),
        };
    }

    /// <summary>All marks as one SVG path; every dot is a line without length and round ends.</summary>
    /// <param name="band">Width the dots scatter over, like grain; 0 keeps them on the line.</param>
    public static string Path(PhotoMarkSet set, double width, double height, double gap, double band = 0, double? barb = null)
    {
        var path = new StringBuilder();
        var at = 0;
        foreach (var (x, y) in set.Marks.SelectMany(m => Dots(m, width, height, gap, barb)))
        {
            var (dx, dy) = ((Noise(at) + Noise(at + 0.31) - 1) * band / 2, (Noise(at + 0.57) + Noise(at + 0.83) - 1) * band / 2);
            path.Append(CultureInfo.InvariantCulture, $"M{x + dx:0.#} {y + dy:0.#}h.01");
            at++;
        }
        return path.ToString();
    }

    /// <summary>The bare lines of all marks, the bed the grain lies on.</summary>
    public static string Outline(PhotoMarkSet set, double width, double height, double barb)
    {
        var path = new StringBuilder();
        foreach (var mark in set.Marks)
        {
            var (x1, y1, x2, y2) = (mark.Points[0] * width, mark.Points[1] * height, mark.Points[2] * width, mark.Points[3] * height);
            switch (mark.Kind)
            {
                case PhotoMarkKind.Rectangle:
                    path.Append(CultureInfo.InvariantCulture, $"M{x1:0.#} {y1:0.#}H{x2:0.#}V{y2:0.#}H{x1:0.#}Z");
                    break;
                case PhotoMarkKind.Circle:
                    var (rx, ry, wide) = ((x2 - x1) / 2, (y2 - y1) / 2, x2 - x1);
                    path.Append(CultureInfo.InvariantCulture,
                        $"M{x1:0.#} {(y1 + y2) / 2:0.#}a{rx:0.#} {ry:0.#} 0 1 0 {wide:0.#} 0a{rx:0.#} {ry:0.#} 0 1 0 {-wide:0.#} 0Z");
                    break;
                default:
                    var back = Math.Atan2(y1 - y2, x1 - x2);
                    var head = Math.Min(Length((x1, y1), (x2, y2)) * 0.5, barb);
                    path.Append(CultureInfo.InvariantCulture, $"M{x1:0.#} {y1:0.#}L{x2:0.#} {y2:0.#}");
                    foreach (var side in new[] { -0.6, 0.6 })
                    {
                        path.Append(CultureInfo.InvariantCulture,
                            $"L{x2 + Math.Cos(back + side) * head:0.#} {y2 + Math.Sin(back + side) * head:0.#}M{x2:0.#} {y2:0.#}");
                    }
                    break;
            }
        }
        return path.ToString();
    }

    private static double Noise(double at)
    {
        var value = Math.Sin(at * 127.1 + 311.7) * 43758.5453;
        return value - Math.Floor(value);
    }

    /// <summary>Size of a picture with this ratio whose long side measures <paramref name="side"/>.</summary>
    public static (double Width, double Height) Fit(double ratio, double side)
        => ratio >= 1 ? (side, side / ratio) : (side * ratio, side);

    /// <summary>Where the words of a mark stand: below it, or at the end of an arrow away from its tip.</summary>
    public static (double X, double Y, bool Above) Label(PhotoMark mark)
    {
        var p = mark.Points;
        return mark.Kind == PhotoMarkKind.Arrow
            ? (p[0], p[1], p[1] < p[3] || p[1] > 0.92)
            : p[3] > 0.92 ? ((p[0] + p[2]) / 2, p[1], true) : ((p[0] + p[2]) / 2, p[3], false);
    }

    private static List<(double, double)> Rectangle((double X, double Y)[] corners, double gap)
    {
        var dots = new List<(double, double)>();
        for (var i = 0; i < corners.Length; i++)
        {
            var (from, to) = (corners[i], corners[(i + 1) % corners.Length]);
            var count = Math.Max(1, Round(Length(from, to) / gap));
            for (var k = 0; k < count; k++)
            {
                dots.Add(Between(from, to, (double)k / count));
            }
        }
        return dots;
    }

    private static List<(double, double)> Ellipse(double x1, double y1, double x2, double y2, double gap)
    {
        var (cx, cy, rx, ry) = ((x1 + x2) / 2, (y1 + y2) / 2, (x2 - x1) / 2, (y2 - y1) / 2);
        (double X, double Y) At(double step) => (cx + Math.Cos(Math.Tau * step / Steps) * rx, cy + Math.Sin(Math.Tau * step / Steps) * ry);

        // equal ways
        var ways = new double[Steps + 1];
        for (var i = 1; i <= Steps; i++)
        {
            ways[i] = ways[i - 1] + Length(At(i - 1), At(i));
        }
        var count = Math.Max(8, Round(ways[Steps] / gap));
        var dots = new List<(double, double)>(count);
        for (int k = 0, i = 0; k < count; k++)
        {
            var way = ways[Steps] * k / count;
            while (ways[i + 1] < way)
            {
                i++;
            }
            var part = ways[i + 1] - ways[i];
            dots.Add(At(i + (part > 0 ? (way - ways[i]) / part : 0)));
        }
        return dots;
    }

    private static List<(double, double)> Arrow(double x1, double y1, double x2, double y2, double gap, double barb)
    {
        var (tail, tip) = ((X: x1, Y: y1), (X: x2, Y: y2));
        var length = Length(tail, tip);
        var count = Math.Max(2, Round(length / gap));
        var dots = Enumerable.Range(0, count + 1).Select(k => Between(tail, tip, (double)k / count)).ToList();
        var back = Math.Atan2(y1 - y2, x1 - x2);
        var head = Math.Min(length * 0.5, barb);
        var barbs = Math.Max(2, Round(head / gap));
        foreach (var side in new[] { -0.6, 0.6 })
        {
            for (var k = 1; k <= barbs; k++)
            {
                dots.Add((x2 + Math.Cos(back + side) * head * k / barbs, y2 + Math.Sin(back + side) * head * k / barbs));
            }
        }
        return dots;
    }

    // like the script
    private static int Round(double value) => (int)Math.Floor(value + 0.5);

    private static double Length((double X, double Y) a, (double X, double Y) b)
        => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));

    private static (double, double) Between((double X, double Y) a, (double X, double Y) b, double share)
        => (a.X + (b.X - a.X) * share, a.Y + (b.Y - a.Y) * share);
}

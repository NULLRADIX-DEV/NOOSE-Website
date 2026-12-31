namespace NOOSE_Website.Models.Nr;

/// <summary>What a photo may carry as marks, checked before anything is stored.</summary>
public static class PhotoMarkRules
{
    public const int MaxMarks = 20;

    public const int MaxText = 60;

    /// <summary>Smallest width and height, or length of an arrow, as a share of the picture.</summary>
    public const double MinExtent = 0.01;

    private static readonly (PhotoMarkKind Kind, string Key, string Name)[] Kinds =
        [(PhotoMarkKind.Circle, "kreis", "Kreis"), (PhotoMarkKind.Arrow, "pfeil", "Pfeil"), (PhotoMarkKind.Rectangle, "rechteck", "Rechteck")];

    /// <summary>The word of marken.js.</summary>
    public static string Key(PhotoMarkKind kind) => Kinds.First(k => k.Kind == kind).Key;

    public static string Name(PhotoMarkKind kind) => Kinds.First(k => k.Kind == kind).Name;

    public static bool IsRatio(double ratio) => double.IsFinite(ratio) && ratio is >= 0.02 and <= 50;

    /// <summary>Four points inside the picture that span a visible shape.</summary>
    public static bool IsSound(PhotoMarkKind kind, IReadOnlyList<double>? points)
    {
        if (!Enum.IsDefined(kind) || points is not { Count: 4 } || !points.All(p => double.IsFinite(p) && p is >= 0 and <= 1))
        {
            return false;
        }
        var (width, height) = (points[2] - points[0], points[3] - points[1]);
        return kind == PhotoMarkKind.Arrow
            ? Math.Sqrt(width * width + height * height) >= MinExtent
            : width >= MinExtent && height >= MinExtent;
    }

    /// <summary>The new set; an untouched mark keeps its author and time. Throws what the reader may be told.</summary>
    public static PhotoMarkSet Apply(PhotoMarkSet before, IReadOnlyList<PhotoMarkInput>? marks, double ratio, string? agentId, DateTime nowUtc)
    {
        marks ??= [];
        if (marks.Count > MaxMarks)
        {
            throw new InvalidOperationException($"Mehr als {MaxMarks} Markierungen gehen nicht.");
        }
        if (!IsRatio(ratio))
        {
            throw new InvalidOperationException("Das Bild konnte nicht gelesen werden.");
        }

        var taken = new HashSet<string>(StringComparer.Ordinal);
        return new PhotoMarkSet(Math.Round(ratio, 4), marks.Select(One).ToList());

        PhotoMark One(PhotoMarkInput input)
        {
            var kind = Kinds.Where(k => k.Key == input.Kind).Select(k => (PhotoMarkKind?)k.Kind).FirstOrDefault()
                ?? throw new InvalidOperationException("Diese Form gibt es nicht.");
            var points = input.Points?.Select(p => Math.Round(p, 4)).ToList();
            if (!IsSound(kind, points))
            {
                throw new InvalidOperationException("Eine Markierung liegt nicht im Bild oder ist zu klein.");
            }
            var text = string.IsNullOrWhiteSpace(input.Text) ? null : input.Text.Trim();
            if (text is not null && (text.Length > MaxText || text.Any(char.IsControl)))
            {
                throw new InvalidOperationException($"Der Text einer Markierung hat höchstens {MaxText} Zeichen in einer Zeile.");
            }

            var known = before.Marks.FirstOrDefault(m => m.Id == input.Id);
            var id = known is not null && taken.Add(known.Id) ? known.Id : Guid.NewGuid().ToString("N");
            return known is not null && known.Id == id && known.Kind == kind && known.Text == text && known.Points.SequenceEqual(points!)
                ? known
                : new PhotoMark(id, kind, points!, text, agentId, nowUtc);
        }
    }
}

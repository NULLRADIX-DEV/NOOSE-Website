using System.Globalization;

namespace NOOSE_Website.Services.Images;

/// <summary>The preview widths the photo endpoints know.</summary>
public static class ImageVariants
{
    public const int Thumb = 128;
    public const int Medium = 384;

    /// <summary>Reads the w value; only known widths count, anything else is null.</summary>
    public static int? Parse(string? w)
        => int.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out var width) && IsSupported(width)
            ? width
            : null;

    /// <summary>True for a width the service creates.</summary>
    public static bool IsSupported(int width) => width is Thumb or Medium;

    /// <summary>Cap on the long side, as a multiple of the width.</summary>
    public const int MaxStretch = 8;

    /// <summary>Preview size with the short side at the width; null when nothing shrinks.</summary>
    public static (int Width, int Height)? Fit(int shownWidth, int shownHeight, int width)
    {
        if (shownWidth <= 0 || shownHeight <= 0 || width <= 0)
        {
            return null;
        }

        var scale = Math.Min(
            width / (double)Math.Min(shownWidth, shownHeight),
            MaxStretch * width / (double)Math.Max(shownWidth, shownHeight));
        if (scale >= 1)
        {
            return null;
        }

        return (Math.Max(1, (int)Math.Round(shownWidth * scale)), Math.Max(1, (int)Math.Round(shownHeight * scale)));
    }

    /// <summary>Appends the width to a serving route.</summary>
    public static string Url(string url, int width)
        => $"{url}{(url.Contains('?') ? '&' : '?')}w={width.ToString(CultureInfo.InvariantCulture)}";
}

/// <summary>Folder names of the preview store, one per storage service.</summary>
public static class ImageKinds
{
    public const string People = "personen";
    public const string Factions = "fraktionen";
    public const string Groups = "personengruppen";
    public const string Parties = "parteien";
    public const string DrugRoutes = "drogenrouten";
    public const string Investigations = "ermittlungen";
    public const string OperationEvidence = "beweisprotokolle";
    public const string Evidence = "asservate";
    public const string Avatars = "agenten";
    public const string Wanted = "fahndung";
    public const string Leadership = "fuehrung";
}

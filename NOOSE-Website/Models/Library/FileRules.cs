using System.Globalization;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Library;

/// <summary>Rows and words of the uploaded files; only of what the service returned.</summary>
public static class FileRules
{
    private const string Pictures = "bilder";
    private const string Pdfs = "pdf";
    private const string Others = "andere";
    private const string BySize = "groesse";

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static IReadOnlyList<ListPreset> Orders { get; } =
        [new(DocumentRules.Newest, "Zuletzt geändert"), new(DocumentRules.ByTitle, "Nach Titel"), new(DocumentRules.ByCategory, "Nach Kategorie"), new(BySize, "Die größten zuerst")];

    public static IReadOnlyList<FilterPreset<LibraryFilter>> Presets(IReadOnlyList<LibraryFile> files) =>
    [
        new("alle", "Alle", new()), new(Pictures, "Bilder", new(Pictures)), new(Pdfs, "PDF", new(Pdfs)), new(Others, "Andere", new(Others)),
        .. DocumentRules.OfCategories(files.Select(f => f.Category)),
    ];

    /// <summary>The download; a picture is shown with <see cref="PictureOf"/>.</summary>
    public static string AddressOf(string id) => $"/dateien/bibliothek/{Uri.EscapeDataString(id)}";

    public static string PictureOf(string id) => $"{AddressOf(id)}?inline=true";

    public static bool IsPicture(LibraryFile file) => file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

    private static string KindOf(LibraryFile file)
        => IsPicture(file) ? Pictures : file.ContentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase) ? Pdfs : Others;

    /// <summary>"PDF", "Bild" or the ending of the name.</summary>
    public static string Word(LibraryFile file) => KindOf(file) switch
    {
        Pictures => "Bild",
        Pdfs => "PDF",
        _ => Path.GetExtension(file.OriginalName).TrimStart('.') is { Length: > 0 and <= 5 } ending ? ending.ToUpperInvariant() : "Datei",
    };

    public static string Size(long bytes) => bytes switch
    {
        >= 1024 * 1024 => string.Create(German, $"{bytes / (1024.0 * 1024.0):0.#} MB"),
        >= 1024 => string.Create(German, $"{bytes / 1024.0:0.#} KB"),
        _ => $"{bytes} B",
    };

    public static bool Matches(LibraryFile file, LibraryFilter filter, string? search)
        => (filter.Show is null || filter.Show == KindOf(file))
            && DocumentRules.In(file.Category, filter.Category)
            && (filter.Level is null || filter.Level == file.SecrecyLevel)
            && DocumentRules.Found(search, file.Title, file.Category, file.OriginalName);

    private static DateTime Changed(LibraryFile file) => file.ModifiedAt ?? file.CreatedAt;

    public static IReadOnlyList<LibraryFile> Ordered(IEnumerable<LibraryFile> files, string order) => (order switch
    {
        DocumentRules.ByTitle => files.OrderBy(f => f.Title, StringComparer.CurrentCultureIgnoreCase),
        DocumentRules.ByCategory => files.OrderBy(f => string.IsNullOrWhiteSpace(f.Category)).ThenBy(f => f.Category, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(f => f.Title, StringComparer.CurrentCultureIgnoreCase),
        BySize => files.OrderByDescending(f => f.SizeBytes),
        _ => files.OrderByDescending(Changed),
    }).ToList();

    public static string Sentence(IReadOnlyList<LibraryFile> files) => files.Count switch
    {
        0 => "Noch keine Datei, die du öffnen kannst.",
        1 => $"Eine Datei mit {Size(files[0].SizeBytes)}.",
        _ => $"{files.Count} Dateien, zusammen {Size(files.Sum(f => f.SizeBytes))}.",
    };

    /// <summary>A picture opens in full screen, anything else is downloaded.</summary>
    public static RowView View(LibraryFile file, string order)
    {
        var picture = IsPicture(file);
        var place = file.Category ?? "Ohne Kategorie";
        var preview = new PreviewView(null, picture ? "Ein Klick zeigt das ganze Bild" : "Ein Klick lädt die Datei herunter",
        [
            ("Datei", file.OriginalName),
            ("Freigabe", FilterChoices.LevelName(file.SecrecyLevel)),
            ("Geändert", MonthWords.Moment(Changed(file))),
        ]);
        // the sheet shows words only: every look at the file itself is on record
        return new RowView(file.Id, picture ? string.Empty : AddressOf(file.Id), file.Title, MonthWords.Day(Changed(file)),
            $"{Word(file)}, {Size(file.SizeBytes)}", null, DocumentRules.Level(file.SecrecyLevel, partner: false), false,
            order switch
            {
                DocumentRules.Newest => MonthWords.Month(Changed(file)),
                DocumentRules.ByCategory => place,
                _ => null,
            },
            Scenes.Scenes.Paper(Word(file), file.Title, $"{place}, {Size(file.SizeBytes)}", file.OriginalName, false, null), preview)
        {
            Picture = picture ? PictureOf(file.Id) : null,
            Short = string.Empty,
        };
    }
}

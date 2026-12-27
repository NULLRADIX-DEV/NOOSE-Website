using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.People;

/// <summary>The aliases as one line, separated by commas.</summary>
public static class AliasLine
{
    /// <summary>False when a name holds a comma itself; the line would split it.</summary>
    public static bool Fits(IEnumerable<AliasInput> aliases) => !aliases.Any(a => a.AliasName.Contains(','));

    public static string Join(IEnumerable<AliasInput> aliases)
        => string.Join(", ", aliases.Select(a => a.AliasName.Trim()).Where(a => a.Length > 0));

    public static List<AliasInput> Split(string? line)
        => (line ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(name => new AliasInput { AliasName = name })
            .ToList();
}

/// <summary>What keeps one field from being saved; <see cref="Row"/> is the row, or the input for the name.</summary>
public sealed record EditorProblem(object Row, string Message);

/// <summary>Checks of the person editor, without any rights of its own.</summary>
public static class PersonEditorRules
{
    public const string NameMissing = "Ohne Namen geht es nicht.";

    public const string NumberMissing = "Die Nummer fehlt.";

    public const string PlaceMissing = "Der Ort fehlt.";

    public const string Repeated = "Steht schon in der Liste.";

    /// <summary>Problems in page order.</summary>
    /// <param name="start">The form as it was loaded; doubles it already holds stay allowed.</param>
    public static IReadOnlyList<EditorProblem> Problems(PersonInput input, PersonInput start)
    {
        var problems = new List<EditorProblem>();
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            problems.Add(new EditorProblem(input, NameMissing));
        }
        problems.AddRange(input.PhoneNumbers.Where(NumberLacks).Select(p => new EditorProblem(p, NumberMissing)));
        problems.AddRange(Doubles(input.Vehicles, start.Vehicles, v => v.Designation));
        problems.AddRange(Doubles(input.Weapons, start.Weapons, w => w.Text));
        var places = input.Locations.Where(PlaceLacks).Select(l => new EditorProblem(l, PlaceMissing))
            .Concat(Doubles(input.Locations, start.Locations, l => l.Text))
            .ToList();
        problems.AddRange(input.Locations.SelectMany(l => places.Where(p => ReferenceEquals(p.Row, l))));
        return problems;
    }

    /// <summary>True while leaving would lose something typed.</summary>
    public static bool IsDirty(PersonInput input, PersonInput start)
        => input.Classification != start.Classification
            // rows the service would drop are typed all the same
            || input.PhoneNumbers.Any(NumberLacks)
            || input.Locations.Any(PlaceLacks)
            || PersonFieldFormat.All.Any(f => PersonFieldFormat.Of(f, input) != PersonFieldFormat.Of(f, start));

    /// <summary>The head or newest photo the viewer may see, else the pen.</summary>
    public static Scene Picture(PersonPicture? picture)
        => picture is not null && (picture.Look is { Drawable: true } || picture.Photos.Count > 0)
            ? picture.Portrait
            : Scenes.Scenes.Figure("stift");

    private static bool NumberLacks(PhoneInput phone)
        => string.IsNullOrWhiteSpace(phone.Number) && !string.IsNullOrWhiteSpace(phone.Designation);

    private static bool PlaceLacks(LocationInput place)
        => string.IsNullOrWhiteSpace(place.Text) && !string.IsNullOrWhiteSpace(place.Note);

    private static IEnumerable<EditorProblem> Doubles<T>(IEnumerable<T> rows, IEnumerable<T> start, Func<T, string> name)
        where T : class
    {
        var before = start.GroupBy(r => name(r).Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var key = name(row).Trim();
            if (key.Length == 0)
            {
                continue;
            }
            seen[key] = seen.GetValueOrDefault(key) + 1;
            if (seen[key] > Math.Max(1, before.GetValueOrDefault(key)))
            {
                yield return new EditorProblem(row, Repeated);
            }
        }
    }
}

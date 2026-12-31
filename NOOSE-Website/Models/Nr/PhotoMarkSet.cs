using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NOOSE_Website.Models.Nr;

/// <summary>Shape of a mark.</summary>
public enum PhotoMarkKind { Circle, Arrow, Rectangle }

/// <summary>One mark; points are x1, y1, x2, y2 as shares of the picture, an arrow leads to the second one.</summary>
public sealed record PhotoMark(string Id, PhotoMarkKind Kind, IReadOnlyList<double> Points, string? Text, string? AuthorId, DateTime At);

/// <summary>A mark as marken.js sends and reads it.</summary>
public sealed record PhotoMarkInput(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("art")] string? Kind,
    [property: JsonPropertyName("punkte")] IReadOnlyList<double>? Points,
    [property: JsonPropertyName("text")] string? Text);

/// <summary>The marks of one photo and the ratio of the picture they lie on.</summary>
public sealed record PhotoMarkSet(double Ratio, IReadOnlyList<PhotoMark> Marks)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static PhotoMarkSet Empty { get; } = new(1, []);

    /// <summary>Reads the stored text; broken text is no mark at all.</summary>
    public static PhotoMarkSet Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }
        try
        {
            var set = JsonSerializer.Deserialize<PhotoMarkSet>(json, Json);
            return set is { Marks: not null } && set.Marks.All(m => PhotoMarkRules.IsSound(m.Kind, m.Points)) && PhotoMarkRules.IsRatio(set.Ratio)
                ? set
                : Empty;
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    /// <summary>The column value; null without a mark.</summary>
    public string? Stored() => Marks.Count == 0 ? null : JsonSerializer.Serialize(this, Json);

    /// <summary>Tells one stored state from the next; null without a mark.</summary>
    public static string? Stamp(string? stored)
        => string.IsNullOrWhiteSpace(stored) ? null : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stored)))[..16];

    /// <summary>What the browser gets; author and time stay here.</summary>
    public IReadOnlyList<PhotoMarkInput> ForBrowser()
        => Marks.Select(m => new PhotoMarkInput(m.Id, PhotoMarkRules.Key(m.Kind), m.Points, m.Text)).ToList();

    /// <summary>"Kreis (Narbe), Pfeil"; empty without a mark.</summary>
    public string Describe()
        => string.Join(", ", Marks.Select(m => string.IsNullOrWhiteSpace(m.Text) ? PhotoMarkRules.Name(m.Kind) : $"{PhotoMarkRules.Name(m.Kind)} ({m.Text})"));

    /// <summary>"1 Markierung" or "3 Markierungen"; null without one.</summary>
    public string? Count() => Marks.Count switch { 0 => null, 1 => "1 Markierung", var n => $"{n} Markierungen" };
}

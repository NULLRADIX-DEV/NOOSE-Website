using System.Text.Encodings.Web;
using System.Text.Json;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Common;

/// <summary>A list field as one comparable string: rows of a main value and an optional extra.</summary>
public static class FieldList
{
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Trimmed rows as text, sorted unless the order counts; null when empty.</summary>
    public static string? Pack(IEnumerable<(string? Main, string? Extra)> rows, bool ordered = false)
    {
        var clean = rows.Select(r => (Main: r.Main?.Trim() ?? string.Empty, Extra: r.Extra.TrimToNull()))
            .Where(r => r.Main.Length > 0 || r.Extra is not null);
        if (!ordered)
        {
            clean = clean.OrderBy(r => r.Main, StringComparer.Ordinal).ThenBy(r => r.Extra, StringComparer.Ordinal);
        }
        var list = clean.Select(r => new[] { r.Main, r.Extra }).ToList();
        return list.Count == 0 ? null : JsonSerializer.Serialize(list, Options);
    }

    /// <summary>Rows of a packed list; throws on anything else.</summary>
    public static List<(string Main, string? Extra)> Unpack(string? packed)
    {
        if (packed.TrimToNull() is not { } text)
        {
            return [];
        }
        try
        {
            return (JsonSerializer.Deserialize<string?[][]>(text) ?? [])
                .Select(r => (r.ElementAtOrDefault(0) ?? string.Empty, r.ElementAtOrDefault(1).TrimToNull()))
                .ToList();
        }
        catch (JsonException)
        {
            throw new ArgumentException("Die Liste ist nicht lesbar.");
        }
    }

    /// <summary>Readable text of a packed list, one row per comma.</summary>
    public static string? Text(string? packed)
        => string.Join(", ", Unpack(packed).Select(r => string.IsNullOrEmpty(r.Extra) ? r.Main : $"{r.Main} · {r.Extra}")).TrimToNull();
}

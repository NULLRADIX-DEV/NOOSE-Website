using System.Text;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

/// <summary>The text of a mention field: names on the screen, tokens in the stored text.</summary>
/// <remarks>
/// The browser only ever knows the shown text. Every change is compared with what was shown before, so the names keep
/// their tokens wherever they move. A name that is changed itself turns into ordinary text.
/// </remarks>
public sealed class MentionFieldText
{
    /// <summary>Stands in for a name that is still being looked up.</summary>
    public const string Pending = "@…";

    private readonly record struct Name(int Start, string Label, string Token)
    {
        public int End => Start + Label.Length;
    }

    private List<Name> _names = [];

    /// <summary>What the field shows.</summary>
    public string Shown { get; private set; } = string.Empty;

    /// <summary>What is stored.</summary>
    public string Stored { get; private set; } = string.Empty;

    /// <summary>Shown name and token of every mention, in the order of the text.</summary>
    public IReadOnlyList<string[]> References => _names.Select(n => new[] { n.Label, n.Token }).ToList();

    public static string LabelOf(string type, string name)
    {
        var line = name.ReplaceLineEndings(" ");
        return type == nameof(TextImage) ? $"[{line}]" : $"@{line}";
    }

    /// <summary>Takes a stored text; <paramref name="label"/> names a token, null while unknown.</summary>
    public void Load(string? stored, Func<MentionToken, string?> label)
    {
        // a textarea hands back plain line feeds
        Stored = (stored ?? string.Empty).ReplaceLineEndings("\n");
        var shown = new StringBuilder();
        var names = new List<Name>();
        var at = 0;
        foreach (var token in MentionParser.Parse(Stored))
        {
            shown.Append(Stored, at, token.Start - at);
            var name = label(token);
            name = string.IsNullOrEmpty(name) ? Pending : name;
            names.Add(new Name(shown.Length, name, Stored.Substring(token.Start, token.Length)));
            shown.Append(name);
            at = token.Start + token.Length;
        }
        shown.Append(Stored, at, Stored.Length - at);
        _names = names;
        Shown = shown.ToString();
    }

    /// <summary>Takes what the browser shows now; false when nothing changed.</summary>
    public bool Edit(string? shown)
    {
        var next = (shown ?? string.Empty).ReplaceLineEndings("\n");
        var old = Shown;
        if (next == old)
        {
            return false;
        }
        var shorter = Math.Min(old.Length, next.Length);
        var start = 0;
        while (start < shorter && old[start] == next[start])
        {
            start++;
        }
        var tail = 0;
        while (tail < shorter - start && old[^(tail + 1)] == next[^(tail + 1)])
        {
            tail++;
        }
        var removed = old.Length - start - tail;
        var added = next.Length - start - tail;
        // "@@Anna": the new sign may stand before the name as well as in it, the reading that spares the name counts
        if (removed == 0 || added == 0)
        {
            var length = removed + added;
            var longer = removed == 0 ? next : old;
            for (var at = start; at >= 0; at--)
            {
                if (!_names.Any(n => Hit(n, at, removed)))
                {
                    start = at;
                    break;
                }
                if (at == 0 || longer[at - 1] != longer[at + length - 1])
                {
                    break;
                }
            }
        }
        var by = added - removed;
        _names = _names.Where(n => !Hit(n, start, removed))
            .Select(n => n.Start >= start + removed ? n with { Start = n.Start + by } : n)
            .ToList();
        Shown = next;
        Stored = ToStored();
        return true;
    }

    /// <summary>The place in <see cref="Stored"/>; one within a name counts as behind it.</summary>
    public int StoredIndex(int shownIndex)
    {
        var at = Math.Clamp(shownIndex, 0, Shown.Length);
        var by = 0;
        foreach (var name in _names)
        {
            if (name.Start >= at)
            {
                break;
            }
            at = Math.Max(at, name.End);
            by += name.Token.Length - name.Label.Length;
        }
        return at + by;
    }

    /// <summary>True where a name begins or goes on.</summary>
    public bool Covers(int shownIndex) => _names.Any(n => shownIndex >= n.Start && shownIndex < n.End);

    /// <summary>Puts the tokens back into a shown text that was kept with its <see cref="References"/>.</summary>
    public static string Restore(string shown, IReadOnlyList<string[]>? references)
    {
        var text = new StringBuilder();
        var at = 0;
        foreach (var pair in references ?? [])
        {
            if (pair.Length != 2 || pair[0].Length == 0)
            {
                continue;
            }
            var found = shown.IndexOf(pair[0], at, StringComparison.Ordinal);
            if (found < 0)
            {
                continue;
            }
            text.Append(shown, at, found - at).Append(pair[1]);
            at = found + pair[0].Length;
        }
        return text.Append(shown, at, shown.Length - at).ToString();
    }

    // a cut into the name, or signs typed into it
    private static bool Hit(Name name, int start, int removed)
        => removed > 0 ? start < name.End && start + removed > name.Start : start > name.Start && start < name.End;

    private string ToStored()
    {
        var text = new StringBuilder();
        var at = 0;
        foreach (var name in _names)
        {
            text.Append(Shown, at, name.Start - at).Append(name.Token);
            at = name.End;
        }
        return text.Append(Shown, at, Shown.Length - at).ToString();
    }
}
